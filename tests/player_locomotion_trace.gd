extends Node3D
## Стенд U-11. Записывает состояния настоящего Player на плоском полу Jolt.
## Запуск и воспроизведение эталона описаны в docs/unity/player-locomotion.md.

class TracedPlayer extends "res://scripts/player.gd":
	var before_move: Vector3

	func _step_up(wish: Vector3) -> void:
		before_move = velocity
		super._step_up(wish)

const DT := 1.0 / 60.0
const KEYS := {"W": KEY_W, "A": KEY_A, "S": KEY_S, "D": KEY_D,
	"Shift": KEY_SHIFT, "Ctrl": KEY_CTRL, "Space": KEY_SPACE}

var player: TracedPlayer
var stand: Node3D
var ceiling: StaticBody3D
var cases: Dictionary
var phases: Array
var frame_count := 0
var failures := 0

func _ready() -> void:
	Settings.reset_keys()
	await _start_case("ground")
	await _phase("walk", 48, ["W"])
	await _phase("brake", 32, [])
	await _phase("diagonal_capped_run", 48, ["W", "D", "Shift"], {"yaw": 0.73, "runCap": 0.4})
	await _phase("run", 48, ["W", "Shift"], {"yaw": -0.62})
	await _phase("run_cap_zero", 48, ["A", "Shift"], {"runCap": 0.0})
	await _phase("aim_priority", 48, ["S", "Shift"], {"aim": true})

	await _start_case("stances")
	await _phase("crouch_slow_motion", 36, ["Ctrl", "W"], {"scale": 0.25})
	await _phase("crouch_ceiling", 12, ["Space"], {"ceiling": 1.34})
	await _phase("stand_clear", 36, [])
	await _phase("crouch_again", 12, ["Ctrl"])
	await _phase("prone_from_crouch", 64, ["Ctrl", "W", "Shift"], {"toggleProne": true})
	await _phase("prone_ceiling", 12, ["Space"], {"ceiling": 0.74, "toggleProne": true})
	await _phase("prone_clear", 64, [])

	await _start_case("jump")
	await _phase("controls_disabled", 4, ["Space", "W"], {"controlsEnabled": false})
	await _phase("held_on_return", 7, ["Space"], {"blockJump": true})
	await _phase("release", 2, [])
	await _phase("jump_slow_motion", 3, ["Space"], {"scale": 0.25})
	await _phase("air_acceleration", 17, ["D", "Shift"], {"scale": 0.25, "yaw": 0.4})
	await _phase("air_braking", 16, [], {"scale": 0.25})
	await _phase("air_prone_denied", 4, ["W"], {"toggleProne": true})
	await _phase("land", 60, [])

	await _start_case("wall", true)
	await _phase("run_into_wall", 60, ["W", "Shift"])
	await _phase("after_wall", 16, [])
	_keys([])
	for child in Sfx.get_children():
		if child is AudioStreamPlayer:
			child.stop()
			child.queue_free()
	await get_tree().process_frame
	# --fixed-fps ускоряет симуляцию, а звуковой поток освобождает MP3 в реальном времени.
	OS.delay_msec(150)
	await get_tree().process_frame

	var out := ""
	for argument in OS.get_cmdline_user_args():
		if argument.begins_with("--out="):
			out = argument.trim_prefix("--out=")
	var file := FileAccess.open(out, FileAccess.WRITE) if not out.is_empty() else null
	if file == null:
		push_error("Укажите --out=<путь к JSON> после --")
		get_tree().quit(1)
		return
	file.store_line("{")
	file.store_line('\t"engine": %s,' % JSON.stringify(Engine.get_version_info().string))
	file.store_line('\t"playerSha256": %s,' % JSON.stringify(FileAccess.get_sha256("res://scripts/player.gd")))
	file.store_line('\t"cases": {')
	var case_names := cases.keys()
	for case_index in case_names.size():
		var case_name: String = case_names[case_index]
		file.store_line("\t\t%s: [" % JSON.stringify(case_name))
		var case_phases: Array = cases[case_name]
		for phase_index in case_phases.size():
			var phase: Dictionary = case_phases[phase_index]
			file.store_line("\t\t\t{")
			file.store_line('\t\t\t\t"input": %s,' % JSON.stringify(phase.input))
			file.store_line('\t\t\t\t"frames": [')
			var frames: Array = phase.frames
			for i in frames.size():
				file.store_line("\t\t\t\t\t%s%s" % [JSON.stringify(frames[i]), "," if i + 1 < frames.size() else ""])
			file.store_line("\t\t\t\t]")
			file.store_line("\t\t\t}%s" % ("," if phase_index + 1 < case_phases.size() else ""))
		file.store_line("\t\t]%s" % ("," if case_index + 1 < case_names.size() else ""))
	file.store_line("\t}")
	file.store_line("}")
	file.close()
	print("[player_locomotion] cases=%d frames=%d failures=%d" % [cases.size(), frame_count, failures])
	get_tree().quit(failures)

