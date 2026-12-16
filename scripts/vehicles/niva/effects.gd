extends Node3D
## Пар, дым и металлические искры при повреждениях Нивы.

const HOOD_FALLBACK_POS := Vector3(0.0, 0.96, -1.24)
const SPARK_EMITTER_COUNT := 3

var car: Node3D
var model: Node3D
var shell: Node3D
var enabled := false

var engine_damage := 0.0
var spark_bursts := 0
var hood_smoke: CPUParticles3D
var _smoke_mat: StandardMaterial3D
var _spark_emitters: Array[CPUParticles3D] = []
var _spark_slot := 0


func setup(chassis_node: Node3D, skin_model: Node3D) -> void:
	car = chassis_node
	model = skin_model
	if model == null or model.get("uses_glb_model") != true:
		return
	shell = model.get("body") as Node3D
	if shell == null:
		return

	_build_hood_smoke()
	if DisplayServer.get_name() != "headless":
		_build_sparks()
	if car != null and car.has_signal("bottomed") and not car.bottomed.is_connected(_on_bottomed):
		car.bottomed.connect(_on_bottomed)
	enabled = true


func _build_hood_smoke() -> void:
	var anchor := shell.find_child("HoodAnchor", true, false) as Node3D
	hood_smoke = CPUParticles3D.new()
	hood_smoke.name = "HoodSmoke"
	hood_smoke.emitting = false
	hood_smoke.amount = 22
	hood_smoke.lifetime = 1.35
	hood_smoke.direction = Vector3(0.0, 1.0, 0.25).normalized()
	hood_smoke.spread = 28.0
	hood_smoke.gravity = Vector3(0.0, 1.1, 0.0)
	hood_smoke.initial_velocity_min = 0.55
	hood_smoke.initial_velocity_max = 1.25
	hood_smoke.scale_amount_min = 0.09
	hood_smoke.scale_amount_max = 0.34

	var puff := SphereMesh.new()
	puff.radial_segments = 7
	puff.rings = 4
	_smoke_mat = StandardMaterial3D.new()
	_smoke_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_smoke_mat.albedo_color = Color(0.86, 0.88, 0.90, 0.32)
	_smoke_mat.roughness = 0.95
	puff.material = _smoke_mat
	hood_smoke.mesh = puff

	if anchor != null:
		anchor.add_child(hood_smoke)
	else:
		hood_smoke.position = HOOD_FALLBACK_POS
		shell.add_child(hood_smoke)


func on_impact(world_point: Vector3, world_normal: Vector3, impulse: float, sliding := 0.0) -> Dictionary:
	var info := {"engine_damage": engine_damage, "sparks": false}
	if not enabled:
		return info

	var mass := 1210.0
	if car != null and car.get("mass") != null:
		mass = maxf(300.0, float(car.get("mass")))
	var dv := impulse / mass
	if dv < 1.15 and sliding < 1.5:
		return info

	var severity := clampf((dv - 1.15) / 13.5, 0.0, 1.0)
	var local_pt := shell.global_transform.affine_inverse() * world_point

	# 1. Фронтальный удар (моторный отсек Z < -0.85) наращивает перегрев/дым из-под капота.
	if local_pt.z < -0.85 and dv >= 1.8:
		var front_k := clampf((-local_pt.z - 0.85) / 0.95, 0.25, 1.0)
		engine_damage = clampf(engine_damage + severity * 0.42 * front_k, 0.0, 1.0)
		_refresh_hood_smoke()

	# 2. Искры при сильном ударе или скольжении металла.
	if dv >= 2.0 or sliding >= 1.5:
		_spawn_sparks(world_point, world_normal, clampf(severity + sliding * 0.15, 0.2, 1.0))
		spark_bursts += 1
		info["sparks"] = true

	info["engine_damage"] = engine_damage
	return info


func _on_bottomed(point: Vector3, speed: float) -> void:
	if not enabled or speed < 1.2:
		return
	_spawn_sparks(point, Vector3.UP, clampf(speed * 0.25, 0.25, 0.85))
	spark_bursts += 1


func _refresh_hood_smoke() -> void:
	if hood_smoke == null or _smoke_mat == null:
		return
	if engine_damage < 0.28:
		hood_smoke.emitting = false
		return
	hood_smoke.emitting = true
	if engine_damage < 0.62:
		# Светлый пар из радиатора.
		_smoke_mat.albedo_color = Color(0.86, 0.88, 0.90, lerpf(0.20, 0.36, (engine_damage - 0.28) / 0.34))
		hood_smoke.amount = 18
	else:
		# Густой тёмный дым потрёпанного двигателя.
		_smoke_mat.albedo_color = Color(0.24, 0.24, 0.25, lerpf(0.36, 0.52, (engine_damage - 0.62) / 0.38))
		hood_smoke.amount = 28


func update(_dt: float, speed: float) -> void:
	if not enabled or hood_smoke == null:
		return
	# Снос струи пара/дыма назад встречным потоком воздуха при езде.
	var wind := clampf(speed / 16.0, 0.0, 1.0)
	hood_smoke.direction = Vector3(0.0, 1.0, 0.25 + wind * 1.4).normalized()


func _build_sparks() -> void:
	var spark := BoxMesh.new()
	spark.size = Vector3(0.012, 0.012, 0.045)
	var smat := StandardMaterial3D.new()
	smat.albedo_color = Color("ffd27d")
	smat.emission_enabled = true
	smat.emission = Color("ff9d3b")
	smat.emission_energy_multiplier = 4.5
	spark.material = smat
	for i in SPARK_EMITTER_COUNT:
		var p := CPUParticles3D.new()
		p.top_level = true
		p.emitting = false
		p.one_shot = true
		p.explosiveness = 0.95
		p.amount = 24
		p.lifetime = 0.42
		p.spread = 65.0
		p.gravity = Vector3.DOWN * 9.8
		p.initial_velocity_min = 2.5
		p.mesh = spark
		add_child(p)
		_spark_emitters.append(p)


func _spawn_sparks(world_pos: Vector3, world_normal: Vector3, intensity: float) -> void:
	if _spark_emitters.is_empty():
		return
	var p := _spark_emitters[_spark_slot]
	_spark_slot = (_spark_slot + 1) % _spark_emitters.size()
	p.global_position = world_pos
	p.direction = (world_normal + Vector3.UP * 0.35).normalized()
	p.initial_velocity_max = 5.5 + intensity * 3.5
	p.restart()


func reset_effects() -> void:
	engine_damage = 0.0
	spark_bursts = 0
	for p in _spark_emitters:
		p.emitting = false
	_refresh_hood_smoke()


func get_state() -> Dictionary:
	return {
		"enabled": enabled,
		"engine_damage": engine_damage,
		"smoke_active": hood_smoke != null and hood_smoke.emitting,
		"spark_bursts": spark_bursts,
	}
