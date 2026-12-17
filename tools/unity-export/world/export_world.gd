extends SceneTree
## Выгрузка мира для Unity, формат v2 (задача U-01). Спецификация: docs/unity/export-format.md.
##
## Запуск (без окна, из корня проекта; проект должен быть импортирован):
##   timeout 1800 godot --headless --path . -s tools/unity-export/world/export_world.gd -- --out=/tmp/world
## Аргументы после `--`:
##   --out=ПАПКА        обязательно, куда писать (создаётся)
##   --scope=world      world (район + школа, как в игре), district или school
##   --k=0.0            время суток для света района (0 ночь … 1 утро); время заморожено, чтобы выгрузка не зависела от кадров
##   --part-mib=32      предел размера одной части .bin, МиБ (должно быть < 50)
##
## Скрипт ничего не пересчитывает сам: строит район и школу теми же сценами, что игра, ждёт два
## физических кадра и обходит дерево. Мировые трансформы и числа пишутся как в Godot (метры, +Y вверх,
## вперёд −Z); отражение оси Z для Unity делает импортёр.

const VERSION := 2
const DISTRICT_SCENE := "res://scenes/district/district.tscn"
const SCHOOL_SCENE := "res://scenes/school/school_interior.tscn"
const VERTEX_STRIDE := 48        # P3 N3 UV2 RGBA4, float32
const INST_FLOATS := 20          # трансформ 12 + цвет 4 + custom 4

var out_dir := ""
var scope := "world"
var part_limit := 32 * 1024 * 1024
var k_override := -1.0

var doc := {}
var materials: Array = []
var meshes: Array = []
var nodes: Array = []
var bodies: Array = []
var lights: Array = []
var markers: Array = []
var effects: Array = []     # то, что Unity строит сам: туман-объёмы, частицы
var environments: Array = []
var labels: Array = []
var unsupported := {}
var gradients: Array = []
var gradient_defs: Array = []
var embedded := {}        # встроенные текстуры: tex/…png
var assets := {}          # путь res:// → {size, sha256} или встроенный
var mat_ids := {}         # JSON-ключ материала → id
var mesh_ids := {}        # sha256 содержимого → id
var parts_mesh: Array = []
var parts_inst: Array = []
var cur_mesh := PackedByteArray()
var cur_inst := PackedByteArray()
var root_tag := ""
var base_root: Node
var shader_instance_uniforms := {}   # путь шейдера → [имена instance uniform]

func _initialize() -> void:
	_run()

func _run() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="): out_dir = a.substr(6)
		elif a.begins_with("--scope="): scope = a.substr(8)
		elif a.begins_with("--k="): k_override = float(a.substr(4))
		elif a.begins_with("--part-mib="): part_limit = int(float(a.substr(11)) * 1024.0 * 1024.0)
	if out_dir == "" or not scope in ["world", "district", "school"] or part_limit >= 50 * 1024 * 1024:
		printerr("export_world: нужен --out=ПАПКА, --scope=world|district|school, --part-mib < 50")
		quit(2); return
	DirAccess.make_dir_recursive_absolute(out_dir)
	var district: Node3D = null
	var school: Node3D = null
	if scope != "school":
		district = (load(DISTRICT_SCENE) as PackedScene).instantiate()
		root.add_child(district)
	if scope != "district":
		school = (load(SCHOOL_SCENE) as PackedScene).instantiate()
		root.add_child(school)
	await process_frame   # _ready у сцен выполняется после входа в дерево
	if scope == "world" and district.has_method("hide_school_shell"):
		district.hide_school_shell()
	if district and district.get("sky"):
		district.sky.freeze = true   # иначе k зависит от времени кадров и выгрузки расходятся
		district.sky.set_time(maxf(k_override, 0.0))
	await physics_frame
	await physics_frame
	var sky_k := -1.0
	if district and district.get("sky"): sky_k = float(district.sky.k)
	if district:
		root_tag = "district"; base_root = district; _walk(district)
	if school:
		root_tag = "school"; base_root = school; _walk(school)
	_flush_mesh()
	_flush_inst()
	_write_index(sky_k)
	quit(0)

