extends Node3D
## Контрольный замер: godot --headless --fixed-fps 60 tests/fire_stage1_probe.tscn -- --fire-demo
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
	var previous_holes := 0
	for i in range(1, 2401):
		await get_tree().physics_frame
		if school.fire_floor.holes != previous_holes:
			previous_holes = school.fire_floor.holes
			print("[probe] collapse t=", i / 60.0, " total=", previous_holes)
		if i in [300, 600, 1200, 2400]:
			var kinds := {}
			var in_room := {}
			for cell in fire.grid.burning:
				var key: String = "floor" if fire.damage.floor_tiles.has(cell) else Grid.Kind.keys()[cell.kind]
				kinds[key] = kinds.get(key, 0) + 1
				if cell.room.begins_with("203"):
					in_room[key] = in_room.get(key, 0) + 1
			print("[probe] s=", i / 60, " all=", kinds, " 203=", in_room, " holes=", school.fire_floor.holes, " smoke=", fire.fx.smoke.get(school.room("203").name, 0.0), " hall=", fire.fx.smoke.get("Коридор 2 этажа", 0.0), " cpu_ms=", (Time.get_ticks_usec() - start) / 1000.0)
	school.queue_free()
	camera.queue_free()
	await get_tree().process_frame
	get_tree().quit()
