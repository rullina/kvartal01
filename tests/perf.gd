extends "res://tests/integration.gd"
## Не проверка, а замер нагрузки на отрисовку: вызовы отрисовки, треугольники, объекты в кадре и время кадра
## на каждом уровне качества (scripts/quality.gd). Запуск с окном (xvfb + lavapipe):
##   godot --path . tests/perf.tscn -- --nomouse --noauto
## Время кадра на программном рендере ничего не говорит о видеокарте: сравнивать можно только уровни между собой.

func report(label: String) -> void:
	for i in 8: await get_tree().process_frame
	var t0 := Time.get_ticks_usec()
	for i in 6: await get_tree().process_frame
	var ms := (Time.get_ticks_usec() - t0) / 6000.0
	var P := Performance
	print("[perf] %-22s q=%-9s draws=%5d prims=%8d objects=%5d frame=%6.0f ms vram=%4dMB" % [label, quality.label(),
		P.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME),
		P.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME),
		P.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME),
		ms, P.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0])
	print("[perf]   textures=%dMB buffers=%dMB" % [RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TEXTURE_MEM_USED) / 1048576, RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_BUFFER_MEM_USED) / 1048576])

func at(p: Vector3, yaw: float, pitch := 0.0) -> void:
	player.reset_to(Transform3D(Basis(), p), yaw, pitch)

func _ready():
	await _start_world()
	if OS.get_cmdline_user_args().has("--quick"):
		await report("spawn")
		get_tree().quit()
		return
	var spots := {}
	for m in ["PlayerSpawn", "RoofSpawn", "PoliceStop1"]:
		spots[m] = _mk(m).global_position + Vector3(0, 0.1, 0)
	for lvl in [3, 2, 1, 0]:
		quality.apply(lvl)
		for m in spots:
			at(spots[m], 0.0)
			await report(m)
	sandbox.activate()
	for lvl in [3, 1]:
		quality.apply(lvl)
		demo.visit(203); await report("room 203")
	quality.apply(3)
	at(Vector3(-5.3, 4.5, 8.0), 0.65, 0.05)
	for i in 6: link.spawn("police")
	sandbox.spawn_crowd()
	await get_tree().create_timer(2.0).timeout
	for lvl in [3, 1]:
		quality.apply(lvl)
		await report("crowd+police")
	get_tree().quit()
