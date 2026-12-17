extends Node3D
# Only instantiate School. District and SchoolShell cannot enter the slice.
const BOUNDS := AABB(Vector3(-7.7,4.05,3.0),Vector3(10.6,4.4,10.62))
const DETAIL := AABB(Vector3(-7.7,4.345,3.0),Vector3(10.6,3.86,11.0))
var doc := {"version":1,"source":"9ecc86c7140791e254ae2bcfbd655150d6579f03",
	"materials":[],"meshes":[],"draws":[],"boxes":[],"labels":[],"lights":[],"holes":[],"rooms":[]}
var mesh_ids := {}
var mat_ids := {}
var buf: FileAccess
var school
var cube := BoxMesh.new()

func rgba(c: Color) -> Array:
	return [c.r,c.g,c.b,c.a]

func material(m: Material) -> int:
	if mat_ids.has(m): return mat_ids[m]
	var d := {"type":"standard","color":[1,1,1,1],"rough":0.9,"metal":0.0,"asset":""}
	if m is StandardMaterial3D:
		d.color = rgba(m.albedo_color)
		d.rough = m.roughness
		d.metal = m.metallic
		if m.emission_enabled:
			d.emit = rgba(m.emission)
			d.energy = m.emission_energy_multiplier
		if m.albedo_texture:
			d.asset = m.albedo_texture.resource_path
			d.dim = [m.albedo_texture.get_width(),m.albedo_texture.get_height()]
			assert(d.asset.begins_with("res://assets/satire/"))
	elif m is ShaderMaterial:
		d.shader = m.shader.resource_path
		d.type = d.shader.get_file().get_basename()
		for key in ["c1","c2","kind","tint","pleats","depth","sheer"]:
			var value = m.get_shader_parameter(key)
			if value != null: d[key] = rgba(value) if value is Color else value
	else:
		assert(false,"Unknown material")
	mat_ids[m] = doc.materials.size()
	doc.materials.append(d)
	return mat_ids[m]

# Little-endian float32 P3 N3 UV2 RGBA4 then uint32 indices. Retain vertex alpha.
func geometry(mesh: Mesh, crop := false) -> int:
	if mesh_ids.has(mesh): return mesh_ids[mesh]
	assert(mesh.get_surface_count()==1)
	var a := mesh.surface_get_arrays(0)
	var p: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
	var n: PackedVector3Array = a[Mesh.ARRAY_NORMAL]
	var uv = a[Mesh.ARRAY_TEX_UV]
	var colors = a[Mesh.ARRAY_COLOR]
	var ix = a[Mesh.ARRAY_INDEX]
	var count: int = p.size() if ix == null else ix.size()
	var data := PackedFloat32Array()
	var used := {}
	var indices := PackedInt32Array()
	for i in range(0,count,3):
		var tri := [i,i+1,i+2] if ix == null else [ix[i],ix[i+1],ix[i+2]]
		if crop:
			var center: Vector3 = (p[tri[0]]+p[tri[1]]+p[tri[2]])/3.0
			if not DETAIL.has_point(center): continue
		for k in tri:
			if not used.has(k):
				used[k] = used.size()
				var t: Vector2 = uv[k] if uv != null else Vector2.ZERO
				var c: Color = colors[k] if colors != null else Color.WHITE
				data.append_array(PackedFloat32Array(vec203(p[k])+vec203(n[k])+[t.x,t.y]+rgba(c)))
			indices.append(used[k])
	assert(not indices.is_empty())
	mesh_ids[mesh] = doc.meshes.size()
	doc.meshes.append({"offset":buf.get_position(),"vertices":used.size(),"indices":indices.size()})
	buf.store_buffer(data.to_byte_array())
	buf.store_buffer(indices.to_byte_array())
	return mesh_ids[mesh]

func draw(tag: String, mesh: Mesh, m: Material, t: Transform3D, crop := false, custom := Color.BLACK):
	doc.draws.append({"tag":tag,"mesh":geometry(mesh,crop),"mat":material(m),"pose":pose203(t),"custom":rgba(custom)})

func instance(tag: String, mi: MeshInstance3D, crop := false):
	draw(tag,mi.mesh,mi.get_active_material(0),mi.global_transform,crop)

func box(tag: String, body: PhysicsBody3D, t: Transform3D, size: Vector3):
	doc.boxes.append({"tag":tag,"owner":str(school.get_path_to(body)),"bodyPose":pose203(body.global_transform),"pose":pose203(t),
		"size":vec203(size),"layer":body.collision_layer,"mask":body.collision_mask,
		"frozen":body is RigidBody3D and body.freeze,"mass":body.mass if body is RigidBody3D else 0})

func parts(body: PhysicsBody3D, tag: String):
	for child in body.get_children():
		if child is MeshInstance3D: instance(tag,child)
		if child is CollisionShape3D and not child.disabled:
			assert(child.shape is BoxShape3D)
			box(tag,body,child.global_transform,child.shape.size)
			doc.boxes[-1]["localPose"]=pose203(child.transform)

