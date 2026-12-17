extends Node3D
## Золотая трасса огня и дыма для сверки с C# (unity/Kvartal01/Tests~/Fire).
## Берёт настоящую школу и настоящий код сетки, подъёма жара и дыма. Взрыв и луч «нет преграды»
## заменены: без лучей, тепло ходит только внутри одного помещения (то же делает C#).
## godot --headless --fixed-fps 60 tests/fire_trace.tscn -- --out=tests/golden
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
const STEPS := 225
var failures := 0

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

func _out_dir() -> String:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--out="):
			return arg.substr(6)
	return "tests/golden"

func _save(path: String, data: Variant) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		failures += 1
		printerr("[trace] cannot write ", path)
		return
	file.store_string(JSON.stringify(data))
	file.close()
	print("[trace] wrote ", path)

func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]

func _fixture(school: School, fire: Node) -> Dictionary:
	var index := {}
	var cells := []
	var grid: Grid = fire.grid
	for key in grid._buckets:
		for cell: Grid.Cell in grid._buckets[key]:
			index[cell] = cells.size()
			cells.append({"p": _v(cell.pos), "k": int(cell.kind), "r": cell.room})
	var ceilings := {}
	for name in fire.ceilings:
		ceilings[name] = (fire.ceilings[name] as Array).map(func(c): return index[c])
	var rooms := []
	for room in school.rooms:
		var rect: Rect2 = room.rect
		rooms.append({"name": room.name, "x": rect.position.x, "y": rect.position.y, "w": rect.size.x, "h": rect.size.y,
			"y0": room.y0, "y1": room.y1, "floor": room.floor})
	var openings := []
	for link in fire.fx.flow._openings:
		openings.append({"a": link.a, "b": link.b, "top": link.top, "height": link.height, "width": link.width, "aperture": link.aperture()})
	return {"cells": cells, "ceilings": ceilings, "rooms": rooms, "openings": openings, "index": index}

func _blast(fire: Node, pos: Vector3, radius: float) -> void:
	if fire.grid.nearby(pos, radius + 1.8).is_empty():
		failures += 1
		printerr("[trace] blast hits nothing")
	fire._blasts.append(Vector4(pos.x, pos.y, pos.z, radius))

func _same_room(a: Grid.Cell, b: Grid.Cell) -> bool:
	return not a.room.is_empty() and a.room == b.room

func _step(fire: Node) -> void:
	var grid: Grid = fire.grid
	for event in fire._blasts:
		var pos := Vector3(event.x, event.y, event.z)
		var reach: float = event.w + 1.8
		for cell in grid.nearby(pos, reach):
			grid.heat(cell, (650.0 + 150.0 * event.w) * (1.0 - pos.distance_to(cell.pos) / reach))
	fire._blasts.clear()
	for cell in grid.burning:
		cell.draft = fire.drafts.get(cell.room, Vector3.ZERO)
	fire._lift()
	grid.tick(_same_room)
	fire.fx._smoke(grid, fire.drafts)

func _run(school: School, fire: Node, index: Dictionary) -> Array:
	fire.set_physics_process(false)
	var trace := []
	var grid: Grid = fire.grid
	for i in STEPS:
		_step(fire)
		var burning := []
		var fuel := 0.0
		var temp := 0.0
		var ceilings := 0
		for cell in grid.burning:
			burning.append(index[cell])
			ceilings += 1 if cell.is_ceiling() else 0
		for cell in index:
			fuel += cell.fuel
			temp += cell.temperature
		var smoke := {}
		for name in fire.fx.smoke:
			smoke[name] = fire.fx.smoke[name]
		trace.append({"burning": burning.size(), "ceiling": ceilings, "warm": grid.warm.size(), "fuel": fuel, "temp": temp,
			"order": burning if i % 15 == 14 else [], "smoke": smoke})
		if i % 10 == 9:
			await get_tree().physics_frame
	return trace

func _ready() -> void:
	var dir := _out_dir()
	DirAccess.make_dir_recursive_absolute(dir)
	var school: School = await _build()
	var fire := school.get_node("Fire")
	var fixture := _fixture(school, fire)
	var index: Dictionary = fixture.index
	fixture.erase("index")
	_save(dir + "/fire_fixture.json", fixture)
	var room := school.room("203")
	var center: Vector2 = room.rect.get_center()
	# Сценарий 1: штатный взрыв в центре 203 (как в fire_verify).
	_blast(fire, Vector3(center.x, room.y0 + 0.6, center.y), 0.6)
	var first: Array = await _run(school, fire, index)
	_save(dir + "/fire_trace_blast.json", {"blast": [center.x, room.y0 + 0.6, center.y, 0.6], "steps": first})
	await _free(school)
	# Сценарий 2: то же, но окно 203 разбито заранее: сквозняк, дым тянет наружу.
	school = await _build()
	fire = school.get_node("Fire")
	var window := -1
	for i in school.windows.size():
		if (school.windows[i].room as String).begins_with("203"):
			window = i
			break
	if window < 0:
		failures += 1
		printerr("[trace] no 203 window")
	else:
		var win: Dictionary = school.windows[window]
		var again := _fixture(school, fire)
		var index2: Dictionary = again.index
		again.erase("index")
		if JSON.stringify(again) != JSON.stringify(fixture):
			failures += 1
			printerr("[trace] second school differs from the first")
		fire._draft(null, win)
		_blast(fire, Vector3(center.x, room.y0 + 0.6, center.y), 0.6)
		var second: Array = await _run(school, fire, index2)
		# Заметка: те же ячейки, потому что мир строится детерминированно.
		_save(dir + "/fire_trace_draft.json", {"blast": [center.x, room.y0 + 0.6, center.y, 0.6], "draft_room": win.room,
			"draft": _v(fire.drafts[win.room]), "steps": second})
	await _free(school)
	print("[trace] failures=", failures)
	get_tree().quit(1 if failures else 0)
