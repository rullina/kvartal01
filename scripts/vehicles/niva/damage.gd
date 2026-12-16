extends Node3D
## Накопительная система визуальных повреждений ВАЗ-21214 (этап V4).
## Вершинная деформация с сохранением салона 1P, трещины и выбивание стёкол,
## провисание/отрыв навесных элементов и потёртости краски через vertex color.

signal glass_state_changed(part_id: String, previous: int, next: int, local_point: Vector3)
signal part_visual_changed(part_id: String, detached: bool)

enum GlassState { GOOD, CRACKED, HEAVILY_CRACKED, BROKEN }

const DEBRIS_LIMIT := 8
const DEBRIS_TTL := 6.0
const DENT_START := 0.85
const POSITION_BYTES := 12
const FRONT_DENT_FULL_Z := -1.20
const FRONT_DENT_END_Z := -0.75

const DEFORMABLE_NAMES := [
	"ShellFrame",
	"FrontBumper",
	"RearBumper",
	"DoorL",
	"DoorR",
	"Tailgate",
]

const GLASS_NAMES := [
	"WindowFront",
	"WindowRear",
	"WindowDoorL",
	"WindowDoorR",
	"WindowQuarterL",
	"WindowQuarterR",
]

const DETACHABLE_CONFIG := {
	"MirrorL": {"max_hp": 0.45, "hinge_axis": Vector3(0, 1, 0), "sag_sign": 1.0, "mass": 1.8},
	"MirrorR": {"max_hp": 0.45, "hinge_axis": Vector3(0, 1, 0), "sag_sign": -1.0, "mass": 1.8},
	"FrontBumper": {"max_hp": 0.95, "hinge_axis": Vector3(1, 0, 0), "sag_sign": 1.0, "mass": 9.5},
	"RearBumper": {"max_hp": 0.95, "hinge_axis": Vector3(1, 0, 0), "sag_sign": -1.0, "mass": 9.0},
}

const HINGE_RATTLE_CONFIG := {
	"DoorL": {"axis": Vector3(0, 1, 0), "sign": -1.0, "max_ajar": 0.24},
	"DoorR": {"axis": Vector3(0, 1, 0), "sign": 1.0, "max_ajar": 0.24},
	"Tailgate": {"axis": Vector3(1, 0, 0), "sign": -1.0, "max_ajar": 0.16},
}

# Зона безопасности камеры 1P (в координатах Shell), чтобы салон оставался читаемым.
const CABIN_SAFE_MIN := Vector3(-0.62, 1.02, -0.48)
const CABIN_SAFE_MAX := Vector3(0.62, 1.38, 0.25)

var car: Node3D
var model: Node3D
var shell: Node3D
var _rig: Node3D
var enabled := false

var total_damage := 0.0
var impact_count := 0
var _time := 0.0

# Меши и буферы готовятся один раз, обновляются только поверхности металла.
var _deform_meshes := {}
# glass_name -> {node, hp, state, orig_mat}
var _glass_states := {}
# part_name -> {node, parent, orig_transform, hp, max_hp, detached, config}
var _detach_states := {}
# door/tailgate -> {node, orig_basis, damage, config}
var _rattle_states := {}
# lamp_lens_name -> {node, hp, broken}
var _lens_states := {}

var _cracked_glass_mat: StandardMaterial3D
var _laminated_glass_mat: StandardMaterial3D
var _debris_pool: Array[RigidBody3D] = []


func setup(chassis_node: Node3D, skin_model: Node3D) -> void:
	car = chassis_node
	model = skin_model
	if model == null:
		return
	shell = model.get("body") as Node3D
	if shell == null:
		return
	if model.get("uses_glb_model") != true:
		enabled = false
		return

	_rig = model.get("visual_rig") as Node3D
	_cracked_glass_mat = _build_cracked_glass_material()
	_laminated_glass_mat = _cracked_glass_mat.duplicate() as StandardMaterial3D
	_laminated_glass_mat.albedo_color = Color(0.82, 0.90, 0.94)
	_laminated_glass_mat.roughness = 0.67
	_index_deformable_meshes()
	_index_glass()
	_index_detachables()
	_index_hinge_rattles()
	_index_lamp_lenses()
	enabled = not _deform_meshes.is_empty()


