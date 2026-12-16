extends Node3D
## Контрольный замер этапа 2: godot --headless --fixed-fps 60 tests/fire_stage2_probe.tscn -- --fire-demo
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
func _ready() -> void:
	if not "--fire-demo" in OS.get_cmdline_user_args():
		printerr("Expected --fire-demo")
		get_tree().quit(1)
		return
	seed(1105)
	var school := School.new()
	add_child(school)
	var fire = school.get_node("Fire")
	var camera := Camera3D.new()
	add_child(camera)
	camera.position = Vector3(-5.28, 4.43 + 1.59, 9.04)
	camera.rotation = Vector3(0.055, 0.65, 0)
	camera.current = true
	var start := Time.get_ticks_usec()
	var first_ceiling := -1.0
	var first_collapse := -1.0
	var ceiling_done := -1.0
	var worst_ms := 0.0
	var started := {}
	var done := {}
	for i in range(1, 2401):
		var t0 := Time.get_ticks_usec()
		await get_tree().physics_frame
		for c in fire.grid.burning:
			if c.is_ceiling() and not started.has(c):
				started[c] = i / 60.0
		for c in started:
			if not done.has(c) and c.fuel <= 0.0:
				done[c] = i / 60.0 - started[c]
		if first_ceiling < 0.0 and not started.is_empty():
			first_ceiling = i / 60.0
		if first_collapse < 0.0 and school.fire_floor.holes > 0:
			first_collapse = i / 60.0
		if i in [150, 300, 600, 1200, 2400]:
			var kinds := {}
			var in_room := {}
			var ceiling_burning := 0
			for cell in fire.grid.burning:
				var key: String = "floor" if fire.damage.floor_tiles.has(cell) else Grid.Kind.keys()[cell.kind]
				kinds[key] = kinds.get(key, 0) + 1
				if cell.is_ceiling():
					ceiling_burning += 1
				if cell.room.begins_with("203"):
					in_room[key] = in_room.get(key, 0) + 1
			var burnt := 0
			for c in done:
				burnt += 1
			print("[probe2] s=", i / 60, " all=", kinds, " 203=", in_room, " ceilingStarted=", started.size(), " ceilingDone=", burnt, " holes=", school.fire_floor.holes, " smoke203=", snapped(fire.fx.smoke.get(school.room("203").name, 0.0), 0.01), " plumes=", fire.fx.active.size(), " first_ceiling=", first_ceiling, " first_collapse=", first_collapse)
	var durations: Array = done.values()
	durations.sort()
	if not durations.is_empty():
		print("[probe2] ceiling burn seconds min=", durations[0], " median=", durations[durations.size() / 2], " max=", durations[-1])
	print("[probe2] cpu_ms=", (Time.get_ticks_usec() - start) / 1000.0)
	school.queue_free()
	camera.queue_free()
	await get_tree().process_frame
	get_tree().quit()