# ---------------------------------------------------------------- обход дерева

func _walk(n: Node) -> void:
	if n is MeshInstance3D: _mesh_instance(n)
	elif n is MultiMeshInstance3D: _multimesh(n)
	elif n is CollisionObject3D: _body(n)
	elif n is Light3D: _light(n)
	elif n is Marker3D: _marker(n)
	elif n is Label3D: _label(n)
	elif n is FogVolume: _fog_volume(n)
	elif n is GPUParticles3D or n is CPUParticles3D: _particles(n)
	elif n is WorldEnvironment: _environment(n)
	elif n is CollisionShape3D or n is Node3D and n.get_class() == "Node3D": pass
	elif n is Node3D:
		var cn := n.get_class()
		if not cn in ["Node3D", "NavigationRegion3D"]:
			unsupported[cn] = int(unsupported.get(cn, 0)) + 1
	for c in n.get_children():
		_walk(c)

func _rel(n: Node) -> String:
	return str(base_root.get_path_to(n))

func _groups(n: Node) -> Array:
	var g: Array = []
	for s in n.get_groups():
		var t := str(s)
		if not t.begins_with("_"): g.append(t)
	g.sort()
	return g

func _meta(n: Node) -> Dictionary:
	var d := {}
	for key in n.get_meta_list():
		var v: Variant = n.get_meta(key)
		if v is bool or v is int or v is float or v is String or v is Vector3 or v is Color or v is Vector2:
			d[str(key)] = _ser(v)
	return d

func _vis(n: Node3D) -> bool:
	return n.is_visible_in_tree()

func _mesh_instance(mi: MeshInstance3D) -> void:
	if mi.mesh == null: return
	var mid := _mesh_id(mi.mesh)
	if mid < 0: return
	var mats: Array = []
	for i in mi.mesh.get_surface_count():
		mats.append(_material_id(mi.get_active_material(i)))
	var rec := {"kind": "mesh", "scope": root_tag, "path": _rel(mi), "mesh": mid, "mats": mats,
		"pose": _pose(mi.global_transform), "shadow": mi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF,
		"visible": _vis(mi), "visBegin": mi.visibility_range_begin, "visEnd": mi.visibility_range_end,
		"layers": mi.layers, "groups": _groups(mi), "meta": _meta(mi), "instParams": _instance_params(mi, mats)}
	nodes.append(rec)

func _multimesh(m: MultiMeshInstance3D) -> void:
	var mm := m.multimesh
	if mm == null or mm.mesh == null or mm.instance_count == 0: return
	var mid := _mesh_id(mm.mesh)
	if mid < 0: return
	var mats: Array = []
	for i in mm.mesh.get_surface_count():
		mats.append(_material_id(m.material_override if m.material_override else mm.mesh.surface_get_material(i)))
	var n := mm.instance_count
	var use_color := mm.use_colors
	var use_custom := mm.use_custom_data
	var data := PackedFloat32Array()
	data.resize(n * INST_FLOATS)
	var w := 0
	for i in n:
		var t: Transform3D = mm.get_instance_transform(i)
		data[w] = t.origin.x; data[w + 1] = t.origin.y; data[w + 2] = t.origin.z
		data[w + 3] = t.basis.x.x; data[w + 4] = t.basis.x.y; data[w + 5] = t.basis.x.z
		data[w + 6] = t.basis.y.x; data[w + 7] = t.basis.y.y; data[w + 8] = t.basis.y.z
		data[w + 9] = t.basis.z.x; data[w + 10] = t.basis.z.y; data[w + 11] = t.basis.z.z
		var c := Color(1, 1, 1, 1)
		if use_color: c = mm.get_instance_color(i)
		data[w + 12] = c.r; data[w + 13] = c.g; data[w + 14] = c.b; data[w + 15] = c.a
		var u := Color(0, 0, 0, 0)
		if use_custom: u = mm.get_instance_custom_data(i)
		data[w + 16] = u.r; data[w + 17] = u.g; data[w + 18] = u.b; data[w + 19] = u.a
		w += INST_FLOATS
	var bytes := data.to_byte_array()
	if cur_inst.size() > 0 and cur_inst.size() + bytes.size() > part_limit: _flush_inst()
	var offset := cur_inst.size()
	cur_inst.append_array(bytes)
	nodes.append({"kind": "multimesh", "scope": root_tag, "path": _rel(m), "mesh": mid, "mats": mats,
		"pose": _pose(m.global_transform), "count": n, "useColor": use_color, "useCustom": use_custom,
		"instPart": parts_inst.size(), "instOffset": offset,
		"shadow": m.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF, "visible": _vis(m),
		"visBegin": m.visibility_range_begin, "visEnd": m.visibility_range_end, "layers": m.layers,
		"groups": _groups(m), "meta": _meta(m), "instParams": _instance_params(m, mats)})