func _index_deformable_meshes() -> void:
	_deform_meshes.clear()
	for mname: String in DEFORMABLE_NAMES:
		var node := shell.find_child(mname, true, false) as MeshInstance3D
		if node == null or node.mesh == null:
			continue
		var original := node.mesh
		var dynamic_mesh := ArrayMesh.new()
		var max_disp := 0.43 if mname == "ShellFrame" or mname.ends_with("Bumper") else 0.29
		var to_shell := shell.global_transform.affine_inverse() * node.global_transform
		var surfaces: Array[Dictionary] = []
		for s_idx in original.get_surface_count():
			var arrays := original.surface_get_arrays(s_idx)
			var rest: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
			var material := original.surface_get_material(s_idx)
			var mat := node.get_surface_override_material(s_idx)
			if mat == null:
				mat = material
			var material_name := material.resource_name if material != null else ""
			# Решётка и передняя часть шасси стыкуются с окрашенной панелью ShellFrame.
			var front_support := mname == "ShellFrame" and material_name in ["niva_accessories", "niva_chassis"]
			var metal := mname.ends_with("Bumper") or material_name == "niva_bodyshell" or front_support
			var flags := 0
			if metal:
				if arrays[Mesh.ARRAY_COLOR] == null:
					var colors := PackedColorArray()
					colors.resize(rest.size())
					colors.fill(Color.WHITE)
					arrays[Mesh.ARRAY_COLOR] = colors
				if mat is StandardMaterial3D:
					mat = mat.duplicate()
					mat.vertex_color_use_as_albedo = true
				flags = Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE
			dynamic_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], _surface_lods(original, s_idx, rest.size()), flags)
			dynamic_mesh.surface_set_material(s_idx, mat)
			if metal:
				var format := dynamic_mesh.surface_get_format(s_idx)
				var buffers := RenderingServer.mesh_get_surface(dynamic_mesh.get_rid(), s_idx)
				var attributes: PackedByteArray = buffers["attribute_data"]
				var front_weights := PackedFloat32Array()
				if front_support:
					front_weights.resize(rest.size())
					for i in rest.size():
						var z := (to_shell * rest[i]).z
						front_weights[i] = 1.0 - smoothstep(FRONT_DENT_FULL_Z, FRONT_DENT_END_Z, z)
				surfaces.append({
					"index": s_idx,
					"rest": rest,
					"vertices": rest.duplicate(),
					"front_weights": front_weights,
					"attributes": attributes,
					"original_attributes": attributes.duplicate(),
					"stride": RenderingServer.mesh_surface_get_format_attribute_stride(format, rest.size()),
					"color_offset": RenderingServer.mesh_surface_get_format_offset(format, rest.size(), Mesh.ARRAY_COLOR),
				})
		if surfaces.is_empty():
			continue
		dynamic_mesh.custom_aabb = original.get_aabb().grow(max_disp)
		node.mesh = dynamic_mesh
		for s_idx in dynamic_mesh.get_surface_count():
			node.set_surface_override_material(s_idx, null)
		_deform_meshes[mname] = {
			"node": node,
			"mesh": dynamic_mesh,
			"surfaces": surfaces,
			"aabb": original.get_aabb(),
			"max_disp": max_disp,
		}


func _surface_lods(mesh: Mesh, index: int, vertex_count: int) -> Dictionary:
	var lods := {}
	var data := RenderingServer.mesh_get_surface(mesh.get_rid(), index)
	var stride := RenderingServer.mesh_surface_get_format_index_stride(mesh.surface_get_format(index), vertex_count)
	for lod: Dictionary in data.get("lods", []):
		var raw: PackedByteArray = lod["index_data"]
		var indices: PackedInt32Array
		if stride == 2:
			indices.resize(raw.size() / 2)
			for i in indices.size():
				indices[i] = raw.decode_u16(i * 2)
		else:
			indices = raw.to_int32_array()
		lods[lod["edge_length"]] = indices
	return lods


