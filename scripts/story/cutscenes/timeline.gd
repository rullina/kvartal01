class_name StoryTimeline
extends Node
## Один режиссёр на мир. Разовые события и непрерывные движения используют общие
## часы физики. Пропуск выполняет только выход из сцены, без отложенных событий.

signal finished(id: String, skipped: bool)

var camera := Camera3D.new()
var overlay := preload("res://scripts/story/cutscenes/overlay.gd").new()
var game: Node
var active := false
var scene_id := ""
var elapsed := 0.0
var duration := 0.0
var actions: Node
var _cues: Array[Dictionary] = []
var _tracks: Array[Dictionary] = []
var _sounds: Array[Node] = []
var _exit: Callable
var _abort: Callable
var _interact: Callable
var _previous_camera: Camera3D
var _before: Dictionary

func setup(world: Node) -> void:
	game = world
	camera.name = "StoryCamera"
	camera.near = game.player.cam.near
	camera.far = game.player.cam.far
	add_child(camera)
	overlay.name = "StoryOverlay"
	game.ui.add_child(overlay)
	overlay.skip.skipped.connect(skip)
	overlay.skip.tapped.connect(_use)
	game.yarik.spoken.connect(overlay.subtitle)
	set_physics_process(false)
	set_process_input(false)

## При одинаковом времени события исполняются в авторском порядке.
func at(time: float, action: Callable) -> void:
	var index := _cues.size()
	while index > 0 and _cues[index - 1].time > time:
		index -= 1
	_cues.insert(index, {"time": time, "action": action})

## Аргумент callback — доля движения 0..1. Последнее положение выставляется
## и когда за один тик пересечён конец короткого отрезка.
func during(start: float, end: float, callback: Callable) -> void:
	assert(end > start)
	_tracks.append({"start": start, "end": end, "callback": callback})

func shot(start: float, end: float, eye: Vector3, to: Vector3, focus: Vector3, target: Vector3, fov: float) -> void:
	during(start, end, func(t: float):
		var u := smoothstep(0, 1, t)
		frame(eye.lerp(to, u), focus.lerp(target, u), fov))

func frame(eye: Vector3, focus: Vector3, fov: float) -> void:
	camera.global_position = eye
	camera.look_at(focus)
	camera.fov = fov

func line(time: float, voice: String, text: String, seconds: float) -> void:
	at(time, game.yarik.say.bind(voice, text, seconds))

func sound(time: float, key: String, db: float, pos := Vector3.INF) -> void:
	at(time, func():
		var source: Node = Sfx.play(key, db) if pos == Vector3.INF else Sfx.play_at(key, pos, db)
		if source: _sounds.append(source))

func play(id: String, seconds: float, on_end: Callable, on_cancel := Callable()) -> void:
	assert(not active and seconds > 0.0)
	active = true
	scene_id = id
	duration = seconds
	elapsed = 0.0
	_exit = on_end
	_abort = on_cancel
	var p = game.player
	var y = game.yarik
	actions = game.yarik_combat.actions
	_previous_camera = get_viewport().get_camera_3d()
	_before = {
		"controls": p.controls_enabled, "physics": p.is_physics_processing(),
		"visible": p.visible, "immune": p.invulnerable, "hud": game.hud.visible,
		"gun": game.yarik_combat.gun.enabled, "look": y.look_target,
	}
	actions.cancel()
	game.yarik_combat.leader.halt()
	actions.gun_down()
	y.flying = false
	y.walking = false
	y.look_target = null
	y.stop_speech()
	p.controls_enabled = false
	p.invulnerable = true
	p.held = false
	p.aim = false
	p.zoom = 0.0
	p.velocity = Vector3.ZERO
	p.set_physics_process(false)
	p.hide()
	game.hud.hide()
	game.hud.show_hint("")
	game.hud.message("", 0.0)
	camera.global_transform = p.cam.global_transform
	camera.fov = p.cam.fov
	camera.make_current()
	overlay.subtitle("", "", 0.0)
	overlay.skip.show()
	set_physics_process(true)
	set_process_input(true)
	_sample()

func _physics_process(dt: float) -> void:
	elapsed = minf(elapsed + dt, duration)
	_sample()
	if active and elapsed >= duration:
		_finish(false)

func _sample() -> void:
	while not _cues.is_empty() and _cues[0].time <= elapsed:
		var action: Callable = _cues.pop_front().action
		if action.is_valid(): action.call()
		if not active: return
	for track in _tracks:
		if elapsed < track.start: continue
		var u := inverse_lerp(track.start, track.end, elapsed)
		track.callback.call(minf(u, 1.0))
	_tracks = _tracks.filter(func(track): return elapsed < track.end)

## Укоротить ожидание действия, оставив постановку после него (например, прыжок).
func advance_to(time: float) -> void:
	if not active or time <= elapsed: return
	while not _cues.is_empty() and _cues[0].time < time: _cues.pop_front()
	elapsed = minf(time, duration)
	_sample()

func prompt(text := "", callback := Callable()) -> void:
	overlay.prompt = text
	_interact = callback

func _use() -> void:
	if active and _interact.is_valid(): _interact.call()

func _input(event: InputEvent) -> void:
	if not active or not event is InputEventKey: return
	var key: Key = event.physical_keycode if event.physical_keycode else event.keycode
	if key == KEY_E:
		get_viewport().set_input_as_handled()
		if event.pressed and not event.echo: _use()

func skip() -> void:
	if active: _finish(true)

func cancel() -> void:
	if active: _finish(false, true)
	overlay.objective = ""
	overlay.subtitle("", "", 0.0)

func _finish(skipped: bool, cancelled := false) -> void:
	var id := scene_id
	var on_end := _abort if cancelled else _exit
	active = false
	_exit = Callable()
	_abort = Callable()
	set_physics_process(false)
	set_process_input(false)
	_cues.clear()
	_tracks.clear()
	prompt()
	overlay.skip.hide()
	overlay.subtitle("", "", 0.0)
	if skipped or cancelled:
		for source in _sounds:
			if is_instance_valid(source):
				source.stop()
				source.queue_free()
	_sounds.clear()
	var p = game.player
	var y = game.yarik
	y.stop_speech()
	actions.cancel()
	y.flying = false
	y.walking = false
	y.look_target = _before.look if is_instance_valid(_before.look) else null
	game.yarik_combat.gun.enabled = _before.gun
	p.visible = _before.visible
	p.invulnerable = _before.immune
	p.controls_enabled = _before.controls and not p.is_downed
	p.set_physics_process(_before.physics)
	p.block_held_jump()
	game.hud.visible = _before.hud
	if is_instance_valid(_previous_camera): _previous_camera.make_current()
	else: p.cam.make_current()
	if on_end.is_valid(): on_end.call()
	if not cancelled: finished.emit(id, skipped)
