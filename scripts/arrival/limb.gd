extends RefCounted
## Отделённый фрагмент получает геометрию и материалы именно этого костюма.
## Исходные ресурсы общие, поэтому заменяем меш только у одного экземпляра.
static func detach(actor: Node3D, hit: PhysicalBone3D, motion: Vector3) -> bool:
	var sk: Skeleton3D = actor.skel
	var root := sk.find_bone(hit.bone_name)
	if root < 0: return false
	var part := RigidBody3D.new()
	part.mass = hit.mass
	part.collision_layer = 16
	part.collision_mask = 1 | 4 | 16
	part.angular_damp = 1.8
	var space := hit.global_transform.orthonormalized()
	var pieces := 0
	for mesh: MeshInstance3D in sk.find_children("*","MeshInstance3D",true,false):
		if mesh.skin == null or mesh.mesh == null: continue
		pieces += _split(mesh,sk,root,space,part)
	if pieces == 0:
		part.free()
		return false
	for bone: PhysicalBone3D in actor.hitboxes:
		var index := sk.find_bone(bone.bone_name)
		if index != root and not _belongs(sk,index,root): continue
		var original := bone.get_child(0) as CollisionShape3D
		var proxy := CollisionShape3D.new()
		proxy.shape = original.shape
		proxy.transform = space.affine_inverse()*original.global_transform
		part.add_child(proxy)
		original.set_deferred("disabled",true)
	actor.get_tree().current_scene.add_child(part)
	part.global_transform = space
	part.linear_velocity = actor.velocity.limit_length(4.0)+motion.normalized()*2.8+Vector3.UP
	part.angular_velocity = Vector3(3.2,-1.7,2.6)
	actor.get_tree().create_timer(30.0).timeout.connect(part.queue_free)
	return true

static func _split(mi: MeshInstance3D, sk: Skeleton3D, root: int, space: Transform3D, part: RigidBody3D) -> int:
	var skin := mi.skin
	var affected := PackedByteArray()
	var pose: Array[Transform3D] = []
	for i in skin.get_bind_count():
		var b := skin.get_bind_bone(i)
		if b < 0: b = sk.find_bone(skin.get_bind_name(i))
		if b < 0: return 0
		affected.append(1 if b == root or _belongs(sk,b,root) else 0)
		pose.append(space.affine_inverse()*sk.global_transform*sk.get_bone_global_pose(b)*skin.get_bind_pose(i))
	if not affected.has(1): return 0
	var remain := ArrayMesh.new()
	var loose := ArrayMesh.new()
	for surface in mi.mesh.get_surface_count():
		var a := mi.mesh.surface_get_arrays(surface)
		var mat := mi.get_active_material(surface)
		if a[Mesh.ARRAY_BONES] == null or a[Mesh.ARRAY_INDEX] == null:
			_add(remain,a,mat)
			continue
		var bones: PackedInt32Array = a[Mesh.ARRAY_BONES]
		var weights: PackedFloat32Array = a[Mesh.ARRAY_WEIGHTS]
		var vertices: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
		var stride := floori(float(bones.size())/vertices.size())
		var select := PackedByteArray()
		for v in vertices.size():
			var influence := 0.0
			for offset in stride:
				var k := v*stride+offset
				if weights[k] > 0 and affected[bones[k]]: influence += weights[k]
			select.append(1 if influence >= 0.5 else 0)
		var original: PackedInt32Array = a[Mesh.ARRAY_INDEX]
		var kept := PackedInt32Array()
		var cut := PackedInt32Array()
		for t in range(0,original.size(),3):
			var i := original[t]
			var j := original[t+1]
			var k := original[t+2]
			if select[i]+select[j]+select[k] >= 2:
				cut.append(i)
				cut.append(j)
				cut.append(k)
			else:
				kept.append(i)
				kept.append(j)
				kept.append(k)
		if not kept.is_empty():
			a[Mesh.ARRAY_INDEX] = kept
			_add(remain,a,mat)
		if cut.is_empty(): continue
		var tool := SurfaceTool.new()
		tool.begin(Mesh.PRIMITIVE_TRIANGLES)
		tool.set_material(mat)
		for v in cut:
			var point := Vector3.ZERO
			for offset in stride:
				var k := v*stride+offset
				if weights[k] > 0: point += (pose[bones[k]]*vertices[v])*weights[k]
			if a[Mesh.ARRAY_TEX_UV] != null: tool.set_uv(a[Mesh.ARRAY_TEX_UV][v])
			tool.add_vertex(point)
		tool.generate_normals()
		if a[Mesh.ARRAY_TEX_UV] != null: tool.generate_tangents()
		tool.commit(loose)
	if loose.get_surface_count() == 0: return 0
	if remain.get_surface_count() == 0:
		mi.hide()
		mi.skin = null
	else:
		for i in mi.mesh.get_surface_count(): mi.set_surface_override_material(i,null)
		mi.mesh = remain
	var chunk := MeshInstance3D.new()
	chunk.mesh = loose
	part.add_child(chunk)
	return 1

static func _add(mesh: ArrayMesh, arrays: Array, mat: Material) -> void:
	var flags := 0
	if arrays[Mesh.ARRAY_BONES] != null and arrays[Mesh.ARRAY_BONES].size() == arrays[Mesh.ARRAY_VERTEX].size()*8:
		flags = Mesh.ARRAY_FLAG_USE_8_BONE_WEIGHTS
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{},flags)
	mesh.surface_set_material(mesh.get_surface_count()-1,mat)

static func _belongs(sk: Skeleton3D, index: int, root: int) -> bool:
	while index >= 0:
		if index == root: return true
		index = sk.get_bone_parent(index)
	return false
