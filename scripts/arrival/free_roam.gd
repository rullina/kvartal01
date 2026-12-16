extends Node3D

signal parked
signal on_foot
signal entered_building

const PARK := Vector3(13.5, 0.049, 20.85)
const DRIVE_TIME := 6.4
const REVEAL := 1.65
var drive_seat := preload("res://scripts/vehicles/drive/seat.gd").new()
var game: Node
var car := preload("res://scripts/arrival/niva.gd").new()
var audience := preload("res://scripts/arrival/audience.gd").new()
var cam := Camera3D.new()
var layer := CanvasLayer.new()
var hint := Label.new()
var motor := preload("res://scripts/sound/car/audio.gd").new()
var elapsed := 0.0
var running := false
var stopped := false
var walking := false
var entered := false

func prepare(world: Node) -> void:
	game = world
	name = "Arrival"
	game.add_child(self)
	for node in [game.story, game.player, game.episode, game.sandbox, game.demo, game.yarik]:
		node.process_mode = PROCESS_MODE_DISABLED
	game.story.enter_sandbox()
	game.story.rifle_item.hide()
	game.yarik.hide()
	game.ui.hide()
	game.player.controls_enabled = false
	game.district.sky.freeze = true
	game.district.sky.set_time(0.11)
	game.school.set_lights(1.0)
	add_child(car)
	car.add_child(motor)
	car.load_rack()
	_build_audience()
	add_child(cam)
	cam.near = 0.035
	cam.far = 1200
	cam.current = true
	add_child(layer)
	layer.layer = 45
	layer.add_child(hint)
	hint.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	hint.offset_top = -76
	hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	hint.add_theme_font_size_override("font_size", 20)
	hint.add_theme_constant_override("outline_size", 5)
	hint.text = Settings.key_name(KEY_SPACE) + "   Пропустить поездку"
	if "--skip-drive" in OS.get_cmdline_user_args():
		car.position = PARK
		cam.position = PARK + Vector3(1.5,1.6,-0.3)
		hint.text = ""
	else:
		_drive(0.0)
	print("[startup] car ready, actors=",audience.total_count())

func start_on_foot() -> void:
	running = true
	elapsed = DRIVE_TIME
	_park()
	_walk()

func start() -> void:
	running = true
	if "--skip-drive" in OS.get_cmdline_user_args():
		_park()
		_walk()
		return
	print("[startup] drive")
	if "--drive-niva" in OS.get_cmdline_user_args():
		elapsed = DRIVE_TIME
		_park()
		_walk()
		drive_seat.pending = true
	else:
		motor.start()

func _input(event: InputEvent) -> void:
	if not running or not event is InputEventKey or not event.pressed or event.echo: return
	var key: int = Settings.code(event)
	if not walking and key in [KEY_E, KEY_ENTER, KEY_SPACE]:
		get_viewport().set_input_as_handled()
		if not stopped:
			elapsed = DRIVE_TIME
			_park()
		elif elapsed >= DRIVE_TIME + 0.9:
			_walk()

func _process(dt: float) -> void:
	if not running: return
	if walking:
		audience.observe(game.player.cam.global_position)
		audience.animate(dt)
		if not drive_seat.driving and not entered and game.school.room_at(game.player.global_position) != "":
			entered = true
			game.hud.message("Прямо до коридора, затем налево  ·  кабинет 103 слева", 6.0)
			entered_building.emit()
		return
	elapsed += dt
	if elapsed < DRIVE_TIME:
		_drive(elapsed / DRIVE_TIME)
		return
	if not stopped: _park()
	var age := elapsed - DRIVE_TIME
	var k := smoothstep(0, 1.05, age)
	car.open_boot(k)
	_view(Vector3(1.62,1.61,5.3).lerp(Vector3(0.12,1.48,3.12),k),
		Vector3(-0.28,1.58,-1.37).lerp(Vector3(0,0.97,1.25),k), 47 - 4*k)
	if age >= REVEAL: _walk()

func _view(offset: Vector3, target: Vector3, fov: float) -> void:
	cam.global_position = car.global_position + offset
	cam.look_at(car.global_position + target)
	cam.fov = fov

func _drive(u: float) -> void:
	var distance := 17.0 * (1.5*u - 0.5*u*u*u)
	car.position = PARK + Vector3.BACK * (17.0 - distance)
	var brake := smoothstep(0.62,0.87,u) * (1.0 - smoothstep(0.89,1.0,u))
	car.drive(distance, 1-u*u, brake)
	motor.arrival(u, get_process_delta_time(), brake)
	if u < 0.4:
		_view(Vector3(-3.12-u,0.82+u,-4.18+u), Vector3(0,0.8,0), 35)
	else:
		var k := smoothstep(0.4,1.0,u)
		_view(Vector3(2.75-1.13*k,1.93-0.32*k,6.15-0.85*k), Vector3(-0.28,1.58,-1.37), 47)

func _park() -> void:
	print("[startup] parked")
	stopped = true
	car.position = PARK
	car.drive(17,0,0)
	drive_seat.install(self)
	if motor.running:
		motor.park()
		motor.boot()
	hint.text = ""
	parked.emit()

func _walk() -> void:
	print("[startup] handover")
	walking = true
	layer.hide()
	car.open_boot(1)
	game.player.reset_to(Transform3D(Basis(), PARK + Vector3(1.5,0.12,-0.3)), 0.0, -0.06)
	game.player.process_mode = PROCESS_MODE_INHERIT
	game.player.collision_mask |= 1 << 20
	game.player.cam.current = true
	game.ui.show()
	game.sandbox.process_mode = PROCESS_MODE_INHERIT
	game.demo.process_mode = PROCESS_MODE_INHERIT
	game.sandbox.activate(true)   # в начале только АК-74М и ПМ; ПКМ, винтовка и РПГ — по F9
	game.player.weapon_changed.connect(_weapon_changed)
	game.hud.message("Блок А   ·   101–103   /   201–204", 5.0)
	if "--nomouse" in OS.get_cmdline_user_args(): Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	print("[startup] walking")
	on_foot.emit()
	if "--verify-startup" in OS.get_cmdline_user_args():
		for i in 12: await get_tree().process_frame
		var ready_now: bool = game.player.controls_enabled and get_viewport().get_camera_3d() == game.player.cam
		print("[startup] verified=",ready_now)
		get_tree().quit(0 if ready_now else 1)
		return
	if DisplayServer.get_name() == "headless" and "--verify-crowd" in OS.get_cmdline_user_args():
		preload("res://tests/free_roam.gd").verify_export(self)

func _weapon_changed(id: String) -> void:
	var w = game.player.weapons.get(id)
	if id == "rpg" and w and not w.launched.is_connected(audience.hear_shot):
		w.launched.connect(audience.hear_shot)

func reset_audience() -> void:
	audience.free()
	audience = preload("res://scripts/arrival/audience.gd").new()
	_build_audience()

func _build_audience() -> void:
	add_child(audience)
	audience.build(game.school, "203", true)
	Ballistics.discharged.connect(audience.hear_shot)
	Ballistics.hit_landed.connect(audience.hear_impact)