func _index_glass() -> void:
	_glass_states.clear()
	for gname in GLASS_NAMES:
		var node := shell.find_child(gname, true, false) as MeshInstance3D
		if node == null or node.mesh == null:
			continue
		_glass_states[gname] = {
			"node": node,
			"hp": 1.0,
			"state": GlassState.GOOD,
			"orig_mat": node.material_override,
		}


func _index_detachables() -> void:
	_detach_states.clear()
	for pname in DETACHABLE_CONFIG:
		var node := shell.find_child(pname, true, false) as Node3D
		if node == null:
			continue
		var cfg: Dictionary = DETACHABLE_CONFIG[pname]
		_detach_states[pname] = {
			"node": node,
			"parent": node.get_parent(),
			"orig_transform": node.transform,
			"hp": float(cfg["max_hp"]),
			"max_hp": float(cfg["max_hp"]),
			"detached": false,
			"config": cfg,
		}


func _index_hinge_rattles() -> void:
	_rattle_states.clear()
	for hname in HINGE_RATTLE_CONFIG:
		var node := shell.find_child(hname, true, false) as Node3D
		if node == null:
			continue
		_rattle_states[hname] = {
			"node": node,
			"orig_basis": node.basis,
			"damage": 0.0,
			"config": HINGE_RATTLE_CONFIG[hname],
		}


func _index_lamp_lenses() -> void:
	_lens_states.clear()
	for lname in ["HeadlampLensL", "HeadlampLensR"]:
		var node := shell.find_child(lname, true, false) as MeshInstance3D
		if node == null:
			continue
		_lens_states[lname] = {"node": node, "hp": 1.0, "broken": false}


func apply_impact(world_point: Vector3, world_normal: Vector3, impulse: float, sliding := 0.0) -> Dictionary:
	var result := {
		"deformed_meshes": 0,
		"max_dent": 0.0,
		"glass_changes": 0,
		"detached": [],
		"total_damage": total_damage,
	}
	if not enabled:
		return result

	var mass := 1210.0
	if car != null and car.get("mass") != null:
		mass = maxf(300.0, float(car.get("mass")))
	var dv := impulse / mass
	if dv < DENT_START:
		return result

	impact_count += 1
	var severity := clampf((dv - 1.15) / 13.5, 0.0, 1.0)
	var radius := lerpf(0.32, 0.90, severity)
	var metal := clampf((dv - DENT_START) / 9.0, 0.0, 1.0)
	var metal_radius := lerpf(0.46, 1.08, metal)
	var depth := lerpf(0.035, 0.34, metal) * smoothstep(DENT_START, 1.8, dv)
	var scrape := clampf(sliding * 0.15 + metal * 0.55, 0.0, 1.0)
	total_damage = clampf(total_damage + metal * 0.16, 0.0, 1.0)

	var shell_center := shell.to_global(Vector3(0.0, 0.78, 0.0))
	# Контакт Jolt находится на оболочке шасси. Металл у носа лежит глубже.
	var dent_center := world_point + (shell_center - world_point).normalized() * 0.15
	var shell_inverse := shell.global_transform.affine_inverse()
	for mname in _deform_meshes:
		var entry: Dictionary = _deform_meshes[mname]
		var node: MeshInstance3D = entry["node"]
		if not is_instance_valid(node) or not node.visible:
			continue
		var panel_transform := node.global_transform
		var inverse := panel_transform.affine_inverse()
		var hit := inverse * dent_center
		var bounds: AABB = entry["aabb"]
		if not bounds.grow(metal_radius + 0.15).has_point(hit):
			continue
		var toward_center := (inverse * shell_center - hit).normalized()
		var push := ((inverse.basis * world_normal).normalized() * 0.65 + toward_center * 0.35).normalized()
		var updated := false
		for surface: Dictionary in entry["surfaces"]:
			var dent := _dent_surface(surface, hit, push, metal_radius, depth, scrape,
				entry["max_disp"], shell_inverse * panel_transform)
			if dent > 0.0:
				_upload_dent(entry["mesh"], surface)
				if _rig != null:
					_rig.call("update_damage_mounts", mname, surface["index"], surface["vertices"])
				result["max_dent"] = maxf(result["max_dent"], dent)
				updated = true
		if updated:
			result["deformed_meshes"] += 1

	# 2. Трещины и выбивание стёкол.
	result["glass_changes"] = _damage_glass(world_point, severity, radius)

	# 3. Линзы фар.
	_damage_lamp_lenses(world_point, severity)

	# 4. Провисание и отрыв зеркал/бамперов.
	result["detached"] = _damage_detachables(world_point, world_normal, severity, radius)

	# 5. Расшатывание дверей и крышки багажника.
	_damage_hinges(world_point, severity, radius)

	result["total_damage"] = total_damage
	return result


