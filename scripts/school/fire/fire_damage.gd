extends RefCounted
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
var school: School
var floor_tiles: Dictionary[Grid.Cell, Rect2] = {}
const SLAB_HEAT_SECONDS := 29.0
const HOLE_SIZE := 0.8
const CEILING_MARKS := 80
var on_hole := Callable()
var ceiling_marks: Dictionary[Grid.Cell, Decal] = {}
var slab_heat: Dictionary[Grid.Cell, float] = {}
var protected_tiles: Dictionary[Grid.Cell, bool] = {}
var _marks: Dictionary[Grid.Cell, Decal] = {}
var _failed: Dictionary[SchoolWall, Vector3] = {}

func _init(host: School) -> void:
	school = host

func apply(cell: Grid.Cell, surface: Node3D, curtain: Dictionary) -> void:
	var loss := 1.0 - cell.fraction()
	if surface is SchoolWall:
		if surface.scorch(cell.pos, cell.material.rate * Grid.STEP / cell.material.capacity):
			_failed[surface as SchoolWall] = cell.pos
	elif surface is RigidBody3D:
		var mesh := surface.get_child(0) as MeshInstance3D
		mesh.set_instance_shader_parameter(&"charring", loss)
		if cell.fuel <= 0.0:
			var half := 0.56 if surface.mass > 8.0 else 0.18
			for side in [-1.0, 1.0]:
				var pos := cell.pos + surface.global_basis.z * (half * float(side) * 0.5)
				school.spawn_chunk([[pos, Vector3(0.38, 0.045, half)]], surface.global_basis, cell.pos + Vector3.UP, 0.6, false)
				var chunk := school.debris.back() as RigidBody3D
				chunk.linear_velocity += surface.linear_velocity
				chunk.get_child(-1).set_instance_shader_parameter(&"charring", 0.94)
			school.props.erase(surface)
			surface.collision_layer = 0
			surface.queue_free()
	elif not curtain.is_empty():
		for ref in curtain.curtains:
			var mm: MultiMesh = school.curtain_mm[ref[0]]
			var data := mm.get_instance_custom_data(ref[1])
			data.a = loss
			mm.set_instance_custom_data(ref[1], data)
	elif floor_tiles.has(cell):
		_floor(cell, loss)
	elif cell.is_ceiling():
		_ceiling(cell, loss)

func flush_wall() -> void:
	# Отделяем дорогой поиск островков от шага нагрева, не более одной стены за кадр.
	if not _failed.is_empty():
		var wall: SchoolWall = _failed.keys()[0]
		var point := _failed[wall]
		_failed.erase(wall)
		wall.drop_scorched(point)

func pending() -> bool:
	return not _failed.is_empty()

func _floor(cell: Grid.Cell, loss: float) -> void:
	var tile := floor_tiles[cell]
	if not _marks.has(cell):
		var mark := Decal.new()
		mark.texture_albedo = VehFx.scorch_tex()
		mark.cull_mask = 1
		mark.distance_fade_enabled = true
		mark.distance_fade_begin = 22.0
		mark.normal_fade = 0.6
		school.add_child(mark)
		mark.global_position = cell.pos - Vector3.UP * 0.063
		_marks[cell] = mark
		if _marks.size() > 160:
			var oldest: Grid.Cell = _marks.keys()[0]
			_marks[oldest].queue_free()
			_marks.erase(oldest)
	var mark := _marks[cell]
	var extent := tile.size * (0.6 + 1.05 * sqrt(loss))
	mark.size = Vector3(extent.x, 0.08, extent.y)
	mark.modulate.a = smoothstep(0.0, 0.75, loss)
	# Отделка и несущая плита имеют независимые запасы прочности.
	if cell.pos.y < school.F2 or school.fire_floor.room_holes.has(cell.room):
		return
	if not protected_tiles.has(cell):
		protected_tiles[cell] = _protected(cell, tile)
	if protected_tiles[cell]:
		return
	slab_heat[cell] = slab_heat.get(cell, 0.0) + Grid.STEP
	if slab_heat[cell] + 0.001 < SLAB_HEAT_SECONDS:
		return
	var cut := Rect2(tile.get_center() - Vector2.ONE * HOLE_SIZE * 0.5, Vector2.ONE * HOLE_SIZE)
	if tile.encloses(cut) and school.fire_floor.collapse(school, cut, cell.room):
		cell.fuel = 0.0
		if on_hole.is_valid():
			on_hole.call(cut, school.C1 - 0.06)

func _ceiling(cell: Grid.Cell, loss: float) -> void:
	# Гарь на потолке; отделка не нагружает плиту и не пробивает её.
	if not ceiling_marks.has(cell):
		var mark := Decal.new()
		mark.texture_albedo = VehFx.scorch_tex()
		mark.cull_mask = 1
		mark.distance_fade_enabled = true
		mark.distance_fade_begin = 22.0
		mark.normal_fade = 0.6
		school.add_child(mark)
		mark.global_position = cell.pos + Vector3.UP * 0.03
		mark.rotation.x = PI
		ceiling_marks[cell] = mark
		if ceiling_marks.size() > CEILING_MARKS:
			var oldest: Grid.Cell = ceiling_marks.keys()[0]
			clear_mark(oldest)
	var mark := ceiling_marks[cell]
	var extent := Vector2.ONE * 1.25 * (0.6 + 1.05 * sqrt(loss))
	mark.size = Vector3(extent.x, 0.08, extent.y)
	mark.modulate.a = smoothstep(0.0, 0.6, loss)

func clear_mark(cell: Grid.Cell) -> void:
	if ceiling_marks.has(cell):
		ceiling_marks[cell].queue_free()
		ceiling_marks.erase(cell)

func _protected(cell: Grid.Cell, tile: Rect2) -> bool:
	var room := school.room(cell.room)
	if room.is_empty() or room.y0 != school.F2 or room.floor in [0, 3]:
		return true
	var bounds: Rect2 = room.rect
	# По периметру и поперёк середины комнаты остаётся непрерывная опора.
	var cut := Rect2(tile.get_center() - Vector2.ONE * HOLE_SIZE * 0.5, Vector2.ONE * HOLE_SIZE)
	if not bounds.encloses(cut.grow(1.15)):
		return true
	var center := bounds.get_center()
	if absf(cut.get_center().y - center.y) < 1.15 + HOLE_SIZE * 0.5:
		return true
	var has_door := false
	for door in school.doors:
		var p: Vector3 = door.pos
		var entry := Vector2(p.x, p.z)
		if absf(p.y - room.y0) > 1.5 or not bounds.grow(0.35).has_point(entry):
			continue
		has_door = true
		var nearest := Geometry2D.get_closest_point_to_segment(cut.get_center(), entry, center)
		if nearest.distance_to(cut.get_center()) < 1.15 + HOLE_SIZE * 0.71:
			return true
	# Неизвестную геометрию выхода считаем защищённой.
	return not has_door
