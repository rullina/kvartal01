extends Node3D
## Единый визуальный и headless-стенд Нивы (этапы V2 + V3 + V4 + V5, Godot 4.6.2 Forward+).
## Клавиши: 1..6 камеры, L день/вечер, B багажник, H фары, K стоп, R колёса,
## A/D руль, W/S RPM/скорость, G КПП (R/N/1), Space ручник,
## F1..F4 тестовые удары V4+V5, F5 полный сброс повреждений и эффектов.

const NivaScript = preload("res://scripts/arrival/niva.gd")
const CabinScript = preload("res://scripts/vehicles/drive/cabin.gd")
const DamageScript = preload("res://scripts/vehicles/niva/damage.gd")
const EffectsScript = preload("res://scripts/vehicles/niva/effects.gd")

const EXPECTED_HUBS := [
	Vector3(-0.715, 0.346, -1.10),
	Vector3(-0.700, 0.346,  1.10),
	Vector3( 0.715, 0.346, -1.10),
	Vector3( 0.700, 0.346,  1.10),
]

class MockCar extends Node3D:
	var mass := 1210.0
	var steer := 0.0
	var rpm := 850.0
	var speed := 0.0
	var gear := 1
	var hand := false

var niva: Node3D
var cabin: Node3D
var damage: Node3D
var effects: Node3D
var mock_car := MockCar.new()
var cam: Camera3D
var sun: DirectionalLight3D
var env: WorldEnvironment
var hud: Label

var _evening := false
var _boot_open := false
var _headlamps_on := true
var _brake_on := false
var _spin_on := false
var _dist := 0.0
var _cam_idx := 0

const CAMERA_PRESETS := [
	{"name": "1: Перед 3/4", "pos": Vector3(-3.3, 1.75, -3.5), "look": Vector3(0.0, 0.82, 0.0), "fov": 46.0},
	{"name": "2: Зад 3/4", "pos": Vector3(3.3, 1.75, 3.5), "look": Vector3(0.0, 0.82, 0.0), "fov": 46.0},
	{"name": "3: Бок / база 2.20 м", "pos": Vector3(-4.6, 0.95, 0.0), "look": Vector3(0.0, 0.78, 0.0), "fov": 38.0},
	{"name": "4: Открытый багажник", "pos": Vector3(2.8, 1.7, 3.3), "look": Vector3(0.0, 1.05, 1.1), "fov": 48.0},
	{"name": "5: Водитель 1P (салон V3)", "pos": Vector3(-0.411, 1.215, 0.065), "look": Vector3(-0.411, 1.08, -2.5), "fov": 72.0},
	{"name": "6: Приборка и руль крупно", "pos": Vector3(-0.411, 1.11, -0.02), "look": Vector3(-0.411, 1.01, -0.45), "fov": 52.0},
]


func _ready() -> void:
	_build_stage()
	niva = NivaScript.new()
	niva.name = "Niva"
	add_child(niva)
	add_child(mock_car)

	cabin = CabinScript.new()
	cabin.name = "Cabin"
	niva.add_child(cabin)
	cabin.call("build", niva)
	cabin.call("interior", true)

	damage = DamageScript.new()
	damage.name = "Damage"
	niva.add_child(damage)
	damage.call("setup", mock_car, niva)

	effects = EffectsScript.new()
	effects.name = "Effects"
	niva.add_child(effects)
	effects.call("setup", mock_car, niva)

	if DisplayServer.get_name() == "headless":
		_run_headless_checks.call_deferred()
		return

	_apply_lighting()
	_apply_camera(0)
	_apply_vehicle_state()
	_update_hud()


func _build_stage() -> void:
	var floor_mesh := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(28.0, 28.0)
	floor_mesh.mesh = plane
	var fmat := StandardMaterial3D.new()
	fmat.albedo_color = Color("3a3d40")
	fmat.roughness = 0.92
	floor_mesh.material_override = fmat
	add_child(floor_mesh)

	sun = DirectionalLight3D.new()
	sun.shadow_enabled = true
	add_child(sun)

	env = WorldEnvironment.new()
	var e := Environment.new()
	var sky := Sky.new()
	var smat := ProceduralSkyMaterial.new()
	sky.sky_material = smat
	e.sky = sky
	e.background_mode = Environment.BG_SKY
	e.tonemap_mode = Environment.TONE_MAPPER_ACES
	env.environment = e
	add_child(env)

	cam = Camera3D.new()
	cam.near = 0.035
	cam.far = 250.0
	cam.current = true
	add_child(cam)

	var layer := CanvasLayer.new()
	add_child(layer)
	hud = Label.new()
	hud.position = Vector2(16, 16)
	layer.add_child(hud)


