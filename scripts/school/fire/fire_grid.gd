extends RefCounted
## Разреженная сетка центров горючих поверхностей. Время в секундах, длина в метрах.
## Температуры и скорости условные, подобраны для игрового времени.
const STEP := 0.2
const AMBIENT := 20.0
const REACH := 1.8
const MAX_BURNING := 40
## Потолочная отделка горит сверху и не вытесняет пол и мебель из общего лимита.
const MAX_CEILING := 14
const MAX_WARM := 448

enum Kind { WOOD, LINO, FINISH, CLOTH, FUEL, STONE, PARQUET, CEILING }

class MaterialData:
	var flammability: float
	var ignition: float
	var capacity: float
	var rate: float

	func _init(f: float, temp: float, fuel: float, burn_rate: float) -> void:
		flammability = f
		ignition = temp
		capacity = fuel
		rate = burn_rate

var materials := {
	Kind.WOOD: MaterialData.new(0.95, 285, 16, 1.0),
	Kind.LINO: MaterialData.new(0.82, 320, 13.5, 0.42),
	Kind.FINISH: MaterialData.new(0.8, 345, 8, 0.8),
	Kind.CLOTH: MaterialData.new(1.2, 215, 8, 1.3),
	Kind.FUEL: MaterialData.new(1.4, 155, 14, 1.7),
	Kind.STONE: MaterialData.new(0.0, INF, 0, 0.0),
	Kind.PARQUET: MaterialData.new(0.88, 300, 16, 0.48),
	Kind.CEILING: MaterialData.new(0.9, 305, 10, 1.0),
}

class Cell:
	var pos: Vector3
	var kind: Kind
	var material: MaterialData
	var temperature := AMBIENT
	var fuel: float
	var room := ""
	var draft := Vector3.ZERO
	var heat := 0.0

	func is_covering() -> bool:
		return kind == Kind.LINO or kind == Kind.PARQUET

	func is_ceiling() -> bool:
		return kind == Kind.CEILING

	func fraction() -> float:
		return fuel / material.capacity if material.capacity > 0.0 else 0.0

	func intensity() -> float:
		return material.rate * minf(1.0, fuel / maxf(material.rate * 1.6, 0.01))

var burning: Dictionary[Cell, bool] = {}
var warm: Dictionary[Cell, bool] = {}
var _buckets: Dictionary[Vector3i, Array] = {}
var _elapsed := 0.0

func _key(p: Vector3) -> Vector3i:
	return Vector3i((p / REACH).floor())

func add(p: Vector3, kind: Kind) -> Cell:
	var cell := Cell.new()
	cell.kind = kind
	cell.material = materials[kind]
	cell.fuel = cell.material.capacity
	cell.pos = p
	_buckets.get_or_add(_key(p), []).append(cell)
	return cell

func _unlink(cell: Cell) -> void:
	var key := _key(cell.pos)
	var bucket := _buckets[key]
	bucket.erase(cell)
	if bucket.is_empty():
		_buckets.erase(key)

func move(cell: Cell, p: Vector3) -> void:
	if _key(cell.pos) != _key(p):
		_unlink(cell)
		_buckets.get_or_add(_key(p), []).append(cell)
	cell.pos = p

func remove(cell: Cell) -> void:
	_unlink(cell)
	warm.erase(cell)
	burning.erase(cell)
	cell.fuel = 0.0

func nearby(p: Vector3, radius := REACH) -> Array[Cell]:
	var result: Array[Cell] = []
	var lo := _key(p - Vector3.ONE * radius)
	var hi := _key(p + Vector3.ONE * radius)
	for x in range(lo.x, hi.x + 1):
		for y in range(lo.y, hi.y + 1):
			for z in range(lo.z, hi.z + 1):
				var key := Vector3i(x, y, z)
				if not _buckets.has(key):
					continue
				for cell: Cell in _buckets[key]:
					if p.distance_squared_to(cell.pos) <= radius * radius:
						result.append(cell)
	return result

func heat(cell: Cell, degrees: float) -> void:
	if degrees <= 0.0 or cell.fuel <= 0.0 or burning.has(cell):
		return
	if warm.size() + burning.size() >= MAX_WARM and not warm.has(cell):
		return
	warm[cell] = true
	cell.heat += degrees * cell.material.flammability

func _radiate(source: Cell, clear_path: Callable) -> void:
	for cell in nearby(source.pos):
		if cell.fuel <= 0.0 or burning.has(cell):
			continue
		var offset := cell.pos - source.pos
		var direction := offset.normalized()
		var flux := 170.0 * source.intensity() / (1.0 + offset.length_squared())
		flux *= 1.0 + 0.65 * direction.y
		flux *= 1.0 + 0.48 * direction.dot(source.draft.limit_length())
		if clear_path.is_valid() and not clear_path.call(source, cell):
			continue
		heat(cell, flux * STEP)

## Сначала все источники вносят тепло, затем разом меняются состояния.
## Вновь загоревшиеся ячейки передают тепло лишь на следующем шаге.
func tick(clear_path := Callable()) -> void:
	for source: Cell in burning.keys():
		_radiate(source, clear_path)
		source.fuel = maxf(0.0, source.fuel - source.material.rate * STEP)
		source.temperature = lerpf(source.temperature, 780.0, 0.32)
		if source.fuel <= 0.0:
			burning.erase(source)
			warm[source] = true
	var overhead := 0
	for cell: Cell in burning:
		overhead += 1 if cell.is_ceiling() else 0
	for cell: Cell in warm.keys():
		cell.temperature = minf(950.0, lerpf(cell.temperature, AMBIENT, 0.12 * STEP) + cell.heat)
		cell.heat = 0.0
		var room_left := overhead < MAX_CEILING if cell.is_ceiling() else burning.size() - overhead < MAX_BURNING
		if cell.fuel > 0.0 and cell.temperature >= cell.material.ignition and room_left:
			burning[cell] = true
			overhead += 1 if cell.is_ceiling() else 0
			warm.erase(cell)
		elif cell.temperature < AMBIENT + 0.5:
			cell.temperature = AMBIENT
			warm.erase(cell)

func advance(delta: float, step: Callable) -> void:
	# Длинный кадр не должен запустить десятки шагов подряд.
	_elapsed = minf(_elapsed + delta, STEP * 2.0)
	while _elapsed + 0.000001 >= STEP:
		_elapsed -= STEP
		step.call()
