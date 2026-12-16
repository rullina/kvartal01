extends StaticBody3D
## Фонарь (уличный, настенный или прожектор стадиона). Группа breakable_lamp.
## break_lamp() — разбить (пулей, взрывом); set_powered(on) — включить/выключить (рассвет).

signal broken_signal(lamp: Node3D)

var lights: Array[Light3D] = []
var bulbs: Array[MeshInstance3D] = []
var cones: Array[Node3D] = []
var energies: Array[float] = []
var powered := true
var broken := false
var flood := false
var _flicker := 0.0
var _sparks: CPUParticles3D

func setup(light_list: Array[Light3D], bulb_list: Array[MeshInstance3D], box_size: Vector3, is_flood := false) -> void:
	lights = light_list; bulbs = bulb_list; flood = is_flood
	for l in lights: energies.append(l.light_energy)
	collision_layer = 1; collision_mask = 0
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = box_size
	cs.shape = sh; add_child(cs)
	add_to_group("breakable_lamp")

func bullet_hit(info: Dictionary) -> bool:
	info["is_target"] = false
	var was := broken
	break_lamp(info.get("velocity", Vector3.DOWN))
	return not was

func break_lamp(dir := Vector3.DOWN) -> void:
	if broken or flood: return   # прожекторы стадиона неуязвимы: без них в игре ничего не видно
	broken = true
	_flicker = 0.22
	var at := global_position
	if has_node("/root/Sfx"):
		get_node("/root/Sfx").play_at("glass", at, -2.0)
	_spawn_sparks(dir)

func set_powered(on: bool) -> void:
	if powered == on: return
	powered = on
	_apply(on and not broken)

func is_lit() -> bool:
	return powered and not broken

func _process(dt: float) -> void:
	if _flicker > 0.0:
		_flicker -= dt
		_apply(_flicker > 0.0 and randf() < 0.5 and powered)

func _apply(on: bool) -> void:
	for i in lights.size():
		lights[i].visible = on
	for b in bulbs:
		var m := b.material_override as StandardMaterial3D
		if m: m.emission_energy_multiplier = (m.get_meta("e", 4.0) as float) if on else 0.0
	for c in cones: c.visible = on

func _spawn_sparks(dir: Vector3) -> void:
	var p := CPUParticles3D.new()
	p.one_shot = true; p.emitting = false; p.amount = 46; p.lifetime = 1.1; p.explosiveness = 0.9
	var q := QuadMesh.new(); q.size = Vector2(0.035, 0.035)
	var m := StandardMaterial3D.new(); m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED; m.albedo_color = Color(0.75, 0.9, 1.0)
	m.emission_enabled = true; m.emission = Color(0.6, 0.85, 1.0); m.emission_energy_multiplier = 6.0
	q.material = m; p.mesh = q
	p.direction = (dir.normalized() + Vector3.UP * 0.3) if dir.length() > 0.01 else Vector3.DOWN
	p.spread = 70.0; p.initial_velocity_min = 2.0; p.initial_velocity_max = 7.0
	p.gravity = Vector3(0, -9.8, 0); p.scale_amount_min = 0.5; p.scale_amount_max = 1.4
	add_child(p); p.emitting = true
	get_tree().create_timer(2.0).timeout.connect(p.queue_free)
