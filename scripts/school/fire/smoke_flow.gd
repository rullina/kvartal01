extends RefCounted
## Обмен дымом через штатные внутренние проёмы. Глубина слоя в метрах от потолка.
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
const FLOW_SPEED := 8.0 # игровая скорость потока при перепаде в один метр

class Opening:
	var a: String
	var b: String
	var top: float
	var height: float
	var width: float
	var leaf: SchoolDoorLeaf

	func aperture() -> float:
		if not is_instance_valid(leaf) or leaf.knocked:
			return 1.0
		return sin(minf(absf(leaf.angle), PI * 0.5))

var _openings: Array[Opening] = []
var _rooms: Dictionary

func _init(school: School, rooms: Dictionary) -> void:
	_rooms = rooms
	for door in school.doors:
		if door.wall.exterior:
			continue
		var center: Vector3 = door.pos + Vector3.UP * door.height * 0.5
		var offset: Vector3 = door.basis.z * (door.wall.thick * 0.5 + 0.1)
		var link := Opening.new()
		link.a = school.room_at(center + offset)
		link.b = school.room_at(center - offset)
		if link.a == link.b or link.a.is_empty() or link.b.is_empty():
			continue
		link.top = door.pos.y + door.height
		link.height = door.height
		link.width = door.width
		link.leaf = door.get("leaf")
		_openings.append(link)

func _head(name: String, link: Opening, smoke: Dictionary) -> float:
	var base: float = _rooms[name].y1 - smoke.get(name, 0.0)
	return clampf(link.top - base, 0.0, link.height)

func exchange(smoke: Dictionary) -> void:
	# Считаем по одному снимку, чтобы за шаг дым не проходил цепочку комнат.
	var volumes := {}
	for link in _openings:
		if not smoke.has(link.a) and not smoke.has(link.b):
			continue
		var diff := _head(link.a, link, smoke) - _head(link.b, link, smoke)
		var volume := diff * sqrt(absf(diff)) * FLOW_SPEED * link.width * link.aperture() * Grid.STEP
		if is_zero_approx(volume):
			continue
		volumes[link.a] = volumes.get(link.a, 0.0) - volume
		volumes[link.b] = volumes.get(link.b, 0.0) + volume
	for name in volumes:
		var room: Dictionary = _rooms[name]
		var change: float = volumes[name] / (room.rect as Rect2).get_area()
		smoke[name] = clampf(smoke.get(name, 0.0) + change, 0.0, room.y1 - room.y0)
