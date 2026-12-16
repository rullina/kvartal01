extends RefCounted
## Ground рисуется плоскостями с одним общим физическим полом.
var patches: Array[Dictionary] = []
var rain: GPUParticles3D

func capture(district: Node) -> void:
	rain = district.sky.rain
	for plane in district.get_node("Ground").get_children():
		if not plane is MeshInstance3D or not plane.mesh is PlaneMesh: continue
		var kind = plane.get_instance_shader_parameter("kind")
		if kind == null: continue
		patches.append({"local":plane.global_transform.affine_inverse(),
			"half":plane.mesh.size * 0.5, "y":plane.global_position.y, "kind":int(kind)})
	patches.sort_custom(func(a,b): return a.y > b.y)

func sample(p: Vector3) -> int:
	var wet := is_instance_valid(rain) and rain.emitting and rain.amount_ratio > 0.1
	if absf(p.y) < 0.08:
		for tile in patches:
			var v: Vector3 = tile.local * p
			if absf(v.x) > tile.half.x or absf(v.z) > tile.half.y: continue
			if tile.kind == 0: return 2
			if tile.kind == 2: return 3
			break
	return int(wet)
