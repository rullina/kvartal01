class_name SwatShield
extends StaticBody3D
## Баллистический щит бойца SWAT: двигается с ним, гасит пули спереди (искры, звон). По ногам и в голову можно.
## Слой коллизии 8: боец его не видит, а лучи пуль видят. После смерти бойца щит падает на пол.
var actor: Node3D
var hits := 0
static func attach(a: Node3D) -> SwatShield:
	var s := SwatShield.new()
	s.actor = a
	s.collision_layer = 8; s.collision_mask = 0
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(0.7, 1.05, 0.07); cs.shape = sh
	s.add_child(cs)
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = sh.size; mi.mesh = bm
	var m := StandardMaterial3D.new(); m.albedo_color = Color(0.13, 0.15, 0.17); m.metallic = 0.5; m.roughness = 0.35
	mi.material_override = m
	s.add_child(mi)
	var win := MeshInstance3D.new(); var wb := BoxMesh.new(); wb.size = Vector3(0.36, 0.14, 0.075); win.mesh = wb
	var wm := StandardMaterial3D.new(); wm.albedo_color = Color(0.4, 0.55, 0.6, 0.6); wm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	win.material_override = wm; win.position = Vector3(0, 0.3, 0.0)
	s.add_child(win)
	a.add_child(s)
	s.position = Vector3(0.0, 0.95, -0.6)
	if a.has_signal("died"): a.died.connect(s._on_died, CONNECT_ONE_SHOT)
	return s

func bullet_hit(info: Dictionary) -> bool:
	hits += 1
	var pos: Vector3 = info.get("position", global_position)
	Sfx.play_at("metal", pos, -4.0)
	var ps := CPUParticles3D.new()
	ps.one_shot = true; ps.amount = 10; ps.lifetime = 0.35; ps.explosiveness = 1.0
	ps.direction = -(info.get("velocity", Vector3.FORWARD) as Vector3).normalized(); ps.spread = 50.0
	ps.initial_velocity_min = 2.0; ps.initial_velocity_max = 6.0
	ps.gravity = Vector3(0, -8.0, 0)
	var q := QuadMesh.new(); q.size = Vector2(0.025, 0.025)
	var m := StandardMaterial3D.new(); m.albedo_color = Color(1.0, 0.8, 0.4); m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	q.material = m; ps.mesh = q
	get_tree().current_scene.add_child(ps); ps.global_position = pos; ps.emitting = true
	get_tree().create_timer(0.6).timeout.connect(ps.queue_free)
	return true

func _on_died(_a) -> void:
	var rb := RigidBody3D.new(); rb.mass = 8.0; rb.collision_layer = 1; rb.collision_mask = 1
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(0.7, 1.05, 0.07); cs.shape = sh; rb.add_child(cs)
	for c in get_children():
		if c is MeshInstance3D: c.reparent(rb)
	get_tree().current_scene.add_child(rb)
	rb.global_transform = global_transform
	rb.linear_velocity = -global_basis.z * 1.5 + Vector3(0, 1.0, 0)
	rb.angular_velocity = Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1))
	get_tree().create_timer(40.0).timeout.connect(func(): if is_instance_valid(rb): rb.queue_free())
	queue_free()
