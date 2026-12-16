class_name SchoolNav
extends NavigationRegion3D
## Навигационная сетка интерьера школы. Запекается при постройке школы из статичной коллизии слоя 1
## (стены, перекрытия, пандусы лестниц, косяки, остекление). Подвижная мебель и створки дверей в запекание не попадают:
## RigidBody не статичны, а распахнутая створка стоит на слое-призраке (door_leaf.gd). Закрытые створки на время
## разбора геометрии тоже прячем: бойцы и Ярик открывают дверь на ходу (door_use.gd), маршрут идёт сквозь неё.
## Бойцы (actor.gd: use_nav) ходят по ней через NavigationAgent3D. Сетка статична: выбитые стены и обрушенные
## перекрытия в ней не отражены, актёр там доходит до цели по прямой от последней точки пути.

const CELL := 0.1              # мельче, чем у района (0,25): двери 0,9–1,0 м
const AGENT_RADIUS := 0.3
const AGENT_HEIGHT := 1.8
const AGENT_CLIMB := 0.4       # ступенька до 0,42 м (actor._step_up)
const BOUNDS := AABB(Vector3(-29.0, 0.0, -19.0), Vector3(52.0, 8.3, 34.0))

var bake_ms := 0
var rebakes := 0               # сколько раз сетку пересобрали после разрушений
var _root: Node3D
var _pending := false
var _baking := false
var map: RID                   # собственная карта школы: у района клетка 0,25 м, дверь на ней не пролезает

func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE and map.is_valid():
		NavigationServer3D.free_rid(map)
		map = RID()

## Запечь сетку из геометрии школы root (интерьер уже построен и стоит в дереве).
func bake_from(root: Node3D) -> void:
	_root = root
	var nm := _new_mesh()
	var t0 := Time.get_ticks_msec()
	var src := NavigationMeshSourceGeometryData3D.new()
	_parse(nm, src, root)
	NavigationServer3D.bake_from_source_geometry_data(nm, src)
	map = NavigationServer3D.map_create()
	NavigationServer3D.map_set_cell_size(map, CELL)
	NavigationServer3D.map_set_cell_height(map, CELL)
	NavigationServer3D.map_set_edge_connection_margin(map, 0.3)
	NavigationServer3D.map_set_active(map, true)
	set_navigation_map(map)
	navigation_mesh = nm
	NavigationServer3D.map_force_update(map)
	bake_ms = Time.get_ticks_msec() - t0
	print("[school_nav] полигонов %d, вершин %d, %d мс" % [nm.get_polygon_count(), nm.get_vertices().size(), bake_ms])

## Разбор геометрии синхронный, поэтому закрытые створки можно на мгновение убрать со слоя 1.
func _parse(nm: NavigationMesh, src: NavigationMeshSourceGeometryData3D, root: Node3D) -> void:
	var hidden: Array[SchoolDoorLeaf] = []
	for l in get_tree().get_nodes_in_group("school_door"):
		var leaf := l as SchoolDoorLeaf
		if leaf != null and not leaf.knocked and leaf.collision_layer == 1:
			leaf.collision_layer = SchoolDoorLeaf.GHOST_LAYER
			hidden.append(leaf)
	NavigationServer3D.parse_source_geometry_data(nm, src, root)
	for leaf in hidden: leaf.collision_layer = 1

static func _new_mesh() -> NavigationMesh:
	var nm := NavigationMesh.new()
	nm.agent_radius = AGENT_RADIUS
	nm.agent_height = AGENT_HEIGHT
	nm.agent_max_climb = AGENT_CLIMB
	nm.agent_max_slope = 50.0
	nm.cell_size = CELL
	nm.cell_height = CELL
	nm.region_min_size = 2.0
	nm.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nm.geometry_collision_mask = 1
	nm.filter_baking_aabb = BOUNDS
	return nm

## Взрыв или обрушение поменяли статичную коллизию: пересобрать сетку, когда всё утихнет (потом, в потоке).
## Пробоина в стене становится проходом, обвалившееся перекрытие и закрытая створка — преградой.
func request_rebake(delay := 1.0) -> void:
	if _root == null or not is_inside_tree(): return
	_pending = true
	if _baking: return
	await get_tree().create_timer(delay).timeout
	while _pending and is_inside_tree():
		_pending = false
		_baking = true
		var nm := _new_mesh()
		var src := NavigationMeshSourceGeometryData3D.new()
		_parse(nm, src, _root)
		NavigationServer3D.bake_from_source_geometry_data_async(nm, src, _on_rebaked.bind(nm))
		return

func _on_rebaked(nm: NavigationMesh) -> void:
	_baking = false
	if not is_inside_tree(): return
	navigation_mesh = nm
	rebakes += 1
	if _pending: request_rebake(0.2)

## Сервер навигации уже принял сетку (первые кадры после запекания пути пустые).
func is_synced() -> bool:
	return map.is_valid() and NavigationServer3D.map_get_iteration_id(map) > 1

## Ближайшая точка сетки (для проверок и подбора целей).
func snap(p: Vector3) -> Vector3:
	return NavigationServer3D.map_get_closest_point(map, p)

## Длина пути между точками по сетке; −1, если пути нет.
func path_length(a: Vector3, b: Vector3) -> float:
	var path := NavigationServer3D.map_get_path(map, a, b, true)
	if path.size() < 2: return -1.0
	var l := 0.0
	for i in path.size() - 1: l += path[i].distance_to(path[i + 1])
	return l
