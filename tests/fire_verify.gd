extends Node3D
## Итоговая проверка пожара (этап 4): сцена без огня, повторный запуск, окна с двух сторон,
## защищённые путь и лестницы при полном выгорании покрытия.
## godot --headless --fixed-fps 60 tests/fire_verify.tscn
const Fire := preload("res://scripts/school/fire/school_fire.gd")
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
var failures := 0

func check(ok: bool, label: String) -> void:
	if not ok:
		failures += 1
		printerr("[check] FAIL ", label)

func _build() -> School:
	seed(1105)
	var school := School.new()
	add_child(school)
	await get_tree().physics_frame
	await get_tree().physics_frame
	return school

func _free(school: School) -> void:
	school.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _burn(seconds: float) -> Dictionary:
	# Штатный демонстрационный очаг в 203; время огня идёт шагами по 0,2 с.
	var school: School = await _build()
	var fire := school.get_node("Fire") as Fire
	var room := school.room("203")
	var center: Vector2 = room.rect.get_center()
	fire._on_blast(Vector3(center.x, room.y0 + 0.6, center.y), 0.6, 0)
	fire.set_physics_process(false)
	var result := {"first_ceiling": -1.0, "first_hole": -1.0, "peak_ceiling": 0, "peak_other": 0, "smoke_10": 0.0, "burned_ceiling": 0}
	var started := {}
	for i in int(seconds / Grid.STEP):
		fire._step()
		fire.damage.flush_wall()
		var t := (i + 1) * Grid.STEP
		var ceiling := 0
		for cell in fire.grid.burning:
			if cell.is_ceiling():
				ceiling += 1
				started[cell] = true
				if result.first_ceiling < 0.0:
					result.first_ceiling = snappedf(t, 0.01)
		result.peak_ceiling = maxi(result.peak_ceiling, ceiling)
		result.peak_other = maxi(result.peak_other, fire.grid.burning.size() - ceiling)
		if result.first_hole < 0.0 and school.fire_floor.holes > 0:
			result.first_hole = snappedf(t, 0.01)
		if i == 49:
			result.smoke_10 = snappedf(fire.fx.smoke.get(room.name, 0.0), 0.01)
		if i % 10 == 9:
			await get_tree().physics_frame
	for cell in started:
		result.burned_ceiling += 1 if cell.fuel <= 0.0 else 0
	result.holes = school.fire_floor.holes
	await _free(school)
	return result

func _no_fire() -> void:
	var school: School = await _build()
	var fire := school.get_node("Fire") as Fire
	for i in 120:
		await get_tree().physics_frame
	check(not fire.is_physics_processing(), "no fire: simulation sleeps")
	check(fire.grid.burning.is_empty() and fire.grid.warm.is_empty(), "no fire: nothing heated")
	check(fire.fx.active.is_empty() and fire.fx.layers.is_empty() and fire.fx.smoke.is_empty(), "no fire: no effects or smoke")
	check(fire.fx.windows.active.is_empty() and fire.damage.ceiling_marks.is_empty() and not fire.exposure.veil.visible, "no fire: no window flame, no soot, no veil")
	check(school.fire_floor.holes == 0 and not fire.ceilings.is_empty(), "no fire: floors whole, ceilings present")
	# Окно, разбитое без пожара, пламени не даёт.
	school.windows[0].glass.shatter()
	for i in 30:
		fire.fx.update(fire.grid, {})
	check(fire.fx.windows.active.is_empty(), "no fire: broken window stays dark")
	await _free(school)

