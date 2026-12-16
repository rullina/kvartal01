extends "res://tests/integration.gd"
## Проверка общих часов, ввода и выхода, без зависимости от конкретного монтажа.

func _ready() -> void:
	await _start_world()
	var film: StoryTimeline = story.timeline
	var calls := []
	var camera_pos: Vector3 = player.cam.global_position
	var start := player.global_position
	var finish := func(): calls.append("exit")
	film.at(2.0, func(): calls.append("late"))
	film.at(0.0, func(): calls.append("first"))
	film.at(0.0, func(): calls.append("second"))
	film.line(0.0, "test_no_voice", "Проверка субтитров", 3.0)
	film.sound(0.0, "metal", -14.0)
	film.shot(0.0, 3.0, camera_pos, camera_pos + Vector3.RIGHT,
		camera_pos + Vector3.FORWARD, camera_pos + Vector3.FORWARD, 55.0)
	film.play("test", 3.0, finish)
	hud.message("Отдельное сообщение HUD")
	check(calls == ["first", "second"], "cue order at t=0")
	check(film.overlay.text == "Проверка субтитров" and film.overlay.speaker == "Ярик", "caption without recording")
	check(film.overlay.skip.visible and not hud.visible and not player.controls_enabled, "HUD and input locked")
	check(player.invulnerable and not player.is_physics_processing(), "player safe in cut")
	check(get_viewport().get_camera_3d() == film.camera, "timeline camera current")
	key(KEY_W)
	key(KEY_SPACE)
	await wait_frames(28)
	check(film.overlay.skip.held > 0.3 and film.active, "progress before threshold")
	key(KEY_SPACE, false)
	await wait_frames(3)
	check(film.active and film.overlay.skip.held == 0.0, "release resets progress")
	check(film.camera.global_position.x > camera_pos.x and player.global_position == start, "dolly without player movement")
	key(KEY_W, false)
	key(KEY_SPACE)
	await wait_frames(36)
	check(film.active, "separate presses do not add up")
	await wait_frames(26)
	check(not film.active and calls == ["first", "second", "exit"], "held skip once, later cue discarded")
	check(not film.overlay.skip.visible and film.overlay.text == "", "caption and prompt removed")
	check(get_viewport().get_camera_3d() == player.cam and hud.visible and player.controls_enabled, "camera, HUD and controls restored")
	check(not player.invulnerable and player.visible and player.is_physics_processing(), "protection removed")
	check(player.velocity.y < 1.0, "held skip does not jump")
	key(KEY_SPACE, false)
	await wait_frames(4)
	film.skip()
	player.invulnerable = true
	player.controls_enabled = false
	hud.hide()
	film.at(0.12, func(): calls.append("natural"))
	film.during(0.0, 0.13, func(u: float):
		if u == 1.0: calls.append("last sample"))
	film.play("natural", 0.16, finish)
	await wait_frames(30)
	check(calls == ["first", "second", "exit", "natural", "last sample", "exit"], "natural end once")
	check(player.invulnerable and not player.controls_enabled and not hud.visible, "respects previous state")
	film.play("cancel", 0.2, finish)
	film.cancel()
	await wait_frames(20)
	check(not film.active and calls.size() == 6, "abort does not advance story")
	print("[timeline] failures=", failures)
	get_tree().quit(failures)