func _body(b: CollisionObject3D) -> void:
	var type := "static"
	if b is RigidBody3D: type = "rigid"
	elif b is CharacterBody3D: type = "character"
	elif b is AnimatableBody3D: type = "animatable"
	elif b is Area3D: type = "area"
	elif b is PhysicalBone3D: type = "bone"
	var shapes: Array = []
	for c in b.get_children():
		if not c is CollisionShape3D or c.shape == null: continue
		var s := _shape(c)
		if not s.is_empty(): shapes.append(s)
	var rec := {"scope": root_tag, "path": _rel(b), "type": type, "pose": _pose(b.global_transform),
		"layer": b.collision_layer, "mask": b.collision_mask, "groups": _groups(b), "meta": _meta(b),
		"enabled": b.process_mode != Node.PROCESS_MODE_DISABLED, "visible": _vis(b) if b is Node3D else true,
		"mass": 0.0, "frozen": false, "shapes": shapes}
	if b is RigidBody3D:
		rec.mass = b.mass; rec.frozen = b.freeze
	if shapes.is_empty() and type != "static": return
	bodies.append(rec)

func _shape(cs: CollisionShape3D) -> Dictionary:
	var sh := cs.shape
	var d := {"pose": _pose(cs.global_transform), "local": _pose(cs.transform), "disabled": cs.disabled}
	if sh is BoxShape3D:
		d.type = "box"; d.size = _v3(sh.size)
	elif sh is SphereShape3D:
		d.type = "sphere"; d.radius = sh.radius
	elif sh is CapsuleShape3D:
		d.type = "capsule"; d.radius = sh.radius; d.height = sh.height
	elif sh is CylinderShape3D:
		d.type = "cylinder"; d.radius = sh.radius; d.height = sh.height
	elif sh is ConvexPolygonShape3D:
		d.type = "convex"
		var pts: Array = []
		for p in sh.points: pts.append(_v3(p))
		d.points = pts
	elif sh is ConcavePolygonShape3D:
		d.type = "trimesh"
		d.mesh = _faces_mesh(sh.get_faces())
	elif sh is WorldBoundaryShape3D:
		d.type = "plane"; d.normal = _v3(sh.plane.normal); d.d = sh.plane.d
	else:
		var cn := sh.get_class()
		unsupported["shape:" + cn] = int(unsupported.get("shape:" + cn, 0)) + 1
		return {}
	return d

func _light(l: Light3D) -> void:
	var d := {"scope": root_tag, "path": _rel(l), "pose": _pose(l.global_transform), "color": _col(l.light_color),
		"energy": l.light_energy, "indirect": l.light_indirect_energy, "shadow": l.shadow_enabled,
		"visible": _vis(l), "groups": _groups(l), "meta": _meta(l), "volFog": l.light_volumetric_fog_energy,
		"cullMask": l.light_cull_mask, "bake": int(l.light_bake_mode)}
	if l is OmniLight3D:
		d.type = "omni"; d.range = l.omni_range; d.attenuation = l.omni_attenuation
	elif l is SpotLight3D:
		d.type = "spot"; d.range = l.spot_range; d.attenuation = l.spot_attenuation
		d.angle = l.spot_angle; d.angleAttenuation = l.spot_angle_attenuation
	else:
		d.type = "directional"
	lights.append(d)

