extends Node3D
## Стенд U-11, подэтап 2. Записывает трассы настоящего Player: автоподъём (_step_up), лестница (_ladder_step), обзор и камера.
## Запуск: godot --headless --fixed-fps 60 --path . tests/player_step_ladder_trace.tscn -- --out=<путь к JSON>
## Воспроизведение и допуски — docs/unity/player-locomotion.md.

class Dummy extends Node3D:
	## Минимальное оружие с интерфейсом, который использует Player (угол обзора, отдача камеры).
	var id := "dummy"
	var player: Node
	func on_draw() -> void: pass
	func on_holster() -> void: pass
	func trigger() -> void: pass
	func hold() -> void: pass
	func add_sway(_r: Vector2) -> void: pass
	func view_angle(zoom: float) -> float: return lerpf(62.0, 20.0, zoom)
	func view_kick() -> Vector2: return Vector2(0.01, -0.02)

class TracedPlayer extends "res://scripts/player.gd":
	var calls: Array = []
	var records: Array = []
	var ladder_records: Array = []
	var mismatch := 0

	func _rec(from: Transform3D, motion: Vector3, max_collisions := 1) -> bool:
		var hit := KinematicCollision3D.new()
		var collided := test_move(from, motion, hit, 0.001, false, max_collisions)
		calls.append({"offset": _v(from.origin - global_position), "motion": _v(motion), "max": max_collisions,
			"hit": collided, "normal": _v(hit.get_normal()) if collided else [0, 0, 0],
			"travel": snappedf(hit.get_travel().length(), 1e-7) if collided else 0.0})
		_last = hit
		return collided

	var _last: KinematicCollision3D

	## Копия _step_up с записью обращений; результат сверяется с настоящим методом.
	func _rec_step_up(wish: Vector3) -> void:
		if not is_on_floor() or velocity.y > 0.5 or prone > 0.2 or wish.length() < 0.3: return
		var dir := wish.normalized() * 0.2
		if not _rec(global_transform, dir, 2): return
		if _last.get_normal().y > 0.7: return
		if _rec(global_transform, Vector3.UP * STEP_H): return
		var over := global_transform; over.origin.y += STEP_H
		if _rec(over, dir): return
		over.origin += dir
		if not _rec(over, Vector3.DOWN * STEP_H, 1): return
		if _last.get_normal().y < 0.7: return
		var rise := STEP_H - _last.get_travel().length()
		if rise < 0.02: return
		global_position.y += rise + 0.004
		step_ease -= rise

	func _step_up(wish: Vector3) -> void:
		var p0 := global_position
		var e0 := step_ease
		var floor_before := is_on_floor()
		var vel := velocity
		calls = []
		_rec_step_up(wish)
		var rec_pos := global_position
		var rec_ease := step_ease
		var rec_calls := calls
		global_position = p0
		step_ease = e0
		super._step_up(wish)
		if global_position != rec_pos or step_ease != rec_ease:
			mismatch += 1
			push_error("копия _step_up разошлась с настоящей: %s / %s" % [rec_pos, global_position])
		records.append({"grounded": floor_before, "velocity": _vec(vel), "wish": _vec(wish), "prone": snappedf(prone, 1e-7),
			"calls": rec_calls, "rise": snappedf(global_position.y - p0.y, 1e-7), "stepEase": snappedf(step_ease, 1e-7)})

	func _ladder_step(dt: float) -> bool:
		var pos := global_position
		var zone := false
		for a in get_tree().get_nodes_in_group("ladder"):
			if a is Area3D and (a as Area3D).overlaps_body(self): zone = true
		var steps0 := steps
		var acc0 := walk_acc
		var handled := super._ladder_step(dt)
		ladder_records.append({"pos": _vec(pos), "yaw": snappedf(yaw, 1e-7), "controls": controls_enabled, "zone": zone,
			"up": Settings.held(KEY_W), "down": Settings.held(KEY_S), "steps": steps0, "walkAcc": acc0,
			"handled": handled, "after": _vec(global_position), "climbing": climbing, "exiting": _exit_t >= 0.0,
			"stepsAfter": steps, "walkAccAfter": walk_acc, "velocity": _vec(velocity)})
		return handled

	func _vec(v: Vector3) -> Array:
		return [snappedf(v.x, 1e-7), snappedf(v.y, 1e-7), snappedf(v.z, 1e-7)]

	func _v(v: Vector3) -> Array:
		return _vec(v)

const DT := 1.0 / 60.0
const KEYS := {"W": KEY_W, "A": KEY_A, "S": KEY_S, "D": KEY_D, "Shift": KEY_SHIFT, "Ctrl": KEY_CTRL, "Space": KEY_SPACE,
	"Left": KEY_LEFT, "Right": KEY_RIGHT, "Up": KEY_UP, "Down": KEY_DOWN}

var player: TracedPlayer
var stand: Node3D
var out_cases := {}
var failures := 0
var frames: Array

