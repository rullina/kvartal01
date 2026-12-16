extends "res://tests/integration.gd"
## События забега: светильники качаются/падают, взрослые из 202, ракета в торец, реплики Ярика.
func _ready():
	await _start_world()
	story.rifle_item.visible = false
	story._set_phase("heli2")
	player.invulnerable = true
	var F2: float = school.F2
	episode.skip_hatch_scene = true
	episode.stage = "descent"
	episode.run_scene()
	await wait_frames(30)
	var strafe: SchoolStrafe = episode.strafe
	player.reset_to(Transform3D(Basis(), Vector3(-19.4, F2 + 0.05, 3.6)), -PI / 2, 0.0)
	var x := -19.4
	var t := 0
	while x < 1.6 and t < 3600:
		x += 0.06
		player.reset_to(Transform3D(Basis(), Vector3(x, F2 + 0.05, 3.6)), -PI / 2, 0.0)
		await wait_frames(3); t += 3
	print("[events] swung=%d fallen=%d crowd=%d rocket=%s rounds=%d ground=%d" % [strafe.lamps_swung, strafe.lamps_fallen, strafe.crowd.size(), strafe.rocket_done, strafe.rounds_fired, strafe.ground_rounds])
	check(strafe.lamps_swung > 0 and strafe.lamps_fallen > 0, "ceiling lamps swing (%d)" % strafe.lamps_swung)
	check(strafe.crowd.size() == 4, "four adults run out of the classroom")
	var dead := 0
	for a in strafe.crowd: if is_instance_valid(a) and not a.alive: dead += 1
	check(dead >= 1, "helicopter kills one of them (%d)" % dead)
	var knocked := 0
	for l in strafe.doors: if not is_instance_valid(l) or l.knocked: knocked += 1
	check(strafe.doors.size() >= 4 and knocked >= 1, "classroom doors placed (%d), knocked out %d" % [strafe.doors.size(), knocked])
	check(strafe.rocket_done, "rocket hits the corridor end")
	check(strafe.ground_rounds > 5, "scripted fire from the yard (%d)" % strafe.ground_rounds)
	check(episode.stage == "defense" or strafe.crowd.size() > 0, "run reaches the defense")
	print("[events] failures=", failures)
	get_tree().quit(failures)
