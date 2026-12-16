extends Node3D
## Объём верхнего слоя в комнате определяет его нижнюю границу и плотность.
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
const SmokeFlow := preload("res://scripts/school/fire/smoke_flow.gd")
const Plume := preload("res://scripts/school/fire/fire_plume.gd")
const Windows := preload("res://scripts/school/fire/fire_windows.gd")
const MAX_PLUMES := 12
const FAR := 36.0
const MAX_LIGHTS := 4
const LIGHT_SPACING := 2.25

var rooms := {}
var smoke := {}
var flow: SmokeFlow
var windows: Windows
var layers: Dictionary[String, FogVolume] = {}
var active: Dictionary[Grid.Cell, Plume] = {}
var pool: Array[Plume] = []

func setup(school: School) -> void:
	for room in school.rooms:
		rooms[room.name] = room
	flow = SmokeFlow.new(school, rooms)
	windows = Windows.new()
	add_child(windows)
	windows.setup(school)

func _layer(room: Dictionary, depth: float) -> void:
	var rect: Rect2 = room.rect
	var center := rect.get_center()
	var name: String = room.name
	if not layers.has(name):
		var layer := FogVolume.new()
		layer.shape = RenderingServer.FOG_VOLUME_SHAPE_BOX
		var mat := FogMaterial.new()
		mat.albedo = Color(0.115, 0.105, 0.098)
		mat.edge_fade = 0.12
		layer.material = mat
		add_child(layer)
		layers[name] = layer
	var volume := layers[name]
	volume.size = Vector3(rect.size.x, depth, rect.size.y)
	volume.global_position = Vector3(center.x, room.y1 - depth * 0.5, center.y)
	(volume.material as FogMaterial).density = minf(1.15, depth * 0.43)

func _cap(room: Dictionary) -> float:
	var height: float = room.y1 - room.y0
	return maxf(height - CLEAR_ZONE, height * 0.5) if height > 2.0 else height

func _smoke(grid: Grid, drafts: Dictionary) -> void:
	for cell in grid.burning:
		if not rooms.has(cell.room):
			continue
		var room: Dictionary = rooms[cell.room]
		var area := (room.rect as Rect2).get_area()
		var depth: float = smoke.get(cell.room, 0.0)
		smoke[cell.room] = minf(_cap(room), depth + cell.intensity() * (0.4 if cell.is_ceiling() else 1.0) * Grid.STEP * SMOKE_PER_BURN / area)
	flow.exchange(smoke)
	for name: String in smoke.keys():
		var wind: Vector3 = drafts.get(name, Vector3.ZERO)
		var depth: float = minf(smoke[name], _cap(rooms[name]))
		depth -= Grid.STEP * (0.015 + depth * (0.038 + 0.07 * minf(wind.length(), 2.0)))
		if depth <= 0.0:
			smoke.erase(name)
			if layers.has(name):
				layers[name].queue_free()
				layers.erase(name)
			continue
		smoke[name] = depth
		if depth > 0.05:
			_layer(rooms[name], depth)
		elif layers.has(name):
			(layers[name].material as FogMaterial).density = 0.0

## Классы поверхностей для выбора видимых очагов: мебель не должна занять все места.
enum Surface { OBJECT, FLOOR, WALL, CEILING }
const QUOTA := [6, 4, 4, 3]
const SPACING := 0.9
const BEHIND_PENALTY := 7.0
const STICKY_BONUS := 3.0
const SMOKE_PER_BURN := 0.6
## Нижняя зона над полом остаётся без дыма, пока слой не заполнит комнату: по ней читается выход.
const CLEAR_ZONE := 0.9

func _surface(cell: Grid.Cell) -> Surface:
	if cell.is_ceiling():
		return Surface.CEILING
	if cell.is_covering():
		return Surface.FLOOR
	return Surface.WALL if cell.kind == Grid.Kind.FINISH else Surface.OBJECT

func _pick(grid: Grid, eye: Vector3, forward: Vector3) -> Array[Grid.Cell]:
	# Оценка: расстояние, штраф за спину и бонус уже показанным очагам (меньше переключений при повороте).
	var scored: Array[Dictionary] = []
	for cell in grid.burning:
		var offset := cell.pos - eye
		var distance := offset.length()
		if distance > FAR:
			continue
		var score := distance
		if distance > 2.0 and offset.dot(forward) < 0.2 * distance:
			score += BEHIND_PENALTY
		if active.has(cell):
			score -= STICKY_BONUS
		scored.append({"cell": cell, "score": score})
	scored.sort_custom(func(a, b): return a.score < b.score)
	var chosen: Array[Grid.Cell] = []
	var taken := [0, 0, 0, 0]
	for entry in scored:
		if chosen.size() == MAX_PLUMES:
			break
		var cell: Grid.Cell = entry.cell
		var kind := _surface(cell)
		if taken[kind] >= QUOTA[kind]:
			continue
		var crowded := false
		for other in chosen:
			if _surface(other) == kind and other.pos.distance_squared_to(cell.pos) < SPACING * SPACING:
				crowded = true
				break
		if not crowded:
			chosen.append(cell)
			taken[kind] += 1
	# Свободные места отдаём ближайшим из оставшихся.
	for entry in scored:
		if chosen.size() == MAX_PLUMES:
			break
		if not chosen.has(entry.cell):
			chosen.append(entry.cell)
	return chosen

func update(grid: Grid, drafts: Dictionary) -> void:
	_smoke(grid, drafts)
	var camera := get_viewport().get_camera_3d()
	var eye := camera.global_position if camera else Vector3.ZERO
	var candidates: Array[Grid.Cell] = []
	if camera:
		candidates = _pick(grid, eye, -camera.global_basis.z)
	windows.update(grid, eye, camera != null)
	for cell in active.keys():
		if not candidates.has(cell):
			active[cell].stop()
			pool.append(active[cell])
			active.erase(cell)
	# Несколько близких очагов освещают один и тот же участок.
	# Оставляем ближайший к камере источник, сами частицы видны у всех.
	var lit: Array[Vector3] = []
	candidates.sort_custom(func(a, b): return eye.distance_squared_to(a.pos) < eye.distance_squared_to(b.pos))
	for rank in candidates.size():
		var cell := candidates[rank]
		if not active.has(cell):
			if pool.is_empty():
				var plume := Plume.new()
				add_child(plume)
				pool.append(plume)
			active[cell] = pool.pop_back()
		var height := 4.0
		if rooms.has(cell.room):
			height = rooms[cell.room].y1 - cell.pos.y
		var distance := eye.distance_to(cell.pos)
		var shape := Plume.Mode.OBJECT
		match _surface(cell):
			Surface.FLOOR: shape = Plume.Mode.COVERING
			Surface.WALL: shape = Plume.Mode.WALL
			Surface.CEILING: shape = Plume.Mode.CEILING
		var illuminate := lit.size() < MAX_LIGHTS and distance < Plume.NEAR_DISTANCE and shape != Plume.Mode.CEILING
		for p in lit:
			if p.distance_squared_to(cell.pos) < LIGHT_SPACING * LIGHT_SPACING:
				illuminate = false
				break
		if illuminate:
			lit.append(cell.pos)
		active[cell].show_at(cell.pos, cell.intensity(), cell.draft.limit_length(), height, distance, rank, illuminate, shape)