func _marker(m: Marker3D) -> void:
	markers.append({"scope": root_tag, "name": str(m.name), "path": _rel(m), "pose": _pose(m.global_transform),
		"groups": _groups(m), "meta": _meta(m)})

func _label(l: Label3D) -> void:
	labels.append({"scope": root_tag, "path": _rel(l), "text": l.text, "pose": _pose(l.global_transform),
		"font": l.font_size, "pixel": l.pixel_size, "color": _col(l.modulate), "outline": l.outline_size,
		"shaded": l.shaded, "visible": _vis(l)})

func _fog_volume(f: FogVolume) -> void:
	var d := {"kind": "fog_volume", "scope": root_tag, "path": _rel(f), "pose": _pose(f.global_transform),
		"size": _v3(f.size), "shape": int(f.shape), "visible": _vis(f)}
	if f.material is FogMaterial:
		d.density = f.material.density; d.albedo = _col(f.material.albedo); d.emission = _col(f.material.emission)
		d.heightFalloff = f.material.height_falloff; d.edgeFade = f.material.edge_fade
	effects.append(d)

func _particles(p: GeometryInstance3D) -> void:
	var d := {"kind": p.get_class(), "scope": root_tag, "path": _rel(p), "pose": _pose(p.global_transform),
		"visible": _vis(p), "groups": _groups(p), "amount": p.get("amount"), "lifetime": p.get("lifetime"),
		"emitting": p.get("emitting")}
	if p is GPUParticles3D:
		d.visibilityAabb = [p.visibility_aabb.position.x, p.visibility_aabb.position.y, p.visibility_aabb.position.z,
			p.visibility_aabb.size.x, p.visibility_aabb.size.y, p.visibility_aabb.size.z]
		if p.draw_pass_1: d.mesh = _mesh_id(p.draw_pass_1)
	effects.append(d)

func _environment(we: WorldEnvironment) -> void:
	var e := we.environment
	if e == null: return
	var d := {"scope": root_tag, "path": _rel(we), "background": int(e.background_mode),
		"ambientSource": int(e.ambient_light_source), "ambientColor": _col(e.ambient_light_color),
		"ambientEnergy": e.ambient_light_energy, "tonemapper": int(e.tonemap_mode), "exposure": e.tonemap_exposure,
		"white": e.tonemap_white, "ssao": e.ssao_enabled, "ssaoRadius": e.ssao_radius, "ssaoIntensity": e.ssao_intensity,
		"ssr": e.ssr_enabled, "glow": e.glow_enabled, "glowIntensity": e.glow_intensity, "glowBloom": e.glow_bloom,
		"glowHdrThreshold": e.glow_hdr_threshold, "fog": e.fog_enabled, "fogMode": int(e.fog_mode),
		"fogDensity": e.fog_density, "fogLightColor": _col(e.fog_light_color), "fogSkyAffect": e.fog_sky_affect,
		"volFog": e.volumetric_fog_enabled, "volFogDensity": e.volumetric_fog_density,
		"volFogAlbedo": _col(e.volumetric_fog_albedo), "volFogLength": e.volumetric_fog_length,
		"adjust": e.adjustment_enabled, "saturation": e.adjustment_saturation, "contrast": e.adjustment_contrast,
		"brightness": e.adjustment_brightness}
	if e.sky and e.sky.sky_material is ShaderMaterial:
		d.skyMaterial = _material_id(e.sky.sky_material)
	environments.append(d)

# ---------------------------------------------------------------- меши

func _faces_mesh(faces: PackedVector3Array) -> int:
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = faces
	return _write_mesh([arrays], [-1], AABB())