func _in_cabin_safe_zone(p: Vector3) -> bool:
	return (
		p.x >= CABIN_SAFE_MIN.x and p.x <= CABIN_SAFE_MAX.x
		and p.y >= CABIN_SAFE_MIN.y and p.y <= CABIN_SAFE_MAX.y
		and p.z >= CABIN_SAFE_MIN.z and p.z <= CABIN_SAFE_MAX.z
	)


func _dent_surface(surface: Dictionary, hit: Vector3, push: Vector3, radius: float, depth: float,
		scrape: float, max_disp: float, to_shell: Transform3D) -> float:
	var vertices: PackedVector3Array = surface["vertices"]
	var rest: PackedVector3Array = surface["rest"]
	var front_weights: PackedFloat32Array = surface["front_weights"]
	var attributes: PackedByteArray = surface["attributes"]
	var stride: int = surface["stride"]
	var color_offset: int = surface["color_offset"]
	var radius_sq := radius * radius
	var max_dent_sq := 0.0
	for i in vertices.size():
		var weight := 1.0 if front_weights.is_empty() else front_weights[i]
		if weight == 0.0:
			continue
		var vertex := vertices[i]
		var distance_sq := vertex.distance_squared_to(hit)
		if distance_sq >= radius_sq:
			continue
		var shell_point := to_shell * rest[i]
		if _in_cabin_safe_zone(shell_point):
			continue
		var t := 1.0 - sqrt(distance_sq) / radius
		var falloff := t * t * (3.0 - 2.0 * t)
		var crease := sin(rest[i].x * 23.0 + rest[i].z * 19.0) * cos(rest[i].y * 29.0)
		var wrinkle := Vector3(crease * 0.18, absf(crease) * 0.14, -crease * 0.16)
		var offset := (vertex - rest[i] + (push + wrinkle) * (depth * falloff * weight)).limit_length(max_disp)
		var dented := rest[i] + offset
		if vertex.distance_squared_to(dented) < 0.00000025:
			continue
		vertices[i] = dented
		max_dent_sq = maxf(max_dent_sq, offset.length_squared())
		var scuff := minf(0.85, falloff * (0.45 + 0.55 * scrape)) * 0.65
		# Цвет хранится как RGBA8 вперемешку с UV. Меняем только RGB.
		var color := i * stride + color_offset
		attributes[color] = roundi(lerpf(attributes[color], 97.0, scuff))
		attributes[color + 1] = roundi(lerpf(attributes[color + 1], 92.0, scuff))
		attributes[color + 2] = roundi(lerpf(attributes[color + 2], 87.0, scuff))
	surface["vertices"] = vertices
	surface["attributes"] = attributes
	return sqrt(max_dent_sq)


func _upload_dent(mesh: ArrayMesh, surface: Dictionary) -> void:
	var index: int = surface["index"]
	var vertices: PackedVector3Array = surface["vertices"]
	# В несжатом буфере координаты идут подряд перед нормалями и тангентами.
	var bytes := vertices.to_byte_array()
	assert(bytes.size() == vertices.size() * POSITION_BYTES)
	mesh.surface_update_vertex_region(index, 0, bytes)
	mesh.surface_update_attribute_region(index, 0, surface["attributes"])