func _apply_lighting() -> void:
	var smat := env.environment.sky.sky_material as ProceduralSkyMaterial
	if _evening:
		sun.rotation_degrees = Vector3(-12.0, -45.0, 0.0)
		sun.light_color = Color("ffb57a")
		sun.light_energy = 0.65
		smat.sky_top_color = Color("182235")
		smat.sky_horizon_color = Color("4f3c38")
		env.environment.ambient_light_energy = 0.35
	else:
		sun.rotation_degrees = Vector3(-42.0, -35.0, 0.0)
		sun.light_color = Color("fff6e8")
		sun.light_energy = 1.65
		smat.sky_top_color = Color("5a84b8")
		smat.sky_horizon_color = Color("bfd2e0")
		env.environment.ambient_light_energy = 0.85


func _apply_camera(idx: int) -> void:
	_cam_idx = clampi(idx, 0, CAMERA_PRESETS.size() - 1)
	var p: Dictionary = CAMERA_PRESETS[_cam_idx]
	cam.fov = p["fov"]
	if _cam_idx == 4 and cabin.get("driver_eye") != null:
		cam.position = cabin.get("driver_eye")
	else:
		cam.position = p["pos"]
	cam.look_at(p["look"], Vector3.UP)
	if _cam_idx == 3 and not _boot_open:
		_boot_open = true
		_apply_vehicle_state()


func _apply_vehicle_state() -> void:
	niva.call("open_boot", 1.0 if _boot_open else 0.0)
	for beam in niva.get("lamps"):
		beam.visible = _headlamps_on
	var lamp_m: StandardMaterial3D = niva.get("lamp")
	lamp_m.emission_energy_multiplier = 4.2 if _headlamps_on else 0.0
	if cabin.has_method("set_backlight"):
		cabin.call("set_backlight", _headlamps_on)
	niva.call("drive", _dist, 1.0 if _spin_on else 0.0, 1.0 if _brake_on else 0.0)
	cabin.call("update", mock_car)


func _update_hud() -> void:
	if hud == null:
		return
	var mode := "GLB (V2..V5)" if niva.get("uses_glb_model") else "PROCEDURAL FALLBACK"
	var st: Dictionary = damage.call("get_state")
	var ef: Dictionary = effects.call("get_state")
	hud.text = "[Стенд] %s | %s | Урон: %.0f%% | Мотор: %.0f%% (%s) | F1-F4 удары, F5 сброс" % [
		mode,
		CAMERA_PRESETS[_cam_idx]["name"],
		float(st["total_damage"]) * 100.0,
		float(ef["engine_damage"]) * 100.0,
		"Дым" if bool(ef["smoke_active"]) else "Норма",
	]


func _trigger_hit(pt: Vector3, nrm: Vector3, imp: float, slide: float) -> void:
	damage.call("apply_impact", pt, nrm, imp, slide)
	effects.call("on_impact", pt, nrm, imp, slide)


func _unhandled_input(event: InputEvent) -> void:
	if not (event is InputEventKey) or not event.pressed or event.echo:
		return
	match event.keycode:
		KEY_1: _apply_camera(0)
		KEY_2: _apply_camera(1)
		KEY_3: _apply_camera(2)
		KEY_4: _apply_camera(3)
		KEY_5: _apply_camera(4)
		KEY_6: _apply_camera(5)
		KEY_L:
			_evening = not _evening
			_apply_lighting()
		KEY_B:
			_boot_open = not _boot_open
			_apply_vehicle_state()
		KEY_H:
			_headlamps_on = not _headlamps_on
			_apply_vehicle_state()
		KEY_K:
			_brake_on = not _brake_on
			_apply_vehicle_state()
		KEY_R:
			_spin_on = not _spin_on
		KEY_G:
			mock_car.gear = -1 if mock_car.gear == 1 else (0 if mock_car.gear == -1 else 1)
			_apply_vehicle_state()
		KEY_SPACE:
			mock_car.hand = not mock_car.hand
			_apply_vehicle_state()
		KEY_F1:
			_trigger_hit(Vector3(-0.55, 0.72, -1.68), Vector3(0.25, 0.05, 0.96).normalized(), 8200.0, 1.5)
		KEY_F2:
			_trigger_hit(Vector3(0.82, 0.96, -0.15), Vector3(-0.98, 0.05, 0.15).normalized(), 9500.0, 2.2)
		KEY_F3:
			_trigger_hit(Vector3(0.25, 0.76, 1.82), Vector3(-0.1, 0.05, -0.99).normalized(), 8800.0, 1.2)
		KEY_F4:
			_trigger_hit(Vector3(0.0, 0.78, -1.65), Vector3(0.0, 0.1, 0.99).normalized(), 17500.0, 3.0)
		KEY_F5:
			damage.call("reset_damage")
			effects.call("reset_effects")
	_update_hud()