func _mesh_id(mesh: Mesh) -> int:
	var arrs: Array = []
	for i in mesh.get_surface_count():
		arrs.append(mesh.surface_get_arrays(i))
	if arrs.is_empty(): return -1
	var smats: Array = []
	for i in mesh.get_surface_count():
		smats.append(_material_id(mesh.surface_get_material(i)))
	return _write_mesh(arrs, smats, mesh.get_aabb())

## Пишет все поверхности меша в текущую часть. Одинаковое содержимое — один id (по sha256).
func _write_mesh(arrs: Array, smats: Array, aabb: AABB) -> int:
	var blobs: Array = []
	var ctx := HashingContext.new()
	ctx.start(HashingContext.HASH_SHA256)
	var surfaces: Array = []
	for a: Array in arrs:
		var p: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
		var nrm = a[Mesh.ARRAY_NORMAL]
		var uv = a[Mesh.ARRAY_TEX_UV]
		var col = a[Mesh.ARRAY_COLOR]
		var ix = a[Mesh.ARRAY_INDEX]
		var data := PackedFloat32Array()
		data.resize(p.size() * 12)
		var w := 0
		for i in p.size():
			var v := p[i]
			var nv := Vector3.ZERO if nrm == null else (nrm as PackedVector3Array)[i]
			var t := Vector2.ZERO if uv == null else (uv as PackedVector2Array)[i]
			var c := Color.WHITE if col == null else (col as PackedColorArray)[i]
			data[w] = v.x; data[w + 1] = v.y; data[w + 2] = v.z
			data[w + 3] = nv.x; data[w + 4] = nv.y; data[w + 5] = nv.z
			data[w + 6] = t.x; data[w + 7] = t.y
			data[w + 8] = c.r; data[w + 9] = c.g; data[w + 10] = c.b; data[w + 11] = c.a
			w += 12
		var idx := PackedInt32Array()
		if ix == null:
			idx.resize(p.size())
			for i in p.size(): idx[i] = i
		else:
			idx = ix
		var vb := data.to_byte_array()
		var ib := idx.to_byte_array()
		ctx.update(vb); ctx.update(ib)
		blobs.append([vb, ib])
		surfaces.append({"vertices": p.size(), "indices": idx.size()})
	var key := ctx.finish().hex_encode() + str(surfaces)
	if mesh_ids.has(key): return mesh_ids[key]
	var total := 0
	for b in blobs: total += b[0].size() + b[1].size()
	if cur_mesh.size() > 0 and cur_mesh.size() + total > part_limit: _flush_mesh()
	for i in blobs.size():
		surfaces[i].offset = cur_mesh.size()
		cur_mesh.append_array(blobs[i][0])
		cur_mesh.append_array(blobs[i][1])
	var id := meshes.size()
	meshes.append({"id": id, "part": parts_mesh.size(), "surfaces": surfaces, "mats": smats,
		"aabb": [aabb.position.x, aabb.position.y, aabb.position.z, aabb.size.x, aabb.size.y, aabb.size.z]})
	mesh_ids[key] = id
	return id

func _flush_mesh() -> void:
	if cur_mesh.is_empty(): return
	var name := "mesh_%03d.bin" % parts_mesh.size()
	_write_file(name, cur_mesh)
	parts_mesh.append({"file": name, "bytes": cur_mesh.size(), "sha256": _sha(cur_mesh)})
	cur_mesh = PackedByteArray()

func _flush_inst() -> void:
	if cur_inst.is_empty(): return
	var name := "inst_%03d.bin" % parts_inst.size()
	_write_file(name, cur_inst)
	parts_inst.append({"file": name, "bytes": cur_inst.size(), "sha256": _sha(cur_inst)})
	cur_inst = PackedByteArray()

# ---------------------------------------------------------------- материалы

func _material_id(m: Material) -> int:
	if m == null: return -1
	var d := _material_dict(m)
	var key := JSON.stringify(d, "", true, true)
	if mat_ids.has(key): return mat_ids[key]
	d.id = materials.size()
	mat_ids[key] = d.id
	materials.append(d)
	return d.id