func _damage_glass(world_point: Vector3, severity: float, radius: float) -> int:
	var changes := 0
	for gname in _glass_states:
		var st: Dictionary = _glass_states[gname]
		var node: MeshInstance3D = st["node"]
		var old_state: int = st["state"]
		if not is_instance_valid(node) or old_state >= GlassState.HEAVILY_CRACKED:
			continue
		var center := node.global_transform * node.mesh.get_aabb().get_center()
		var dist := center.distance_to(world_point)
		var reach := radius + 0.65
		if dist > reach:
			continue
		var dmg := severity * (1.0 - dist / reach) * 1.35
		if dmg <= 0.08:
			continue
		st["hp"] = maxf(0.0, float(st["hp"]) - dmg)
		if gname == "WindowFront" and old_state == GlassState.CRACKED and float(st["hp"]) <= 0.22:
			st["state"] = GlassState.HEAVILY_CRACKED
			node.material_override = _laminated_glass_mat
		elif gname != "WindowFront" and float(st["hp"]) <= 0.22:
			st["state"] = GlassState.BROKEN
			node.visible = false
			_spawn_glass_shards.call_deferred(center)
		elif float(st["hp"]) <= 0.65 and old_state == GlassState.GOOD:
			st["state"] = GlassState.CRACKED
			node.material_override = _cracked_glass_mat
		if int(st["state"]) != old_state:
			changes += 1
			glass_state_changed.emit(gname, old_state, st["state"], shell.to_local(center))
	return changes


func _damage_lamp_lenses(world_point: Vector3, severity: float) -> void:
	for lname in _lens_states:
		var st: Dictionary = _lens_states[lname]
		var node: MeshInstance3D = st["node"]
		if not is_instance_valid(node) or bool(st["broken"]):
			continue
		if node.global_position.distance_to(world_point) <= 0.65 and severity >= 0.25:
			st["hp"] = float(st["hp"]) - severity * 1.4
			if float(st["hp"]) <= 0.25:
				st["broken"] = true
				node.visible = false


func _damage_detachables(world_point: Vector3, world_normal: Vector3, severity: float, radius: float) -> Array:
	var detached_now: Array = []
	for pname in _detach_states:
		var st: Dictionary = _detach_states[pname]
		if bool(st["detached"]):
			continue
		var node: Node3D = st["node"]
		if not is_instance_valid(node):
			continue
		var dist := node.global_position.distance_to(world_point)
		var reach := radius + 0.55
		if dist > reach:
			continue
		var dmg := severity * (1.0 - dist / reach) * 1.25
		st["hp"] = maxf(0.0, float(st["hp"]) - dmg)
		var ratio := 1.0 - float(st["hp"]) / float(st["max_hp"])
		var cfg: Dictionary = st["config"]

		if float(st["hp"]) <= 0.05:
			st["detached"] = true
			detached_now.append(pname)
			var world_transform := node.global_transform
			node.hide()
			_spawn_debris.call_deferred(node, world_transform, world_normal, severity, float(cfg["mass"]))
			part_visual_changed.emit(pname, true)
		elif ratio > 0.25:
			var orig_xf: Transform3D = st["orig_transform"]
			var sag_ang := ratio * 0.24 * float(cfg["sag_sign"])
			node.transform = Transform3D(
				orig_xf.basis * Basis((cfg["hinge_axis"] as Vector3).normalized(), sag_ang),
				orig_xf.origin + Vector3(0.0, -ratio * 0.04, 0.0)
			)
	return detached_now


func _damage_hinges(world_point: Vector3, severity: float, radius: float) -> void:
	for hname in _rattle_states:
		var st: Dictionary = _rattle_states[hname]
		var node: Node3D = st["node"]
		if not is_instance_valid(node):
			continue
		var dist := node.global_position.distance_to(world_point)
		if dist > radius + 0.75:
			continue
		var dmg := severity * (1.0 - dist / (radius + 0.75))
		st["damage"] = clampf(float(st["damage"]) + dmg * 0.75, 0.0, 1.0)


