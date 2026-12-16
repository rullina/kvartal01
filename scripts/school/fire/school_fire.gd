extends Node3D
## Мировые координаты, как у School. Здание строится один раз. Пока нет тепла, физика спит.
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
const PITCH := 1.25
const HatchOpening := preload("res://scripts/school/hatch.gd").OPENING
const PLUME_RADIUS := 1.7
const PLUME_HEAT := 70.0
const FLOOR_TYPES := [Grid.Kind.STONE, Grid.Kind.LINO, Grid.Kind.PARQUET, Grid.Kind.STONE, Grid.Kind.PARQUET]

@onready var school: School = get_parent()
var grid := Grid.new()
@onready var damage := preload("res://scripts/school/fire/fire_damage.gd").new(school)
@onready var exposure := preload("res://scripts/school/fire/exposure.gd").new(school, grid, _visible)
var fx := preload("res://scripts/school/fire/fire_fx.gd").new()
var surfaces: Dictionary[Grid.Cell, Node3D] = {}
var props: Dictionary[RigidBody3D, Grid.Cell] = {}
var bottles: Dictionary[StaticBody3D, Grid.Cell] = {}
var curtains: Dictionary[Grid.Cell, Dictionary] = {}
var drafts := {}
## Потолочная отделка по помещениям: {имя: Array[Grid.Cell]}. Нагрев идёт по тепловой струе.
var ceilings: Dictionary[String, Array] = {}
var debug := false
var labels: Array[Label3D] = []
var _blasts: Array[Vector4] = []

func _ready() -> void:
	add_child(fx)
	fx.setup(school)
	for room in school.rooms:
		_floor(room)
	for wall in school.walls:
		_wall(wall)
	for room in school.rooms:
		_ceiling(room)
	damage.on_hole = _drop_ceiling
	for item in school.props:
		var cell := _add(_top(item), Grid.Kind.WOOD)
		props[item] = cell
		surfaces[cell] = item
		item.tree_exiting.connect(_forget.bind(item, cell))
	for item: StaticBody3D in get_tree().get_nodes_in_group("school_fuel"):
		if item.get_parent() == school:
			var cell := _add(item.global_position, Grid.Kind.FUEL)
			bottles[item] = cell
			surfaces[cell] = item
	for window in school.windows:
		window.glass.shattered.connect(_draft.bind(window))
		if not window.get("curtains", []).is_empty():
			var cell := _add(window.pos - window.out * 0.4, Grid.Kind.CLOTH)
			curtains[cell] = window
	school.blasted.connect(_on_blast)
	Ballistics.hit_landed.connect(_on_hit)
	debug = OS.get_cmdline_user_args().has("--fire-debug")
	set_physics_process(debug)
	if OS.get_cmdline_user_args().has("--fire-demo"):
		var room := school.room("203")
		var center: Vector2 = room.rect.get_center()
		_on_blast(Vector3(center.x, room.y0 + 0.6, center.y), 0.6, 0)

func _add(p: Vector3, kind: Grid.Kind) -> Grid.Cell:
	var cell := grid.add(p, kind)
	cell.room = school.room_at(p)
	return cell

func _floor(room: Dictionary) -> void:
	var rect: Rect2 = room.rect
	var kind: Grid.Kind = FLOOR_TYPES[room.floor]
	if kind == Grid.Kind.STONE:
		return
	var count := Vector2i((rect.size / PITCH).ceil())
	var size := rect.size / Vector2(count)
	for x in count.x:
		for z in count.y:
			var p := rect.position + size * Vector2(x + 0.5, z + 0.5)
			var tile := _add(Vector3(p.x, room.y0 + 0.07, p.y), kind)
			damage.floor_tiles[tile] = Rect2(p - size * 0.5, size)

func _ceiling(room: Dictionary) -> void:
	# Отделка висит под фактической плитой. Там, где перекрытия нет (люк), её нет.
	var rect: Rect2 = room.rect
	var count := Vector2i((rect.size / PITCH).ceil())
	var size := rect.size / Vector2(count)
	var open := HatchOpening.grow(0.3)
	var list: Array[Grid.Cell] = []
	for x in count.x:
		for z in count.y:
			var p := rect.position + size * Vector2(x + 0.5, z + 0.5)
			if room.y1 == school.C2 and open.has_point(p):
				continue
			var cell := _add(Vector3(p.x, room.y1 - 0.06, p.y), Grid.Kind.CEILING)
			cell.room = room.name  # прямоугольники комнат местами накладываются
			list.append(cell)
	if not list.is_empty():
		ceilings[room.name] = list

func _drop_ceiling(rect: Rect2, y: float) -> void:
	# Над провалившимся участком плиты нижний потолок отсутствует вместе с огнём.
	for list: Array in ceilings.values():
		for i in range(list.size() - 1, -1, -1):
			var cell: Grid.Cell = list[i]
			if absf(cell.pos.y - y) < 0.2 and rect.grow(0.2).has_point(Vector2(cell.pos.x, cell.pos.z)):
				grid.remove(cell)
				damage.clear_mark(cell)
				list.remove_at(i)

func _lift() -> void:
	# Горячие газы идут вверх и на много метров выше слоя соседних ячеек.
	for source in grid.burning:
		if source.kind == Grid.Kind.CEILING or not ceilings.has(source.room):
			continue
		var power := source.intensity() * (0.5 if source.is_covering() else 1.0)
		for cell: Grid.Cell in ceilings[source.room]:
			if cell.fuel <= 0.0 or grid.burning.has(cell):
				continue
			var rise := cell.pos.y - source.pos.y
			var span := Vector2(cell.pos.x - source.pos.x, cell.pos.z - source.pos.z).length()
			if rise < 0.2 or span > PLUME_RADIUS:
				continue
			grid.heat(cell, PLUME_HEAT * power * (1.0 - span / PLUME_RADIUS) / (1.0 + 0.18 * rise * rise) * Grid.STEP)

