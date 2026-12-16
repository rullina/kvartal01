extends "res://tests/integration.gd"

func _ready() -> void:
	Settings.config_path = "user://test-pause.cfg"
	Settings.reset_keys()
	await _start_world()
	player.held = true
	player.aim = true
	story.set_meta("rollcall", true)
	story.take_rifle()
	story._choice.box.button_pressed = true
	await tap(KEY_ESCAPE)
	var before: float = story.phase_t
	check(get_tree().paused and menu.visible and menu.screen == "pause", "Esc pauses")
	check(not player.held and not player.aim, "release held controls")
	await wait_frames(35)
	check(story.phase == "choice" and story.phase_t == before, "pending confirmation frozen")
	menu._settings()
	await wait_frames(2)
	menu.options._show_page(2)
	menu.options._bind(KEY_E)
	await tap(KEY_ESCAPE)
	check(menu.options and menu.options.capture == 0 and get_tree().paused, "Esc cancels binding")
	await tap(KEY_ESCAPE)
	check(not menu.options and get_tree().paused, "settings return to pause")
	await tap(KEY_ESCAPE)
	check(not get_tree().paused and not menu.visible, "Esc resumes")
	await wait_frames(22)
	check(story.phase == "play" and player.controls_enabled, "pending confirmation resumed once")
	await tap(KEY_ESCAPE)
	await wait_frames(240)
	check(story.phase == "play", "radio delay frozen")
	await tap(KEY_ESCAPE)
	await wait_frames(230)
	check(story.phase == "wave1", "radio delay resumed")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(Settings.config_path))
	print("[pause] failures=", failures)
	get_tree().quit(failures)