func _spawn_debris(node: Node3D, world_transform: Transform3D, world_normal: Vector3, severity: float, debris_mass: float) -> void:
	if not is_inside_tree() or not is_instance_valid(node) or node.visible:
		return
	var host := get_tree().current_scene
	if host == null or not (node is MeshInstance3D):
		return

	var rb := RigidBody3D.new()
	rb.name = "Debris_" + node.name
	rb.mass = debris_mass
	rb.collision_layer = 0
	rb.collision_mask = 1
	rb.top_level = true

	var copy_mi := MeshInstance3D.new()
	copy_mi.mesh = (node as MeshInstance3D).mesh
	copy_mi.material_override = (node as MeshInstance3D).material_override
	for i in copy_mi.mesh.get_surface_count():
		copy_mi.set_surface_override_material(i, node.get_surface_override_material(i))
	rb.add_child(copy_mi)
	var plate := node.get_node_or_null("PlateFront")
	if plate != null:
		copy_mi.add_child(plate.duplicate(0))

	var aabb := (node as MeshInstance3D).mesh.get_aabb()
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = aabb.size.clamp(Vector3(0.08, 0.08, 0.08), Vector3(1.8, 0.6, 0.6))
	cs.shape = box
	cs.position = aabb.get_center()
	rb.add_child(cs)

	host.add_child(rb)
	rb.global_transform = world_transform
	rb.linear_velocity = world_normal * (2.5 + severity * 4.5) + Vector3.UP * (1.4 + severity * 2.0)
	rb.angular_velocity = Vector3(randf_range(-4.0, 4.0), randf_range(-5.0, 5.0), randf_range(-4.0, 4.0))

	_debris_pool.append(rb)
	if _debris_pool.size() > DEBRIS_LIMIT:
		_debris_pool.pop_front().queue_free()
	var debris_id := rb.get_instance_id()
	get_tree().create_timer(DEBRIS_TTL).timeout.connect(func() -> void:
		if is_instance_id_valid(debris_id):
			var remaining := instance_from_id(debris_id) as RigidBody3D
			_debris_pool.erase(remaining)
			remaining.queue_free()
	)


func _spawn_glass_shards(world_pos: Vector3) -> void:
	if not is_inside_tree() or DisplayServer.get_name() == "headless":
		return
	var host := get_tree().current_scene
	if host == null:
		return
	var p := CPUParticles3D.new()
	p.one_shot = true
	p.explosiveness = 0.92
	p.amount = 28
	p.lifetime = 0.85
	p.direction = Vector3.UP
	p.spread = 110.0
	p.gravity = Vector3.DOWN * 9.8
	p.initial_velocity_min = 1.6
	p.initial_velocity_max = 4.2
	var shard := BoxMesh.new()
	shard.size = Vector3(0.028, 0.022, 0.005)
	var smat := StandardMaterial3D.new()
	smat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	smat.albedo_color = Color(0.84, 0.92, 0.95, 0.68)
	smat.roughness = 0.08
	shard.material = smat
	p.mesh = shard
	host.add_child(p)
	p.global_position = world_pos
	p.emitting = true
	get_tree().create_timer(1.2).timeout.connect(func() -> void:
		if is_instance_valid(p):
			p.queue_free()
	)


func update(dt: float, speed: float) -> void:
	if not enabled:
		return
	_time += dt
	var vib := clampf(speed / 18.0, 0.0, 1.0)
	for hname in _rattle_states:
		var st: Dictionary = _rattle_states[hname]
		var dmg: float = st["damage"]
		if dmg < 0.28:
			continue
		var node: Node3D = st["node"]
		if not is_instance_valid(node):
			continue
		# Не мешаем открытому багажнику, если им управляет open_boot().
		if hname == "Tailgate" and absf(node.rotation.x) > 0.25:
			continue
		var cfg: Dictionary = st["config"]
		var ajar := (dmg - 0.25) * float(cfg["max_ajar"])
		var flutter := sin(_time * (14.0 + dmg * 10.0)) * 0.025 * dmg * vib
		var ang := (ajar + flutter) * float(cfg["sign"])
		node.basis = (st["orig_basis"] as Basis) * Basis((cfg["axis"] as Vector3).normalized(), ang)