func _wall(wall: SchoolWall) -> void:
	var cells: Array[Grid.Cell] = []
	var nx := ceili(wall.length / PITCH)
	var ny := ceili((wall.y1 - wall.y0) / PITCH)
	for x in nx:
		for y in ny:
			var u := wall.length * (x + 0.5) / nx
			var h := lerpf(wall.y0, wall.y1, (y + 0.5) / ny)
			var p := wall.to_global(Vector3(u, h, 0))
			if not wall.supports_point(p):
				continue
			for sign_z in [-1.0, 1.0]:
				var face := p + wall.global_basis.z * (wall.thick * 0.5 + 0.06) * float(sign_z)
				if school.room_at(face) == "":
					continue
				var cell := _add(face, Grid.Kind.FINISH)
				surfaces[cell] = wall
				cells.append(cell)
	wall.cells_changed.connect(_trim.bind(wall, cells))

func _trim(wall: SchoolWall, cells: Array[Grid.Cell]) -> void:
	for i in range(cells.size() - 1, -1, -1):
		var cell := cells[i]
		if not wall.supports_point(cell.pos):
			grid.remove(cell)
			surfaces.erase(cell)
			cells.remove_at(i)

func _forget(item: RigidBody3D, cell: Grid.Cell) -> void:
	props.erase(item)
	surfaces.erase(cell)
	grid.remove(cell)

func _top(item: RigidBody3D) -> Vector3:
	return item.to_global(Vector3.UP * (0.79 if item.mass > 8.0 else 0.5))

func _sync_props() -> void:
	for item in props:
		var cell := props[item]
		var pos := _top(item)
		if not pos.is_equal_approx(cell.pos):
			grid.move(cell, pos)
			cell.room = school.room_at(pos)

func _draft(_glass: Node, window: Dictionary) -> void:
	drafts[window.room] = (drafts.get(window.room, Vector3.ZERO) as Vector3) - window.out * 0.65

func _on_blast(pos: Vector3, radius: float, _removed: int) -> void:
	if _blasts.size() < 16 and not grid.nearby(pos, radius + 1.8).is_empty():
		_blasts.append(Vector4(pos.x, pos.y, pos.z, radius))
		set_physics_process(true)

func _on_hit(info: Dictionary) -> void:
	var item := info.get("collider") as StaticBody3D
	if item and bottles.has(item):
		grid.heat(bottles[item], 250.0)
		set_physics_process(true)

func _visible(from: Vector3, to: Vector3, omit: Array[RID] = []) -> bool:
	if from.is_equal_approx(to):
		return true
	var query := PhysicsRayQueryParameters3D.create(from, to, 1, omit)
	return get_world_3d().direct_space_state.intersect_ray(query).is_empty()

func _clear(a: Grid.Cell, b: Grid.Cell) -> bool:
	# Помещения School выпуклые. Мебель внутри не перекрывает конвекцию.
	if not a.room.is_empty() and a.room == b.room:
		return true
	var omit: Array[RID] = []
	for cell in [a, b]:
		var body := surfaces.get(cell) as CollisionObject3D
		if body:
			omit.append(body.get_rid())
	return _visible(a.pos, b.pos, omit)

func _physics_process(dt: float) -> void:
	damage.flush_wall()
	grid.advance(dt, _step)

func _step() -> void:
	if debug or not _blasts.is_empty() or not grid.burning.is_empty() or not grid.warm.is_empty():
		_sync_props()
	exposure.follow_bodies()
	for event in _blasts:
		var pos := Vector3(event.x, event.y, event.z)
		var reach := event.w + 1.8
		for cell in grid.nearby(pos, reach):
			var body := surfaces.get(cell) as CollisionObject3D
			var omit: Array[RID] = []
			if body:
				omit.append(body.get_rid())
			if _visible(pos, cell.pos, omit):
				grid.heat(cell, (650.0 + 150.0 * event.w) * (1.0 - pos.distance_to(cell.pos) / reach))
	_blasts.clear()
	for cell in grid.burning:
		cell.draft = drafts.get(cell.room, Vector3.ZERO)
	_lift()
	var previous := grid.burning.keys()
	grid.tick(_clear)
	for cell: Grid.Cell in previous:
		var surface := surfaces.get(cell) as Node3D
		if cell.kind == Grid.Kind.FUEL and surface:
			bottles.erase(surface)
			surfaces.erase(cell)
			surface.queue_free()
		damage.apply(cell, surface, curtains.get(cell, {}))
	fx.update(grid, drafts)
	exposure.update(fx.smoke)
	if debug:
		_debug_cells()
	elif grid.warm.is_empty() and grid.burning.is_empty() and fx.smoke.is_empty() and not damage.pending():
		set_physics_process(false)

func _debug_cells() -> void:
	var camera := get_viewport().get_camera_3d()
	if not camera:
		return
	var close := grid.nearby(camera.global_position, 6.0)
	close.sort_custom(func(a, b): return a.temperature > b.temperature)
	for i in mini(close.size(), 32):
		if i == labels.size():
			var label := Label3D.new()
			label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
			label.font_size = 24
			label.pixel_size = 0.002
			add_child(label)
			labels.append(label)
		var cell := close[i]
		var label := labels[i]
		label.show()
		label.global_position = cell.pos + Vector3.UP * 0.1
		label.modulate = Color.ORANGE_RED if grid.burning.has(cell) else Color.WHITE
		label.text = "%d°C · %d%%" % [cell.temperature, cell.fraction() * 100]
	for i in range(close.size(), labels.size()):
		labels[i].hide()
