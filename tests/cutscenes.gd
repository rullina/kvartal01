extends "res://tests/integration.gd"
## Беглый проход настоящих точек входа с клавиатуры. --jump проверяет короткий прыжок,
## --abort — уход в песочницу, без флагов проверяется пропуск.

func hold_skip() -> void:
	key(KEY_SPACE)
	await wait_frames(58)
	key(KEY_SPACE, false)
	await wait_frames(3)

func _ready() -> void:
	await _start_world()
	var args := OS.get_cmdline_user_args()
	var film: StoryTimeline = story.timeline
	var completed := []
	film.finished.connect(func(id, skipped): completed.append([id, skipped]))
	story.rifle_item.hide()
	story._set_phase("heli2")
	var hatch: SchoolHatch = school.hatch
	player.reset_to(Transform3D(Basis(), hatch.top_point() + Vector3.UP * 0.1), PI, 0.0)
	await wait_frames(24)
	await tap(KEY_E)
	check(film.active and film.scene_id == "hatch" and player.in_hatch, "hatch cut starts")
	await tap(KEY_SPACE)
	check(film.active and film.elapsed < 1.0, "early tap ignored")
	await wait_frames(140)
	if "--abort" in args:
		await tap(KEY_F9)
		await wait_frames(90)
		check(story.phase == "sandbox" and not film.active and completed.is_empty(), "sandbox cancels cut")
		check(player.controls_enabled and not player.in_hatch and not hatch.is_open, "abort restored roof")
	elif "--jump" in args:
		await wait_frames(255)
		check(not film.overlay.prompt.is_empty() and hatch.is_open, "jump prompt after opening")
		await tap(KEY_E)
		check(film.active and film.elapsed >= 9.0, "early jump plays the descent")
		await wait_frames(255)
		check(completed == [["hatch", false]], "jump is not a skip")
	else:
		await hold_skip()
		check(completed == [["hatch", true]], "hold skips hatch once")
	if not "--abort" in args:
		check(episode.stage == "run" and story.phase == "school", "run started")
		check(hatch.is_open and not hatch.lid_pivot.visible and hatch.lid_body.collision_layer == 0, "clear opening")
		check(player.global_position.distance_to(hatch.descend_path()[4]) < 0.35, "player landed in corridor")
		check(player.controls_enabled and not player.in_hatch and not player.invulnerable, "player unlocked and vulnerable")
		check(yarik.global_position.y < 6 and yarik.pose_l_k < 0.01 and yarik.pose_r_k < 0.01, "actor pose reset")
		check(episode.strafe.heli == story.heli2, "one helicopter across scenes")
		check(film.overlay.objective.contains("203"), "goal remains after skip")
		var original = episode.strafe
		await wait_frames(140)
		check(yarik_combat.leader.state == "wait", "Yarik waits for the player")
		player.damage(150.0)
		await wait_frames(155)
		check(not player.is_downed and player.hp == player.MAX_HP and player.controls_enabled, "run checkpoint")
		check(episode.strafe == original and not hud.downed_label.visible and not film.active, "no duplicate run or replay")
		await tap(KEY_F9)
		check(not original.active and player.run_cap == 1.0 and episode.stage == "none", "sandbox stops the run")
	check(get_viewport().get_camera_3d() == player.cam and hud.visible, "camera restored")
	print("[cutscenes] failures=", failures)
	get_tree().quit(failures)
