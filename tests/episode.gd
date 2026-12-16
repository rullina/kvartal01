extends "res://tests/integration.gd"

func until_stage(s: String, frames: int) -> bool:
	for i in frames:
		if episode.stage == s: return true
		await get_tree().physics_frame
	return episode.stage == s

func _ready():
	await _start_world()
	story.rifle_item.visible = false
	story._set_phase("play")
	# вне фазы heli2 люк в кампании закрыт
	var hatch: SchoolHatch = school.hatch
	player.reset_to(Transform3D(Basis(), hatch.top_point() + Vector3.UP * 0.1), PI, 0.0)
	await wait_frames(30)
	check(episode.hint() == "" and sandbox._near_hatch(), "hatch near, no prompt before heli2")
	await tap(KEY_E)
	check(episode.stage == "none", "E ignored before heli2")
	story._set_phase("heli2")
	await wait_frames(4)
	check(episode.hint() == "E — спуститься в люк", "prompt in heli2")
	await tap(KEY_E)
	check(episode.stage == "descent" and story.phase == "school", "descent started")
	check(await until_stage("run", 800), "corridor reached (12 s hatch scene)")
	check(absf(story.timeline.elapsed - 12.0) < 0.05 and not story.timeline.active, "full hatch timeline")
	var lid_hits: int = hatch.lid_body.get("hits") if hatch.lid_body.get_script() != null else 0
	print("[hatch] lid hits=", lid_hits, " yarik=", yarik.global_position)
	check(lid_hits >= 5, "heli bursts hit the hatch lid (%d)" % lid_hits)
	check(not hatch.lid_pivot.visible, "lid torn off")
	check(yarik.global_position.y < 6.0, "yarik jumped down")
	check(await until_stage("run", 600), "run scene started")
	check(player.global_position.y > 4.0 and player.global_position.y < 5.0, "player on 2nd floor")
	check(player.controls_enabled and player.run_cap < 0.5, "controls kept, run limited")
	var strafe: SchoolStrafe = episode.strafe
	check(is_instance_valid(strafe.heli) and strafe.heli.manual_fire, "gunship under scene control")
	# игрок бежит по коридору: вертолёт стреляет, стёкла бьются, стена принимает пули
	var broken0 := 0
	for w in school.windows: if w.glass.broken: broken0 += 1
	player.reset_to(Transform3D(Basis(), Vector3(-14.0, 4.4, 3.5)), -PI / 2, 0.0)
	player.invulnerable = true
	await wait_frames(420)
	var broken1 := 0
	for w in school.windows: if w.glass.broken: broken1 += 1
	print("[episode] rounds=", strafe.rounds_fired, " glass ", broken0, "->", broken1)
	check(strafe.rounds_fired > 40, "heli fired %d rounds" % strafe.rounds_fired)
	check(broken1 > broken0, "windows shot out")
	check(episode.stage == "run", "still running")
	player.reset_to(Transform3D(Basis(), Vector3(7.8, 4.4, 5.5)), -PI / 2, 0.0)
	await wait_frames(10)
	check(episode.stage == "defense" and player.run_cap == 1.0, "run ends, defense of the school starts")
	await wait_frames(240)
	check(is_instance_valid(episode.defense) and episode.defense.desks.size() == 3, "barricade desks placed")
	episode.defense.stop()
	await wait_frames(5)
	player.invulnerable = false
	episode.blackout()   # ветка камеры в сюжет не входит, но код проверяем напрямую
	check(await until_stage("blackout", 600), "blackout")
	check(await until_stage("cell", 600), "cell")
	var cell: SchoolCell = episode.cell
	check(is_instance_valid(cell) and cell.cellmate != null, "cell and cellmate")
	await wait_frames(30)
	check(player.is_on_floor() and cell.to_local(player.global_position).distance_to(Vector3(1.9, SchoolCell.FLOOR_Y, -1.2)) < 0.5, "player in cell")
	# стена до пролома цела
	var wall := cell.breach_wall
	var cap_test := func(): return player.test_move(Transform3D(Basis(), player.global_position - Vector3(0, 0, 0)), Vector3(0, 0, 0))
	var alive0 := wall.alive.count(1)
	check(await until_stage("breach", 600), "breach started")
	check(await until_stage("rescue", 600), "car arrived")
	check(wall.alive.count(1) < alive0, "wall broken")
	# проём: капсулой можно пройти насквозь на уровне пола в габарите машины
	var space := get_world_3d().direct_space_state
	var clear := 0
	for dx in [-1.2, -0.6, 0.0, 0.6, 1.2]:
		for y in [0.2, 1.0, 1.9]:
			var a: Vector3 = cell.global_transform * Vector3(dx, SchoolCell.FLOOR_Y + y, SchoolCell.WALL_Z - 0.6)
			var b: Vector3 = cell.global_transform * Vector3(dx, SchoolCell.FLOOR_Y + y, SchoolCell.WALL_Z + 0.6)
			var q := PhysicsRayQueryParameters3D.create(a, b, 1)
			if space.intersect_ray(q).is_empty(): clear += 1
	check(clear == 15, "opening clear %d/15" % clear)
	# краны: стены вокруг проёма остались (боковые куски)
	var sa: Vector3 = cell.global_transform * Vector3(2.7, SchoolCell.FLOOR_Y + 1.0, SchoolCell.WALL_Z - 0.6)
	var sb: Vector3 = cell.global_transform * Vector3(2.7, SchoolCell.FLOOR_Y + 1.0, SchoolCell.WALL_Z + 0.6)
	check(not space.intersect_ray(PhysicsRayQueryParameters3D.create(sa, sb, 1)).is_empty(), "side wall remains")
	# рядом с машиной можно стоять и сесть
	player.reset_to(Transform3D(Basis(), cell.global_transform * Vector3(1.9, SchoolCell.FLOOR_Y + 0.05, CAR_Z())), 0.0, 0.0)
	await wait_frames(20)
	check(cell.near_car(player.global_position) and episode.hint() == "E — сесть в машину", "boarding prompt")
	await tap(KEY_E)
	check(episode.stage == "end", "boarded, end card")
	print("[episode] failures=", failures)
	get_tree().quit(failures)

func CAR_Z() -> float:
	return SchoolCell.CAR_STOP_Z
