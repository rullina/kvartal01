extends Node3D
# Survey only. A blocked approach is useful evidence, not a failure of the export.
func _ready() -> void:
	var school = preload("res://scenes/school/school_interior.tscn").instantiate()
	add_child(school)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var space := get_world_3d().direct_space_state
	var q := PhysicsShapeQueryParameters3D.new()
	var cap := CapsuleShape3D.new()
	cap.radius=0.29
	cap.height=1.74
	q.shape=cap
	q.collision_mask=1
	print("Internal openings, 0.58 x 1.74 m capsule. Side probes 0.03 m from each jamb.")
	for d in school.doors:
		if d.wall.exterior: continue
		var clear := 0
		var offset: float = d.width/2.0 - cap.radius - 0.03
		var center: Vector3 = d.pos + Vector3.UP*0.89
		for dx in [-offset,0.0,offset]:
			q.transform=Transform3D(Basis.IDENTITY,center+d.basis.x*dx)
			if space.intersect_shape(q,1).is_empty(): clear+=1
		var result := "free"
		for i in range(-24,25):
			q.transform=Transform3D(Basis.IDENTITY,center+d.basis.z*(i*0.05))
			var hits := space.intersect_shape(q,1)
			if not hits.is_empty():
				var collider = hits[0].collider
				var kind: String = collider.get_class()
				if collider is RigidBody3D and collider in school.props:
					kind = "chair" if collider.mass==4 else "desk"
				result = "blocked by %s at %s" % [kind,q.transform.origin]
				break
		print("pos=%s  %.2f x %.2f m  threshold=%d/3  straight +/-1.20 m: %s" % [
			d.pos,d.width,d.height,clear,result])
	get_tree().quit()