func walls():
	for wall in school.walls:
		var a: AABB = wall.world_aabb()
		var tag := ""
		var lim := BOUNDS
		lim.position.y = 4.35
		lim.size.y = 3.85
		if a.end.y < 4.36: continue
		if is_equal_approx(a.get_center().z,6.0): tag = "North"
		elif is_equal_approx(a.get_center().z,13.81): tag = "South"
		elif is_equal_approx(a.get_center().x,-7.7): tag = "West"
		elif is_equal_approx(a.get_center().x,2.9): tag = "East"
		else: continue
		if tag in ["West","East"]:
			lim.position.x -= 0.1
			lim.size.x += 0.2
		lim.size.z += 0.4
		if not a.intersects(lim): continue
		for child in wall.body.get_children():
			if not child is CollisionShape3D or child.disabled: continue
			var sz: Vector3 = child.shape.size
			var bounds: AABB = child.global_transform * AABB(-sz/2,sz)
			var cut := bounds.intersection(lim)
			if cut.get_volume()>0.000001:
				box(tag,wall.body,Transform3D(Basis(),cut.get_center()),cut.size)
		# Read the source cell transforms explicitly, including MultiMesh holes.
		for j in wall.nv:
			for i in wall.nu:
				if not wall.alive[j*wall.nu+i]: continue
				var t: Transform3D = wall.global_transform * wall._cell_xf(i,j)
				var b: AABB = t * AABB(-Vector3.ONE/2,Vector3.ONE)
				var c := b.intersection(lim)
				if c.get_volume()<0.000001: continue
				var cd := Color(wall.outward.x,float(wall.exterior),wall.outward.z,0)
				draw(tag,cube,school.wall_mat,Transform3D(Basis.from_scale(c.size),c.get_center()),false,cd)

func architecture():
	for cs in school.static_body.get_children():
		if not cs is CollisionShape3D or not cs.shape is BoxShape3D or cs.disabled: continue
		var sz: Vector3 = cs.shape.size
		var a: AABB = cs.global_transform*AABB(-sz/2,sz)
		var b := a.intersection(BOUNDS)
		if b.get_volume() < 0.00001: continue
		if is_equal_approx(a.end.y,4.35) or is_equal_approx(a.position.y,8.2):
			var tag := "Slab" if a.end.y<5 else "Ceiling"
			box(tag,school.static_body,Transform3D(Basis(),b.get_center()),b.size)
			draw(tag,cube,school.slab_mat,Transform3D(Basis.from_scale(b.size),b.get_center()))
		elif DETAIL.has_point(cs.global_position):
			box("Cabinet" if cs.global_position.x>2 else "Table",school.static_body,cs.global_transform,sz)
	for item in school.get_children():
		if item is MeshInstance3D and item.mesh is PlaneMesh and is_equal_approx(item.position.y,4.354):
			var size: Vector2 = item.mesh.size
			var rect := Rect2(Vector2(item.position.x,item.position.z)-size/2,size)
			var cut := rect.intersection(Rect2(-7.7,3,10.6,10.62))
			if cut.get_area()<0.001: continue
			var plane := PlaneMesh.new()
			plane.size = cut.size
			draw("Floor" if cut.get_center().y>6 else "Hall",plane,item.get_active_material(0),
				Transform3D(Basis(),Vector3(cut.get_center().x,item.position.y,cut.get_center().y)))
		if item is MeshInstance3D and item.name in ["Details","Lamps"]:
			instance(str(item.name),item,true)
		if item is Label3D and DETAIL.has_point(item.position):
			doc.labels.append({"text":item.text,"pose":pose203(item.global_transform),
				"font":item.font_size,"pixel":item.pixel_size,"color":rgba(item.modulate)})
	for holder in school.corridor_lamps:
		if DETAIL.has_point(holder.position):
			for mi in holder.get_children(): instance("HallLamp",mi)
	for light in school.lights:
		if DETAIL.has_point(light.position):
			doc.lights.append({"pos":vec203(light.global_position),"color":rgba(light.light_color),
				"energy":light.light_energy,"radius":light.omni_range,"attenuation":light.omni_attenuation,
				"shadows":light.shadow_enabled,"hall":light.get_meta("hall")})

func openings():
	for door in school.doors:
		if not DETAIL.has_point(door.pos): continue
		var leaf = door.leaf
		doc.holes.append({"tag":"North","pos":vec203(door.pos),"width":door.width,"height":door.height})
		doc.door = {"open":pose203(leaf.global_transform),"closed":pose203(leaf.closed_xf),
			"angle":leaf.angle,"hinge":vec203(leaf.hinge)}
		parts(leaf,"Door")
	for win in school.windows:
		if not win.room.begins_with("203"): continue
		doc.holes.append({"tag":"South","pos":vec203(win.pos),"width":win.size.x,"height":win.size.y})
		parts(win.glass,"Glass")
		for entry in win.curtains:
			var style: String = entry[0]
			var pair: Array = school.curtain_data[style][entry[1]]
			var mi = school.get_node("Curtains_"+style)
			draw(style,mi.multimesh.mesh,mi.material_override,pair[0],false,Color(pair[1],0.7,0,0))

func _ready():
	var out := OS.get_cmdline_user_args()[0].trim_prefix("--shots=")
	buf = FileAccess.open(out+"/mesh.bin",FileAccess.WRITE)
	school = preload("res://scenes/school/school_interior.tscn").instantiate()
	add_child(school)
	school.set_lights(1.0)
	for r in [school.room("203"),school.room("Коридор 2 этажа")]:
		var rc: Rect2 = r.rect.intersection(Rect2(-7.7,3,10.6,10.62))
		doc.rooms.append({"title":r.name,"min":vec203(Vector3(rc.position.x,r.y0-0.3,rc.position.y)),
			"max":vec203(Vector3(rc.end.x,r.y1,rc.end.y))})
	walls()
	architecture()
	openings()
	for rb in school.get_children():
		if not rb is RigidBody3D or not DETAIL.has_point(rb.position): continue
		if rb.is_in_group("school_print"): parts(rb,"Poster")
		elif rb.is_in_group("school_furniture"): parts(rb,"Desk" if rb.mass>10 else "Chair")
	buf.close()
	var f := FileAccess.open(out+"/slice.json",FileAccess.WRITE)
	f.store_string(JSON.stringify(doc,"",true,true))
	f.close()
	print("Export: ",doc.meshes.size()," meshes, ",doc.draws.size()," draws, ",doc.boxes.size()," boxes")
	get_tree().quit()
