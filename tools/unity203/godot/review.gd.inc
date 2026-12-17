extends Node3D
# Additional visual QA. Load only the exported streams and res:// materials.
# No School instance, game environment, characters or controller in this scene.
func v(a: Array, i:=0) -> Vector3:
	return Vector3(a[i],a[i+1],a[i+2])

func xf(a: Array) -> Transform3D:
	return Transform3D(Basis(v(a,3),v(a,6),v(a,9)),v(a))

func color(a: Array) -> Color:
	return Color(a[0],a[1],a[2],a[3])

func surface(s: Dictionary) -> Material:
	if s.type=="standard":
		var mat := StandardMaterial3D.new()
		mat.albedo_color=color(s.color)
		mat.metallic=s.metal
		mat.roughness=s.rough
		if s.asset!="": mat.albedo_texture=load(s.asset)
		if mat.albedo_color.a<1.0:
			mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA
			mat.cull_mode=BaseMaterial3D.CULL_DISABLED
		if s.has("emit"):
			mat.emission_enabled=true
			mat.emission=color(s.emit)
			mat.emission_energy_multiplier=s.energy
		return mat
	var mat := ShaderMaterial.new()
	mat.shader=load(s.shader)
	for key in ["c1","c2","kind","tint","depth","pleats","sheer"]:
		if s.has(key):
			mat.set_shader_parameter(key,color(s[key]) if s[key] is Array else s[key])
	return mat

func read_geometry(f: FileAccess, layout: Dictionary) -> ArrayMesh:
	f.seek(int(layout.offset))
	var p := PackedVector3Array()
	var n := PackedVector3Array()
	var uv := PackedVector2Array()
	var c := PackedColorArray()
	for i in int(layout.vertices):
		p.append(Vector3(f.get_float(),f.get_float(),f.get_float()))
		n.append(Vector3(f.get_float(),f.get_float(),f.get_float()))
		uv.append(Vector2(f.get_float(),f.get_float()))
		c.append(Color(f.get_float(),f.get_float(),f.get_float(),f.get_float()))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX]=p
	arrays[Mesh.ARRAY_NORMAL]=n
	arrays[Mesh.ARRAY_TEX_UV]=uv
	arrays[Mesh.ARRAY_COLOR]=c
	arrays[Mesh.ARRAY_INDEX]=f.get_buffer(int(layout.indices)*4).to_int32_array()
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
	return mesh

func _ready():
	var path := OS.get_cmdline_user_args()[0].trim_prefix("--shots=")
	var d: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(path+"/slice.json"))
	var f := FileAccess.open(path+"/mesh.bin",FileAccess.READ)
	var meshes := []
	for m in d.meshes: meshes.append(read_geometry(f,m))
	f.close()
	var mats := []
	for m in d.materials: mats.append(surface(m))
	for item in d.draws:
		var mi := MultiMeshInstance3D.new()
		var mm := MultiMesh.new()
		mm.transform_format=MultiMesh.TRANSFORM_3D
		mm.use_custom_data=true
		mm.mesh=meshes[int(item.mesh)]
		mm.instance_count=1
		mm.set_instance_transform(0,xf(item.pose))
		mm.set_instance_custom_data(0,color(item.custom))
		mi.multimesh=mm
		mi.material_override=mats[int(item.mat)]
		add_child(mi)
	for label in d.labels:
		var node := Label3D.new()
		node.transform=xf(label.pose)
		node.text=label.text
		node.modulate=color(label.color)
		node.font_size=int(label.font)
		node.pixel_size=label.pixel
		node.outline_size=0
		node.shaded=true
		add_child(node)
	for l in d.lights:
		var lamp := OmniLight3D.new()
		lamp.light_color=color(l.color)
		lamp.position=v(l.pos)
		lamp.light_energy=l.energy
		lamp.omni_range=l.radius
		lamp.omni_attenuation=l.attenuation
		lamp.shadow_enabled=l.shadows
		add_child(lamp)
	var cam := Camera3D.new()
	add_child(cam)
	for name_ in ["room_203","room_203_overview"]:
		var shot: Dictionary=JSON.parse_string(FileAccess.get_file_as_string(path+"/"+name_+".json"))
		cam.transform=xf(shot.pose)
		cam.fov=shot.fov
		cam.near=shot.nearClip
		cam.far=shot.farClip
		for i in 6: await RenderingServer.frame_post_draw
		var image := get_viewport().get_texture().get_image()
		assert(image.get_size()==Vector2i(1024,576))
		assert(image.save_png(path+"/replay_"+name_+".png")==OK)
		print("Replay: ",name_)
	get_tree().quit()