func _material_dict(m: Material) -> Dictionary:
	var d := {}
	if m is StandardMaterial3D:
		d.type = "standard"
		d.albedo = _col(m.albedo_color)
		d.rough = m.roughness
		d.metal = m.metallic
		d.specular = m.metallic_specular
		d.transparency = int(m.transparency)
		d.cull = int(m.cull_mode)
		d.shading = int(m.shading_mode)
		d.vertexColorAlbedo = m.vertex_color_use_as_albedo
		d.unshaded = m.shading_mode == BaseMaterial3D.SHADING_MODE_UNSHADED
		d.uvScale = _v3(m.uv1_scale)
		d.uvOffset = _v3(m.uv1_offset)
		d.emissionOn = m.emission_enabled
		if m.emission_enabled:
			d.emission = _col(m.emission)
			d.emissionEnergy = m.emission_energy_multiplier
		d.albedoTex = _tex(m.albedo_texture)
		d.normalTex = _tex(m.normal_texture) if m.normal_enabled else ""
		d.roughTex = _tex(m.roughness_texture)
		d.metalTex = _tex(m.metallic_texture)
		d.emissionTex = _tex(m.emission_texture) if m.emission_enabled else ""
	elif m is ShaderMaterial:
		d.type = "shader"
		var sh: Shader = m.shader
		d.shader = sh.resource_path if sh else ""
		d.renderPriority = m.render_priority
		var params := {}
		if sh:
			for u in sh.get_shader_uniform_list():
				var nm: String = u.name
				var v: Variant = m.get_shader_parameter(nm)
				if v == null: continue
				params[nm] = _ser(v)
		d.params = params
		d.instanceUniforms = _instance_uniform_names(sh)
	else:
		d.type = "unknown:" + m.get_class()
		unsupported["material:" + m.get_class()] = int(unsupported.get("material:" + m.get_class(), 0)) + 1
	return d

func _instance_uniform_names(sh: Shader) -> Array:
	if sh == null: return []
	var path := sh.resource_path
	if shader_instance_uniforms.has(path): return shader_instance_uniforms[path]
	var names: Array = []
	var re := RegEx.new()
	re.compile("instance\\s+uniform\\s+\\w+\\s+(\\w+)")
	for r in re.search_all(sh.code):
		names.append(r.get_string(1))
	shader_instance_uniforms[path] = names
	return names

func _instance_params(gi: GeometryInstance3D, mat_ids_list: Array) -> Dictionary:
	var out := {}
	for mid in mat_ids_list:
		if mid < 0: continue
		var md: Dictionary = materials[mid]
		for nm in md.get("instanceUniforms", []):
			var v: Variant = gi.get_instance_shader_parameter(nm)
			if v != null: out[nm] = _ser(v)
	return out

func _tex(t: Texture2D) -> String:
	if t == null: return ""
	var p := t.resource_path
	if p == "" or p.contains("::"):
		return _embed_tex(t, p)
	if not assets.has(p):
		if FileAccess.file_exists(p):
			assets[p] = {"bytes": FileAccess.get_file_as_bytes(p).size(), "sha256": FileAccess.get_sha256(p)}
		else:
			assets[p] = {"bytes": 0, "sha256": ""}
	return p

## Текстура без файла (встроена в glb или создана кодом): пишем PNG в tex/ под именем sha256 пикселей.
func _embed_tex(t: Texture2D, src: String) -> String:
	if t is GradientTexture2D:
		var g: Gradient = t.gradient
		var d := {"width": t.width, "height": t.height, "fill": int(t.fill), "repeat": int(t.repeat),
			"from": [t.fill_from.x, t.fill_from.y], "to": [t.fill_to.x, t.fill_to.y],
			"offsets": Array(g.offsets), "colors": [], "interpolation": int(g.interpolation_mode)}
		for c in g.colors: d.colors.append(_col(c))
		var gk := JSON.stringify(d, "", true, true)
		var gid := gradients.find(gk)
		if gid < 0:
			gradients.append(gk); gid = gradients.size() - 1
			gradient_defs.append(d)
		return "gradient:%d" % gid
	var img := t.get_image()
	if img == null or img.is_empty():
		var uk := "texture:не прочитана:" + t.get_class()
		unsupported[uk] = int(unsupported.get(uk, 0)) + 1
		return ""
	if img.is_compressed(): img.decompress()
	img.convert(Image.FORMAT_RGBA8)
	var key := _sha(img.get_data()) + "_%dx%d" % [img.get_width(), img.get_height()]
	var rel := "tex/%s.png" % key
	if not embedded.has(rel):
		DirAccess.make_dir_recursive_absolute(out_dir.path_join("tex"))
		img.save_png(out_dir.path_join(rel))
		embedded[rel] = {"bytes": FileAccess.get_file_as_bytes(out_dir.path_join(rel)).size(), "sha256": FileAccess.get_sha256(out_dir.path_join(rel)), "from": src}
	return "embedded:" + rel