func _process(dt: float) -> void:
	if DisplayServer.get_name() == "headless":
		return
	var steer_in := (1.0 if Input.is_key_pressed(KEY_A) else 0.0) - (1.0 if Input.is_key_pressed(KEY_D) else 0.0)
	mock_car.steer = move_toward(mock_car.steer, steer_in * 0.45, dt * 1.6)
	if Input.is_key_pressed(KEY_W):
		mock_car.rpm = minf(6000.0, mock_car.rpm + dt * 2600.0)
		mock_car.speed = minf(38.0, mock_car.speed + dt * 14.0)
	elif Input.is_key_pressed(KEY_S):
		mock_car.rpm = maxf(850.0, mock_car.rpm - dt * 3000.0)
		mock_car.speed = maxf(0.0, mock_car.speed - dt * 18.0)
	if _spin_on and niva != null:
		_dist += dt * 4.0
		niva.call("drive", _dist, 1.0, 1.0 if _brake_on else 0.0)
	if cabin != null:
		cabin.call("update", mock_car)
	if damage != null:
		damage.call("update", dt, absf(mock_car.speed))
	if effects != null:
		effects.call("update", dt, absf(mock_car.speed))
	_update_hud()


var checks := 0
var failures := 0

func check(cond: bool, label: String) -> void:
	checks += 1
	if cond:
		print("[niva_visual] OK: " + label)
	else:
		failures += 1
		push_error("[niva_visual] FAIL: " + label)

func _run_headless_checks() -> void:
	var body_node: Node3D = niva.get("body")
	var lid_node: Node3D = niva.get("lid")
	var w_arr: Array = niva.get("wheels")
	var l_arr: Array = niva.get("lamps")

	check(body_node != null and body_node.name == "Shell", "V2: body/Shell exists")
	check(lid_node != null and lid_node.name == "Tailgate", "V2: lid/Tailgate exists")
	check(w_arr.size() == 4, "V2: 4 wheels present")
	check(l_arr.size() == 2 and l_arr[0].position.x < 0.0 and l_arr[1].position.x > 0.0, "V2: 2 lamps [L, R]")
	var expect_glb := not "--niva-fallback" in OS.get_cmdline_user_args()
	check(niva.get("uses_glb_model") == expect_glb, "V2: requested model active")

	if niva.get("uses_glb_model"):
		for i in mini(4, w_arr.size()):
			var w: Node3D = w_arr[i]
			var err := w.position.distance_to(EXPECTED_HUBS[i])
			check(err <= 0.02, "V2: wheel[%d] hub aligned (err=%.4f m)" % [i, err])
		check(cabin.get("uses_glb_interior") == true, "V3: cabin bound to GLB InteriorRig")
		check((cabin.get("exterior") as Array).is_empty(), "V3: exterior glass not hidden")
		check(damage.get("enabled") == true, "V4: damage enabled on GLB")

		var hit1: Dictionary = damage.call("apply_impact", Vector3(-0.55, 0.72, -1.68), Vector3(0.2, 0.05, 0.98).normalized(), 9500.0, 1.8)
		check(int(hit1["deformed_meshes"]) > 0 and float(hit1["max_dent"]) > 0.02, "V5: dent applied")
		damage.call("reset_damage")
		check(is_zero_approx(float((damage.call("get_state") as Dictionary)["total_damage"])), "V5: reset_damage() clean")
		await _check_bodywork(body_node)
		await _check_glass_and_debris(body_node)

		effects.call("on_impact", Vector3(-0.68, 0.45, -1.25), Vector3(0.3, 0.05, 0.95).normalized(), 14000.0, 2.2)
		effects.call("on_impact", Vector3(0.0, 0.78, -1.65), Vector3(0.0, 0.1, 0.99).normalized(), 15000.0, 2.0)
		var ef_st: Dictionary = effects.call("get_state")
		check(float(ef_st["engine_damage"]) >= 0.28 and bool(ef_st["smoke_active"]), "V6: frontal hits activate hood steam/smoke")
		check(int(ef_st["spark_bursts"]) >= 2, "V6: metallic spark bursts registered")
		effects.call("reset_effects")
		var ef_reset: Dictionary = effects.call("get_state")
		check(is_zero_approx(float(ef_reset["engine_damage"])) and not ef_reset["smoke_active"], "V6: reset clears smoke")
	else:
		check(not damage.get("enabled") and not effects.get("enabled"), "fallback: model-specific damage and effects disabled")

	print("[niva_visual] checks=%d failures=%d" % [checks, failures])
	get_tree().quit(0 if failures == 0 else 1)