func _start_case(id: String, with_wall := false) -> void:
	Engine.time_scale = 1.0
	_keys([])
	if is_instance_valid(stand):
		remove_child(stand)
		stand.queue_free()
	stand = Node3D.new()
	add_child(stand)
	_box(Vector3(0, -0.5, 0), Vector3(100, 1, 100))
	ceiling = _box(Vector3(0, 20.5, 0), Vector3(100, 1, 100))
	if with_wall:
		_box(Vector3(0, 1.5, -2.0), Vector3(8, 3, 0.25))
	player = TracedPlayer.new()
	stand.add_child(player)
	player.set_physics_process(false)
	player.set_process(false)
	player.position.y = 0.02
	for i in 5:
		await get_tree().physics_frame
		player.velocity = Vector3.DOWN
		player.move_and_slide()
	player.velocity = Vector3.ZERO
	if not player.is_on_floor():
		push_error("%s: игрок не встал на пол" % id)
		failures += 1
	phases = []
	cases[id] = phases

func _box(center: Vector3, size: Vector3) -> StaticBody3D:
	var body := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = size
	shape.shape = box
	body.add_child(shape)
	stand.add_child(body)
	body.position = center
	return body

func _keys(pressed: Array) -> void:
	for name: String in KEYS:
		var code: Key = KEYS[name]
		if Input.is_physical_key_pressed(code) != pressed.has(name):
			var event := InputEventKey.new()
			event.physical_keycode = code
			event.pressed = pressed.has(name)
			Input.parse_input_event(event)
	Input.flush_buffered_events()

func _phase(id: String, count: int, keys: Array, options := {}) -> void:
	var input: Dictionary = options.duplicate()
	input.id = id
	input.keys = keys
	var frames: Array = []
	phases.append({"input": input, "frames": frames})
	var ceiling_bottom: float = input.get("ceiling", 20.0)
	ceiling.position.y = ceiling_bottom + 0.5
	Engine.time_scale = input.get("scale", 1.0)
	var game_delta := DT * Engine.time_scale
	player.controls_enabled = input.get("controlsEnabled", true)
	player.yaw = input.get("yaw", 0.0)
	player.run_cap = input.get("runCap", 1.0)
	player.aim = input.get("aim", false)
	_keys(keys)
	await get_tree().physics_frame
	for name: String in KEYS:
		if Settings.held(KEYS[name]) != keys.has(name):
			push_error("%s: состояние %s не дошло до Settings.held()" % [id, name])
			failures += 1
	if input.get("blockJump", false):
		player.block_held_jump()
	if input.get("toggleProne", false):
		player.toggle_prone()
	for i in count:
		if i > 0:
			await get_tree().physics_frame
		var grounded := player.is_on_floor()
		var clearance := ceiling_bottom - player.position.y
		player._physics_process(game_delta)
		Settings.bob = true
		player._process(game_delta)
		var eye_with_bob := player.head.position.y
		Settings.bob = false
		player._process(0.0)
		var capsule := player.shape.shape as CapsuleShape3D
		frames.append({"grounded": grounded, "afterGrounded": player.is_on_floor(),
			"clearance": _r(clearance), "beforeMove": _vector(player.before_move), "afterMove": _vector(player.velocity),
			"proneWanted": player.prone_wanted, "crouch": _r(player.crouch), "prone": _r(player.prone),
			"diameter": _r(2.0 * capsule.radius), "height": _r(capsule.height), "centerY": _r(player.shape.position.y),
			"eyeWithBob": _r(eye_with_bob), "eyeWithoutBob": _r(player.head.position.y)})
		frame_count += 1

func _r(value: float) -> float:
	return snappedf(value, 1e-7)

func _vector(vector: Vector3) -> Array:
	return [_r(vector.x), _r(vector.y), _r(vector.z)]
