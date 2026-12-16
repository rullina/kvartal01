extends "res://tests/integration.gd"
## Оборона школы: маршруты SWAT (вход → верх главной лестницы, чёрная лестница → коридор), 3 волны, парты.
## godot --headless --fixed-fps 60 --path . res://tests/defense.tscn -- --nomouse

func _ready():
	await _start_world()
	story.rifle_item.visible = false
	story._set_phase("play")
	player.invulnerable = true
	var F2: float = school.F2
	player.reset_to(Transform3D(Basis(), Vector3(2.0, F2 + 0.05, 4.0)), -PI / 2, 0.0)
	var D := SchoolDefense.new(); D.name = "Defense"; add_child(D)
	D.game = self_game()
	D.police = D.game.link.police
	# --- маршрут с главного входа
	var a1 := D._spawn("front", 0)
	var t := 0.0
	while t < 40.0 and not (a1.global_position.y > F2 - 0.3):
		await get_tree().physics_frame; t += get_physics_process_delta_time()
	print("[defense] front route: y=%.2f at (%.1f, %.1f) after %.1fs" % [a1.global_position.y, a1.global_position.x, a1.global_position.z, t])
	check(a1.global_position.y > F2 - 0.3, "SWAT from the entrance reaches the 2nd floor (%.1fs)" % t)
	# --- маршрут по чёрной лестнице
	var a2 := D._spawn("back", 0)
	t = 0.0
	while t < 45.0 and a2.global_position.x < -10.0:
		await get_tree().physics_frame; t += get_physics_process_delta_time()
	print("[defense] back route: x=%.1f after %.1fs" % [a2.global_position.x, t])
	check(a2.global_position.x > -10.0, "SWAT from the black stairs reaches the main corridor (%.1fs)" % t)
	for a in [a1, a2]: if is_instance_valid(a): a.queue_free()
	for u in D.police.units.duplicate(): D.police.units.erase(u)
	# --- полная оборона: волны, SWAT убиваются взрывом, как только добегут
	D.skip_intro = true
	D.begin(D.game)
	var done := [false]
	D.finished.connect(func(): done[0] = true)
	t = 0.0
	var waves_seen := {}
	var shield_seen := false
	var died := false
	while not done[0] and t < 360.0:
		await get_tree().create_timer(0.5).timeout
		t += 0.5
		waves_seen[D.wave] = true
		for sh in get_tree().get_nodes_in_group("swat"):
			for c in sh.get_children(): if c is SwatShield: shield_seen = true
		if D.wave == 2 and not died and t > 10.0:
			died = true
			player.invulnerable = false
			player.damage(500.0)
			await get_tree().create_timer(3.5).timeout
			check(not player.is_downed and player.hp > 90.0 and D.deaths == 1, "checkpoint: player revived (hp %.0f)" % player.hp)
			player.invulnerable = true
		for a in get_tree().get_nodes_in_group("swat"):
			if is_instance_valid(a) and a.alive and a.global_position.y > F2 - 0.3 and a.global_position.x > -4.5 and not a.has_goal:
				a.apply_blast(a.global_position + Vector3(0, -0.4, 0), 2.0)
	print("[defense] waves=", waves_seen.keys(), " spawned=", D.spawned, " t=", t)
	check(done[0], "defense finished")
	check(t < 100.0, "SWAT доходят по навмешу, без таймаутов волн (%.0f с, раньше ~160)" % t)
	check(shield_seen, "a SWAT carries a shield")
	check(D.spawned >= 17, "SWAT spawned incl. restarted wave (%d)" % D.spawned)
	check(D.desks.size() == 3, "three desks")
	# оборона в глубине: кабинет 203, игрок не виден из-за северных окон коридора, но виден с постов у двери
	var space := get_viewport().world_3d.direct_space_state
	var head: Vector3 = SchoolDefense.PLAYER_SPOT + Vector3(0, 1.5, 0)
	var los := 0
	for h in SchoolDefense.HOLD:
		var q := PhysicsRayQueryParameters3D.create(h + Vector3(0, 1.5, 0), head, 1)
		if space.intersect_ray(q).is_empty(): los += 1
	check(los >= 3, "door hold posts see the player behind the barricade (%d of %d)" % [los, SchoolDefense.HOLD.size()])
	var win_los := 0
	for wx in [-1.6, 1.0, 3.7]:
		var q2 := PhysicsRayQueryParameters3D.create(Vector3(wx * 2.0, 15.5, -8.0), head, 1)   # вертолёт над улицей севернее школы
		if space.intersect_ray(q2).is_empty(): win_los += 1
	check(win_los == 0, "player is not visible through the corridor windows (%d)" % win_los)
	check(school.room_at(SchoolDefense.PLAYER_SPOT).begins_with("203"), "defense spot is in room 203")
	print("[defense] failures=", failures)
	get_tree().quit(failures)

func self_game() -> Node: return self