# ---------------------------------------------------------------- значения

func _ser(v: Variant) -> Variant:
	if v is Color: return _col(v)
	if v is Vector2: return [v.x, v.y]
	if v is Vector3: return _v3(v)
	if v is Vector4: return [v.x, v.y, v.z, v.w]
	if v is Transform3D: return _pose(v)
	if v is Texture2D: return {"tex": _tex(v)}
	if v is Resource: return {"res": v.resource_path}
	if v is Array:
		var a: Array = []
		for e in v: a.append(_ser(e))
		return a
	if v is PackedFloat32Array or v is PackedInt32Array:
		var a: Array = []
		for e in v: a.append(e)
		return a
	if v is bool or v is int or v is float or v is String: return v
	return str(v)

func _v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]

func _col(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]

## 12 чисел: начало O, затем столбцы X, Y, Z базиса (как в формате 1).
func _pose(t: Transform3D) -> Array:
	return [t.origin.x, t.origin.y, t.origin.z, t.basis.x.x, t.basis.x.y, t.basis.x.z,
		t.basis.y.x, t.basis.y.y, t.basis.y.z, t.basis.z.x, t.basis.z.y, t.basis.z.z]

func _sha(b: PackedByteArray) -> String:
	var ctx := HashingContext.new()
	ctx.start(HashingContext.HASH_SHA256)
	ctx.update(b)
	return ctx.finish().hex_encode()

func _write_file(name: String, bytes: PackedByteArray) -> void:
	var f := FileAccess.open(out_dir.path_join(name), FileAccess.WRITE)
	f.store_buffer(bytes)
	f.close()

func _write_index(sky_k: float) -> void:
	var asset_list: Array = []
	var keys := assets.keys()
	keys.sort()
	for k in keys:
		asset_list.append({"path": k, "bytes": assets[k].bytes, "sha256": assets[k].sha256})
	doc = {"version": VERSION, "scope": scope, "source": _git_sha(), "skyK": sky_k,
		"vertexStride": VERTEX_STRIDE, "instFloats": INST_FLOATS,
		"partsMesh": parts_mesh, "partsInst": parts_inst, "materials": materials, "meshes": meshes,
		"nodes": nodes, "bodies": bodies, "lights": lights, "markers": markers, "labels": labels,
		"assets": asset_list, "embedded": embedded, "gradients": gradient_defs, "effects": effects, "environments": environments,
		"unsupported": unsupported}
	var f := FileAccess.open(out_dir.path_join("world.json"), FileAccess.WRITE)
	f.store_string(JSON.stringify(doc, "", true, true))
	f.close()
	print("[export_world] scope=%s meshes=%d materials=%d nodes=%d bodies=%d lights=%d markers=%d labels=%d parts=%d+%d unsupported=%s" % [
		scope, meshes.size(), materials.size(), nodes.size(), bodies.size(), lights.size(), markers.size(),
		labels.size(), parts_mesh.size(), parts_inst.size(), str(unsupported)])

func _git_sha() -> String:
	var out := []
	if OS.execute("git", ["rev-parse", "HEAD"], out) == 0 and out.size() > 0:
		return str(out[0]).strip_edges()
	return ""