func _check_bodywork(body_node: Node3D) -> void:
	var frame := body_node.find_child("ShellFrame", true, false) as MeshInstance3D
	var headlamp := body_node.find_child("HeadlampL", true, false) as Node3D
	var beam := body_node.find_child("HeadlampSpotL", true, false) as Node3D
	var bumper := body_node.find_child("FrontBumper", true, false) as MeshInstance3D
	var plate := bumper.get_node_or_null("PlateFront") as Node3D if bumper else null
	check(frame != null and headlamp != null and beam != null and plate != null, "bodywork: fixtures are mounted")
	if not (frame and headlamp and beam and plate):
		return
	var hit: Dictionary = damage.call("apply_impact", Vector3(-0.77, 0.29, -1.87), Vector3.BACK, 4900.0)
	check(float(hit["max_dent"]) >= 0.055, "bodywork: moderate impact at collision boundary leaves a dent")
	damage.call("reset_damage")
	var instruments := {}
	for i in frame.mesh.get_surface_count():
		var material := frame.mesh.surface_get_material(i)
		if material and ("interior" in material.resource_name or material.resource_name == "niva_glass"):
			instruments[i] = frame.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX]
	damage.call("apply_impact", Vector3(-0.43, 1.0, -0.41), Vector3.BACK, 14000.0)
	var instruments_unchanged := not instruments.is_empty()
	for i in instruments:
		instruments_unchanged = instruments_unchanged and frame.mesh.surface_get_arrays(i)[Mesh.ARRAY_VERTEX] == instruments[i]
	check(instruments_unchanged, "bodywork: dashboard and interior geometry stay rigid")
	damage.call("reset_damage")
	var lamp_start := headlamp.global_position
	var beam_start := beam.global_position
	damage.call("apply_impact", lamp_start, Vector3.BACK, 11000.0)
	var shift := headlamp.global_position - lamp_start
	check(shift.length() > 0.01 and beam.global_position.is_equal_approx(beam_start + shift), "bodywork: lamp and beam move together")
	damage.call("reset_damage")
	check(headlamp.global_position.is_equal_approx(lamp_start) and beam.global_position.is_equal_approx(beam_start), "bodywork: reset restores lamp assembly")
	damage.call("apply_impact", bumper.global_position, Vector3.BACK, 19500.0)
	check(not bumper.visible and not plate.is_visible_in_tree(), "bodywork: front plate leaves with the bumper")
	await get_tree().process_frame
	var debris := get_node_or_null("Debris_FrontBumper")
	check(debris != null and debris.find_child("PlateFront", true, false) != null, "bodywork: detached bumper carries its plate")
	damage.call("reset_damage")
	check(plate.is_visible_in_tree(), "bodywork: reset restores the front plate")
	_check_nose_seams(frame)

func _check_nose_seams(frame: MeshInstance3D) -> void:
	# Читаем рабочие вершины: headless-рендерер не возвращает обновления буфера меша.
	var surfaces := {}
	for surface: Dictionary in damage.get("_deform_meshes")["ShellFrame"]["surfaces"]:
		surfaces[frame.mesh.surface_get_material(surface["index"]).resource_name] = surface
	var seam_points := {
		"niva_accessories": Vector3(-0.44889, 0.90124, -1.62587),
		"niva_chassis": Vector3(-0.27771, 0.43352, -1.61529),
	}
	damage.call("apply_impact", Vector3(-0.55, 0.72, -1.68), Vector3(0.25, 0.05, 0.96).normalized(), 8200.0, 1.5)
	for i in 4:
		damage.call("apply_impact", Vector3(0.0, 0.78, -1.65), Vector3(0.0, 0.1, 0.99).normalized(), 17500.0, 3.0)
	var paint: Dictionary = surfaces["niva_bodyshell"]
	for material: String in seam_points:
		check(surfaces.has(material), "nose seam: %s follows the front panel" % material)
		if not surfaces.has(material):
			continue
		var support: Dictionary = surfaces[material]
		var anchor := frame.to_local(seam_points[material])
		var a := _closest_vertex(paint["rest"], anchor)
		var b := _closest_vertex(support["rest"], anchor)
		check(paint["rest"][a].distance_to(support["rest"][b]) < 0.002, "nose seam: %s vertices meet at rest" % material)
		check(paint["vertices"][a].distance_to(paint["rest"][a]) > 0.30, "nose seam: %s test dents the panel beyond 30 cm" % material)
		check(paint["vertices"][a].distance_to(support["vertices"][b]) < 0.002, "nose seam: %s stays closed after repeated hits" % material)
	damage.call("reset_damage")
	for material in surfaces:
		check(surfaces[material]["vertices"] == surfaces[material]["rest"], "nose seam: %s resets" % material)