func _windows_both_sides() -> void:
	var school: School = await _build()
	var fire := school.get_node("Fire") as Fire
	var camera := Camera3D.new()
	add_child(camera)
	camera.current = true
	var south := -1
	var north := -1
	for i in school.windows.size():
		var win: Dictionary = school.windows[i]
		if south < 0 and (win.room as String).begins_with("203") and win.out.z > 0.9:
			south = i
		if north < 0 and win.room == "Коридор 2 этажа" and win.out.z < -0.9:
			north = i
	check(south >= 0 and north >= 0, "windows on both facades found")
	if south < 0 or north < 0:
		await _free(school)
		return
	var grid := Grid.new()
	for i in [south, north]:
		var win: Dictionary = school.windows[i]
		for dx in [0.0, 0.4]:
			var cell := grid.add(win.pos - win.out * 1.6 - Vector3.UP * 1.1 + Vector3.RIGHT * dx, Grid.Kind.WOOD)
			cell.room = win.room
			grid.heat(cell, 600.0)
	grid.tick()
	camera.global_position = (school.windows[south].pos + school.windows[north].pos) * 0.5 + Vector3.UP * 2.0
	for i in 20:
		fire.fx.windows.update(grid, camera.global_position, true)
	check(fire.fx.windows.active.is_empty(), "both windows whole: no flame")
	school.windows[south].glass.shatter()
	for i in 20:
		fire.fx.windows.update(grid, camera.global_position, true)
	check(fire.fx.windows.active.has(south) and not fire.fx.windows.active.has(north), "only the broken facade burns")
	school.windows[north].glass.shatter()
	for i in 20:
		fire.fx.windows.update(grid, camera.global_position, true)
	check(fire.fx.windows.active.size() == 2, "both facades burn after both break")
	for i in [south, north]:
		if fire.fx.windows.active.has(i):
			var tongue = fire.fx.windows.active[i]
			var win: Dictionary = school.windows[i]
			check((tongue.global_basis.z - (win.out as Vector3)).length() < 0.01, "tongue %d points outward %s" % [i, win.out])
			check((tongue.global_position - win.pos).dot(win.out) > 0.0, "tongue %d starts outside the wall plane" % i)
	await _free(school)

func _protected_paths() -> void:
	var school: School = await _build()
	var fire := school.get_node("Fire") as Fire
	# Всё покрытие 2 этажа горит до конца: плита режется только вне пути.
	for tile in fire.damage.floor_tiles:
		for i in 160:
			tile.fuel = maxf(0.0, tile.fuel - tile.material.rate * Grid.STEP)
			fire.damage.apply(tile, null, {})
	check(school.fire_floor.holes <= school.fire_floor.MAX_HOLES, "hole budget")
	for name: String in school.fire_floor.room_holes:
		var room := school.room(name)
		check(room.y0 == school.F2 and (room.floor == 1 or room.floor == 4), "hole only in a classroom: " + name)
		check(not name.begins_with("Коридор") and not name.contains("лестница"), "no hole in corridor or stairs: " + name)
	check(school.fire_floor.room_holes.size() > 0, "classroom slabs do fail in a total burn")
	# Нижний потолок под провалом исчез, остальные целы.
	var lower := 0
	for list in fire.ceilings.values():
		lower += list.size()
	check(lower > 150, "ceilings elsewhere remain")
	await _free(school)

func _ready() -> void:
	await _no_fire()
	var first := await _burn(45.0)
	var second := await _burn(45.0)
	print("[verify] run1 ", first)
	print("[verify] run2 ", second)
	check(first == second, "restart reproduces the same fire")
	check(first.first_ceiling >= 3.0 and first.first_ceiling <= 8.5, "first ceiling section 3-8.5 s")
	check(first.first_hole >= 28.0 and first.holes <= 1, "single late collapse in 203")
	check(first.peak_ceiling <= Grid.MAX_CEILING and first.peak_other <= Grid.MAX_BURNING, "fire budgets")
	check(first.smoke_10 > 0.8 and first.smoke_10 < 2.6, "smoke at 10 s is a layer, not the whole room")
	await _windows_both_sides()
	await _protected_paths()
	print("[verify] failures=", failures)
	get_tree().quit(1 if failures else 0)
