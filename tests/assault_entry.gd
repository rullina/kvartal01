extends SceneTree
## godot --headless --fixed-fps 60 --script tests/assault_entry.gd -- --arrival --skip-drive --nomouse --noload

var failures := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, what: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", what)

func _press(key: Key) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = key
	e.pressed = true
	Input.parse_input_event(e)
	await process_frame
	e = e.duplicate()
	e.pressed = false
	Input.parse_input_event(e)
	await process_frame

func _run() -> void:
	# Headless создаёт окно всего 64×64. Проверяем реальные размеры HUD.
	if DisplayServer.get_name() == "headless":
		root.content_scale_mode = Window.CONTENT_SCALE_MODE_CANVAS_ITEMS
		root.content_scale_aspect = Window.CONTENT_SCALE_ASPECT_IGNORE
		root.content_scale_size = Vector2i(1280, 720)
	change_scene_to_file("res://scenes/loading.tscn")
	var arrival: Node
	for frame in 480:
		await process_frame
		if current_scene: arrival = current_scene.get_node_or_null("Arrival")
		if arrival and arrival.walking: break
	_check(arrival != null and arrival.walking, "free opening")
	if not arrival:
		quit(1)
		return
	var game: Node = arrival.game
	# Прямой вход в оборону работает без сквозной главы: с ней Enter в 203 ведёт в «Перекличку» (tests/chapter_flow.gd).
	game.chapter = null
	game.route.set_process_input(false)
	var prompt: Node = game.ui.get_node_or_null("AssaultInvite")
	_check(prompt != null, "invitation attached")
	if not prompt:
		quit(1)
		return
	await _press(KEY_ENTER)
	_check(not prompt.leaving and game.episode.stage == "none", "no shortcut outside 203")
	var audience: WeakRef = weakref(arrival.audience)
	game.player.reset_to(Transform3D(Basis(), Vector3(1.55,4.4,8.3)), 0.0, 0.0)
	for frame in 6: await process_frame
	_check(prompt.visible and prompt.ready_here and "Enter" in prompt.text, "explicit transition")
	print("[assault_entry] prompt=", prompt.get_global_rect(), " screen=", root.get_visible_rect())
	_check(absf(prompt.get_global_rect().get_center().x - root.get_visible_rect().size.x * 0.5) < 1.0,
		"invitation centered in viewport")
	await _press(KEY_ENTER)
	_check(prompt.leaving, "Enter accepted")
	for frame in 600:
		await process_frame
		if current_scene and current_scene.scene_file_path == "res://scenes/school/assault.tscn" and current_scene.world_ready: break
	if not current_scene or current_scene.scene_file_path != "res://scenes/school/assault.tscn":
		_check(false, "battle scene loaded")
		quit(1)
		return
	game = current_scene
	for frame in 12: await process_frame
	_check(audience.get_ref() == null and get_nodes_in_group("civilian").is_empty(), "guests removed before combat")
	_check(game.episode.stage == "defense" and game.episode.defense.active, "campaign defense active")
	_check(game.episode.defense.cues.visible and not game.hud.info.visible, "objective replaces key list")
	var cues: Control = game.episode.defense.cues
	_check(cues.get_global_rect() == root.get_visible_rect(), "captions and indicators cover the viewport")
	if DisplayServer.get_name() == "headless":
		root.content_scale_size = Vector2i(1920, 1080)
		await process_frame
		# Settings сам задаёт масштаб интерфейса (core), поэтому сверяем с видимой областью, а не с 1920×1080.
		_check(cues.size == root.get_visible_rect().size, "captions track resize")
	_check(cues.speech_left > 0.0 and cues.speaker == "Ярик", "opening subtitle active")
	_check(game.player.controls_enabled and not game.player.invulnerable and not game.sandbox.active, "normal damage and controls")
	_check(game.player.cam == root.get_camera_3d() and game.yarik.visible, "player camera and Yarik")
	await _press(KEY_5)
	_check(game.player.current.id == "pm", "secondary selection")
	await _press(KEY_4)
	_check(game.player.current.id == "ak", "primary selection")
	game.episode.defense.stop()
	_check(game.hud.info.visible, "restored HUD on stop")
	print("[assault_entry] failures=", failures)
	quit(failures)