func _closest_vertex(vertices: PackedVector3Array, point: Vector3) -> int:
	var nearest := 0
	for i in range(1, vertices.size()):
		if point.distance_squared_to(vertices[i]) < point.distance_squared_to(vertices[nearest]):
			nearest = i
	return nearest

func _check_glass_and_debris(body_node: Node3D) -> void:
	var windscreen := body_node.find_child("WindowFront", true, false) as MeshInstance3D
	var side_glass := body_node.find_child("WindowDoorL", true, false) as MeshInstance3D
	var opposite_glass := body_node.find_child("WindowDoorR", true, false) as MeshInstance3D
	var bumper := body_node.find_child("RearBumper", true, false) as MeshInstance3D
	check(windscreen != null and side_glass != null and opposite_glass != null and bumper != null, "V4/V6: required damage parts present")
	if not (windscreen and side_glass and opposite_glass and bumper):
		return
	var original_windscreen := windscreen.material_override
	check(original_windscreen is StandardMaterial3D and original_windscreen.transparency == BaseMaterial3D.TRANSPARENCY_ALPHA, "V3: windshield material uses alpha")
	var other_car := NivaScript.new()
	add_child(other_car)
	var other_windscreen := other_car.body.find_child("WindowFront", true, false) as MeshInstance3D
	var other_material := other_windscreen.material_override
	var transitions: Array[int] = []
	damage.connect("glass_state_changed", func(part_id: String, _old: int, next: int, _point: Vector3) -> void:
		if part_id == "WindowFront":
			transitions.append(next)
	)
	var windscreen_center := windscreen.to_global(windscreen.get_aabb().get_center())
	for i in 3:
		damage.call("apply_impact", windscreen_center, Vector3.BACK, 18000.0)
	check(windscreen.visible and windscreen.material_override != original_windscreen, "V4: laminated windscreen remains in frame")
	check(transitions == [DamageScript.GlassState.CRACKED, DamageScript.GlassState.HEAVILY_CRACKED], "V4: unique windscreen transitions")
	check(other_material != original_windscreen and other_windscreen.material_override == other_material, "V4: vehicle glass materials are independent")
	other_car.free()
	damage.call("reset_damage")
	var side_center := side_glass.to_global(side_glass.get_aabb().get_center())
	damage.call("apply_impact", side_center, Vector3.RIGHT, 18000.0)
	check(not side_glass.visible and opposite_glass.visible, "V4: side windows break independently")
	damage.call("reset_damage")
	check(windscreen.material_override == original_windscreen and side_glass.visible, "V4: resets glass materials and visibility")
	var bumper_origin := bumper.global_position
	var rear_hit: Dictionary = damage.call("apply_impact", bumper_origin, Vector3.FORWARD, 18000.0)
	check("RearBumper" in rear_hit["detached"] and not bumper.visible, "V6: bumper detached")
	var repeat_hit: Dictionary = damage.call("apply_impact", bumper_origin, Vector3.FORWARD, 18000.0)
	check(not "RearBumper" in repeat_hit["detached"], "V6: bumper cannot detach twice")
	await get_tree().process_frame
	var debris := get_node_or_null("Debris_RearBumper") as RigidBody3D
	check(debris != null and debris.global_position.distance_to(bumper_origin) < 0.25, "V6: debris starts at the part")
	await get_tree().create_timer(DamageScript.DEBRIS_TTL + 0.1).timeout
	check(not is_instance_valid(debris), "V6: debris expires")
	damage.call("reset_damage")
	check(bumper.visible and bumper.global_position.is_equal_approx(bumper_origin), "V6: reset restores bumper")
