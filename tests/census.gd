extends "res://tests/integration.gd"
## Перепись узлов для оптимизации: сколько мешей, мультимешей, источников света (с тенями), частиц.
func _ready():
	await _start_world()
	await wait_frames(30)
	var mesh := 0; var mm := 0; var mm_inst := 0; var omni := 0; var omni_sh := 0; var spot := 0; var spot_sh := 0
	var particles := 0; var col := 0; var bodies := 0; var tris := 0
	var by_parent := {}
	var stack: Array[Node] = [get_tree().root]
	while stack.size():
		var n: Node = stack.pop_back()
		for c in n.get_children(): stack.append(c)
		if n is MeshInstance3D:
			mesh += 1
			by_parent[n.get_parent().name] = by_parent.get(n.get_parent().name, 0) + 1
		elif n is MultiMeshInstance3D:
			mm += 1; mm_inst += n.multimesh.instance_count
			if n.multimesh.mesh: tris += n.multimesh.instance_count * (n.multimesh.mesh.get_faces().size() / 3 if n.multimesh.instance_count < 50000 else 12)
		elif n is OmniLight3D:
			omni += 1
			if n.shadow_enabled: omni_sh += 1
		elif n is SpotLight3D:
			spot += 1
			if n.shadow_enabled: spot_sh += 1
		elif n is GPUParticles3D or n is CPUParticles3D: particles += 1
		elif n is CollisionShape3D: col += 1
		if n is PhysicsBody3D: bodies += 1
	print("[census] mesh=%d multimesh=%d (instances %d) omni=%d (shadow %d) spot=%d (shadow %d) particles=%d collision_shapes=%d bodies=%d" % [mesh, mm, mm_inst, omni, omni_sh, spot, spot_sh, particles, col, bodies])
	var keys := by_parent.keys(); keys.sort_custom(func(a, b): return by_parent[a] > by_parent[b])
	for k in keys.slice(0, 10): print("[census]   ", k, " ", by_parent[k])
	get_tree().quit()