func _ready() -> void:
	Settings.reset_keys()
	Settings.bob = false
	Settings.shake = true
	await _step_cases()
	await _ladder_cases()
	await _view_cases()
	_keys([])
	for child in Sfx.get_children():
		if child is AudioStreamPlayer:
			child.stop()
			child.queue_free()
	await get_tree().process_frame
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
	var doc := {"engine": Engine.get_version_info().string, "playerSha256": FileAccess.get_sha256("res://scripts/player.gd"),
		"cases": out_cases}
	file.store_string(JSON.stringify(doc, "\t", true))
	file.close()
	var n := 0
	for k in out_cases: n += out_cases[k].size()
	print("[player_step_ladder] cases=%d frames=%d failures=%d" % [out_cases.size(), n, failures])
	get_tree().quit(failures)

func _new_stand(with_ground := true) -> void:
	Engine.time_scale = 1.0
	_keys([])
	if is_instance_valid(stand):
		remove_child(stand)
		stand.free()
	stand = Node3D.new()
	add_child(stand)
	if with_ground:
		_box(Vector3(0, -0.5, 0), Vector3(100, 1, 100))
	player = TracedPlayer.new()
	stand.add_child(player)
	player.set_physics_process(false)
	player.set_process(false)
	player.position.y = 0.02

func _settle(id: String) -> void:
	for i in 5:
		await get_tree().physics_frame
		player.velocity = Vector3.DOWN
		player.move_and_slide()
	player.velocity = Vector3.ZERO
	if not player.is_on_floor():
		push_error("%s: игрок не встал на пол" % id)
		failures += 1

func _box(center: Vector3, size: Vector3, rot_x := 0.0) -> StaticBody3D:
	var body := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = size
	shape.shape = box
	body.add_child(shape)
	stand.add_child(body)
	body.position = center
	body.rotation.x = rot_x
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

func _r(v: float) -> float:
	return snappedf(v, 1e-7)

# --- автоподъём ---------------------------------------------------------------------------------------------------

func _walk_case(id: String, boxes: Array, keys: Array, count: int, prone_wanted := false) -> void:
	await _new_stand()
	for b in boxes:
		_box(b[0], b[1], b[2] if b.size() > 2 else 0.0)
	await _settle(id)
	player.yaw = 0.0
	player.prone_wanted = prone_wanted
	player.prone = 1.0 if prone_wanted else 0.0
	_keys(keys)
	await get_tree().physics_frame
	player.records = []
	for i in count:
		if i > 0:
			await get_tree().physics_frame
		player._physics_process(DT)
		player._process(DT)
	if player.mismatch > 0:
		failures += 1
	var recs: Array = player.records
	out_cases["step_" + id] = recs

func _step_cases() -> void:
	# уступ высотой h на всю ширину и 20 м вглубь; игрок идёт на -Z
	for h in [0.12, 0.28]:
		await _walk_case("wide_%d" % roundi(h * 100), [[Vector3(0, h * 0.5, -12.0), Vector3(10, h, 20.0)]], ["W"], 90)
	await _walk_case("run_28", [[Vector3(0, 0.14, -12.0), Vector3(10, 0.28, 20.0)]], ["W", "Shift"], 90)
	await _walk_case("wall_40", [[Vector3(0, 0.2, -3.0), Vector3(10, 0.4, 2.0)]], ["W"], 90)
	await _walk_case("thin_25", [[Vector3(0, 0.125, -1.7), Vector3(10, 0.25, 0.1)]], ["W"], 90)
	await _walk_case("ramp_20", [[Vector3(0, 0.0, -4.0), Vector3(10, 0.2, 8.0), deg_to_rad(20.0)]], ["W"], 90)
	await _walk_case("low_ceiling", [[Vector3(0, 0.1, -12.0), Vector3(10, 0.2, 20.0)], [Vector3(0, 2.4, -3.0), Vector3(10, 1.0, 20.0)]], ["W"], 90)
	await _walk_case("step_prone", [[Vector3(0, 0.1, -3.0), Vector3(10, 0.2, 20.0)]], ["W"], 60, true)

# --- лестница -----------------------------------------------------------------------------------------------------

func _add_ladder() -> Area3D:
	var area := Area3D.new()
	area.collision_layer = 0
	area.collision_mask = 1 << 3
	var cs := CollisionShape3D.new()
	var b := BoxShape3D.new()
	b.size = Vector3(1.6, 8.0, 1.0)
	cs.shape = b
	area.add_child(cs)
	area.position = Vector3(0, 4.0, -0.4)
	area.set_meta("bottom", Vector3(0, 0, -0.5))
	area.set_meta("top", Vector3(0, 5.0, -0.5))
	area.set_meta("exit", Vector3(0, 5.2, -2.5))
	stand.add_child(area)
	area.add_to_group("ladder")
	return area

func _ladder_case(id: String, phases: Array, yaw := 0.0) -> void:
	await _new_stand()
	_box(Vector3(0, 4.7, -2.5), Vector3(6, 1, 4))
	_add_ladder()
	await _settle(id)
	player.yaw = yaw
	for ph in phases:
		_keys(ph.keys)
		player.controls_enabled = ph.get("controls", true)
		await get_tree().physics_frame
		for i in ph.count:
			if i > 0:
				await get_tree().physics_frame
			player._physics_process(DT)
			player._process(DT)
	_keys([])
	out_cases["ladder_" + id] = player.ladder_records