func reset_damage() -> void:
	total_damage = 0.0
	impact_count = 0
	_time = 0.0

	for entry: Dictionary in _deform_meshes.values():
		for surf: Dictionary in entry["surfaces"]:
			surf["vertices"] = (surf["rest"] as PackedVector3Array).duplicate()
			surf["attributes"] = (surf["original_attributes"] as PackedByteArray).duplicate()
			_upload_dent(entry["mesh"], surf)
	if _rig != null:
		_rig.call("reset_damage_mounts")

	for gname in _glass_states:
		var st: Dictionary = _glass_states[gname]
		st["hp"] = 1.0
		st["state"] = GlassState.GOOD
		var node: MeshInstance3D = st["node"]
		if is_instance_valid(node):
			node.visible = true
			node.material_override = st["orig_mat"]

	for pname in _detach_states:
		var st: Dictionary = _detach_states[pname]
		st["hp"] = st["max_hp"]
		st["detached"] = false
		var node: Node3D = st["node"]
		if is_instance_valid(node):
			node.visible = true
			node.transform = st["orig_transform"]

	for hname in _rattle_states:
		var st: Dictionary = _rattle_states[hname]
		st["damage"] = 0.0
		var node: Node3D = st["node"]
		if is_instance_valid(node):
			node.basis = st["orig_basis"]

	for lname in _lens_states:
		var st: Dictionary = _lens_states[lname]
		st["hp"] = 1.0
		st["broken"] = false
		var node: MeshInstance3D = st["node"]
		if is_instance_valid(node):
			node.visible = true

	for rb in _debris_pool:
		if is_instance_valid(rb):
			rb.queue_free()
	_debris_pool.clear()


func get_state() -> Dictionary:
	var cracked := 0
	var shattered := 0
	for gname in _glass_states:
		var s: int = _glass_states[gname]["state"]
		if s in [GlassState.CRACKED, GlassState.HEAVILY_CRACKED]:
			cracked += 1
		elif s == GlassState.BROKEN:
			shattered += 1
	var detached_list: Array[String] = []
	for pname in _detach_states:
		if bool(_detach_states[pname]["detached"]):
			detached_list.append(pname)
	return {
		"enabled": enabled,
		"total_damage": total_damage,
		"impacts": impact_count,
		"glass_cracked": cracked,
		"glass_shattered": shattered,
		"detached": detached_list,
	}


func _build_cracked_glass_material() -> StandardMaterial3D:
	# Процедурная текстура паутинки трещин 256x256 (без лишних бинарных файлов).
	var img := Image.create(256, 256, false, Image.FORMAT_RGBA8)
	img.fill(Color(0.76, 0.86, 0.90, 0.30))
	var cx := 128.0
	var cy := 128.0
	for y in 256:
		for x in 256:
			var dx := float(x) - cx
			var dy := float(y) - cy
			var r := sqrt(dx * dx + dy * dy)
			var ang := atan2(dy, dx)
			var spoke := absf(sin(ang * 7.0 + sin(r * 0.07) * 0.35))
			var ring := absf(sin(r * 0.16 + cos(ang * 3.0) * 0.4))
			var is_crack := (spoke < 0.055 and r < 122.0) or (ring < 0.045 and r > 18.0 and r < 110.0)
			if is_crack:
				img.set_pixel(x, y, Color(0.95, 0.98, 1.0, 0.88))
	var tex := ImageTexture.create_from_image(img)
	var m := StandardMaterial3D.new()
	m.resource_name = "niva_glass_cracked"
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_texture = tex
	m.roughness = 0.36
	m.metallic = 0.08
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m
