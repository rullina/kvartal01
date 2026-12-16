class_name BarricadeDesk
extends RigidBody3D
## Парта-баррикада (сборка 25): держит несколько очередей, потом рассыпается в доски. Группа "cover" для ИИ.
const FP := preload("res://scripts/school/furniture_physics.gd")
const MAX_HP := 330.0
var hp := MAX_HP
var broken := false
var _wood := Color(0.55, 0.36, 0.2)
static var _mat: StandardMaterial3D

static func make(pos: Vector3, yaw: float) -> BarricadeDesk:
	var d := BarricadeDesk.new()
	d.position = pos
	d.rotation.y = yaw
	d.mass = 16.0
	d.collision_layer = 1
	d.collision_mask = 1 | 4
	FP.configure(d, true)
	d.add_to_group("cover")
	d.set_meta("cover_radius", 0.65)
	d._visual()
	return d

func _box(c: Vector3, s: Vector3, col: Color) -> void:
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = s; mi.mesh = bm; mi.position = c
	var m := StandardMaterial3D.new(); m.albedo_color = col; m.roughness = 0.8
	mi.material_override = m
	add_child(mi)

func _visual() -> void:
	_box(Vector3(0, 0.735, 0), Vector3(0.52, 0.045, 1.22), Color(0.62, 0.45, 0.28))
	_box(Vector3(0.05, 0.6, 0), Vector3(0.32, 0.035, 1.1), Color(0.5, 0.36, 0.22))
	for z in [-0.55, 0.55]:
		_box(Vector3(0, 0.38, z), Vector3(0.045, 0.665, 0.045), Color(0.2, 0.22, 0.25))
		_box(Vector3(0, 0.025, z), Vector3(0.46, 0.05, 0.05), Color(0.2, 0.22, 0.25))

func bullet_hit(info: Dictionary) -> bool:
	if broken: return false
	var dmg: float = info.get("damage", 30.0)
	hp -= dmg
	var pos: Vector3 = info.get("position", global_position)
	_splinters(pos, 8)
	Sfx.play_at("fence", pos, -10.0)
	var vel: Vector3 = info.get("velocity", Vector3.ZERO)
	apply_impulse(vel.normalized() * minf(dmg, 80.0) * 0.12, pos - global_position)
	if hp <= 0.0: _break(vel)
	return true

func _splinters(pos: Vector3, n: int) -> void:
	var ps := CPUParticles3D.new()
	ps.one_shot = true; ps.amount = n; ps.lifetime = 0.9; ps.explosiveness = 1.0
	ps.direction = Vector3.UP; ps.spread = 80.0
	ps.initial_velocity_min = 1.5; ps.initial_velocity_max = 4.5
	ps.gravity = Vector3(0, -9.0, 0)
	ps.angular_velocity_min = -500; ps.angular_velocity_max = 500
	var q := QuadMesh.new(); q.size = Vector2(0.09, 0.03)
	var m := StandardMaterial3D.new(); m.albedo_color = Color(0.7, 0.52, 0.32); m.cull_mode = BaseMaterial3D.CULL_DISABLED
	q.material = m; ps.mesh = q
	get_tree().current_scene.add_child(ps)
	ps.global_position = pos
	ps.emitting = true
	get_tree().create_timer(1.4).timeout.connect(ps.queue_free)

func _break(vel: Vector3) -> void:
	broken = true
	remove_from_group("cover")
	_splinters(global_position + Vector3(0, 0.7, 0), 40)
	Sfx.play_at("stone", global_position, -2.0)
	var root := get_tree().current_scene
	for i in 6:
		var rb := RigidBody3D.new(); rb.mass = 1.5; rb.collision_layer = 1; rb.collision_mask = 1
		var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(0.08, 0.04, 0.38); cs.shape = sh; rb.add_child(cs)
		var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = sh.size; mi.mesh = bm
		var mt := StandardMaterial3D.new(); mt.albedo_color = Color(0.6, 0.42, 0.26); mi.material_override = mt; rb.add_child(mi)
		root.add_child(rb)
		rb.global_position = global_position + Vector3(randf_range(-0.2, 0.2), 0.5 + randf() * 0.4, randf_range(-0.5, 0.5))
		rb.rotation = Vector3(randf() * 3.0, randf() * 3.0, randf() * 3.0)
		rb.linear_velocity = vel.normalized() * 2.0 + Vector3(randf_range(-2, 2), randf_range(1, 3), randf_range(-2, 2))
		get_tree().create_timer(20.0).timeout.connect(rb.queue_free)
	queue_free()