func _ladder_cases() -> void:
	# подъём до верха, выход на крышу, спуск не нужен: после выхода игрок стоит на площадке
	await _ladder_case("up_exit", [{"keys": ["W"], "count": 330}, {"keys": [], "count": 20}])
	# подъём, пауза, спуск до низа, отпускание
	await _ladder_case("up_down", [{"keys": ["W"], "count": 60}, {"keys": [], "count": 10}, {"keys": ["S"], "count": 120},
		{"keys": [], "count": 10}])
	# спиной к лестнице: не начинает; потом развернулись
	await _ladder_case("facing_away", [{"keys": ["W"], "count": 20}], PI)
	# управление отключено посреди подъёма, потом включено
	await _ladder_case("controls_off", [{"keys": ["W"], "count": 40}, {"keys": ["W"], "count": 20, "controls": false},
		{"keys": ["W"], "count": 20}])

# --- обзор, зум, камера -------------------------------------------------------------------------------------------

func _view_frame(frames_out: Array, ctx: Dictionary) -> void:
	var screen := get_viewport().get_visible_rect().size
	frames_out.append({"ctx": ctx, "yaw": _r(player.yaw), "pitch": _r(player.pitch), "zoom": _r(player.zoom), "viewScale": _r(player.view_scale()),
		"camRot": [_r(player.cam.rotation.x), _r(player.cam.rotation.y), _r(player.cam.rotation.z)], "fov": _r(player.cam.fov),
		"aspect": _r(screen.aspect()), "settingsFov": Settings.fov, "hurtKick": _r(player.hurt_kick), "hp": _r(player.hp),
		"downed": player.is_downed, "hit": [_r(player.hit_direction.x), _r(player.hit_direction.y), _r(player.hit_direction.z)]})

func _view_phase(out: Array, keys: Array, count: int, opts := {}) -> void:
	_keys(keys)
	await get_tree().physics_frame
	player.aim = opts.get("aim", false)
	Engine.time_scale = opts.get("scale", 1.0)
	for i in count:
		if i > 0:
			await get_tree().physics_frame
		var dt := DT * Engine.time_scale
		var ctx := {"keys": keys, "aim": player.aim, "scale": Engine.time_scale, "weapon": player.current != null,
			"controls": player.controls_enabled, "damage": opts.get("damage", 0.0) if i == 0 else 0.0,
			"blast": i == 0 and opts.has("blast"), "pos": [_r(player.global_position.x), _r(player.global_position.y), _r(player.global_position.z)]}
		player._physics_process(dt)
		player._process(dt)
		if i == 0 and opts.has("damage"):
			player.damage(opts.damage, Vector3(3, 1, 2))
			player._process(0.0)
		if i == 0 and opts.has("blast"):
			player.apply_blast(Vector3(2, 1, 0), 1.0)
			player._process(0.0)
		_view_frame(out, ctx)

func _view_cases() -> void:
	await _new_stand()
	await _settle("view")
	player.yaw = 0.3
	player.pitch = 0.1
	var out: Array = []
	# без оружия: view_scale = 1, FOV 62°, стрелки
	await _view_phase(out, ["Left", "Up"], 30)
	await _view_phase(out, ["Right", "Down"], 10)
	await _view_phase(out, ["Up"], 120)    # упор в верхний предел
	await _view_phase(out, ["Down"], 160)  # упор в нижний
	await _view_phase(out, [], 3, {"aim": true})  # оружия нет: зума нет
	# с оружием: зум и view_scale
	player.give_weapon("dummy", Dummy.new())
	await _view_phase(out, [], 40, {"aim": true})
	await _view_phase(out, ["Left"], 40, {"aim": true})
	await _view_phase(out, [], 40, {"aim": false})
	# замедление времени: стрелки идут по реальному времени
	await _view_phase(out, ["Right"], 30, {"scale": 0.25})
	Engine.time_scale = 1.0
	# урон и затухание тряски; потом взрыв
	await _view_phase(out, [], 50, {"damage": 18.0})
	await _view_phase(out, [], 40, {"blast": true})
	await _view_phase(out, [], 20, {"damage": 90.0})  # добивает
	await _view_phase(out, [], 10, {"damage": 5.0})   # уже повержен
	out_cases["view"] = out
	# мышь: прямой вызов обработчика
	var mouse: Array = []
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	player.controls_enabled = true
	player.is_downed = false
	player.yaw = 0.0
	player.pitch = 0.0
	player.zoom = 0.0
	for rel in [Vector2(30, 12), Vector2(-100, -400), Vector2(10, 900)]:
		var ev := InputEventMouseMotion.new()
		ev.relative = rel
		ev.screen_relative = rel
		player._unhandled_input(ev)
		mouse.append({"rel": [rel.x, rel.y], "yaw": _r(player.yaw), "pitch": _r(player.pitch), "sens": Settings.sensitivity,
			"captured": Input.mouse_mode == Input.MOUSE_MODE_CAPTURED})
	out_cases["mouse"] = mouse
