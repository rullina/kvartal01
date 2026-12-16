extends "res://tests/integration.gd"
## Нагрузочный тест разрушения: подряд подрываем все стены школы, считаем обломки и время физики.
func _ready():
	await _start_world()
	await wait_frames(20)
	seed(7)
	var sch = school
	var walls: Array = sch.walls
	print("[stress] baseline physics_ms=%.1f" % (Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0))
	var cells0 := 0
	for w in walls: cells0 += w.alive.count(1)
	var t0 := Time.get_ticks_msec()
	var worst := 0.0
	var round_n := 0
	for r in 3:
		for w in walls:
			var a: AABB = w.world_aabb()
			var p := a.get_center() + Vector3(randf_range(-1, 1) * a.size.x * 0.3, randf_range(-0.5, 0.5) * a.size.y * 0.3, randf_range(-1, 1) * a.size.z * 0.3)
			w.blast(p, 2.2, 4.0)
		await wait_frames(10)
		worst = maxf(worst, Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS))
		round_n += 1
		print("[stress] round %d debris=%d bodies=%d physics_ms=%.1f" % [round_n, sch.debris.size(), int(Performance.get_monitor(Performance.PHYSICS_3D_ACTIVE_OBJECTS)), Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0])
	await wait_frames(240)
	print("[stress] settled physics_ms=%.1f" % (Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0))
	var cells1 := 0
	for w in walls: cells1 += w.alive.count(1)
	var lost := 0
	for d in sch.debris:
		if is_instance_valid(d) and d.global_position.y < -10.0: lost += 1
	print("[stress] cells %d -> %d, debris=%d lost_below_world=%d worst_physics_ms=%.1f wall_time=%.1fs" % [cells0, cells1, sch.debris.size(), lost, worst * 1000.0, (Time.get_ticks_msec() - t0) / 1000.0])
	check(cells1 < cells0, "walls were destroyed")
	check(sch.debris.size() <= 260, "debris cap held")
	check(lost == 0 or lost < sch.debris.size() / 4, "debris stays in the world")
	check(not is_nan(player.global_position.x), "player ok")
	print("[stress] ", "OK" if failures == 0 else "FAIL")
	get_tree().quit(failures)
