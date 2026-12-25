class_name SchoolWall
extends Node3D
## Разрушаемая стена: прямоугольник, нарезанный на ячейки ~0.5 м по линиям проёмов.
## Видимые ячейки — MultiMesh, коллизия — боксы, склеенные из рядов ячеек.
## blast() выбивает ячейки в радиусе, оставшиеся без опоры куски падают целиком (RigidBody, Jolt).

signal cells_changed

const CELL := 0.5
const CHUNK_CELLS := 24
const CHUNK_SPAN := 5  # не оставлять длинную полосу из 24 ячеек одной балкой
const NEIGHBOURS := [Vector2i.LEFT, Vector2i.RIGHT, Vector2i.UP, Vector2i.DOWN]
var length := 1.0
var y0 := 0.0
var y1 := 3.0
var thick := 0.2
var outward := Vector3.ZERO   # мировая нормаль наружу (для фасада); ZERO — внутренняя перегородка
var exterior := false
var holes: Array[Rect2] = []  # проёмы в координатах (u вдоль стены, y мировой)

var us: PackedFloat32Array
var vs: PackedFloat32Array
var nu := 0
var nv := 0
var alive: PackedByteArray      # 0 — нет (проём или выбито), 1 — есть
var cut: PackedByteArray        # 1 — рядом пробоина
var hp: PackedFloat32Array      # прочность ячеек от пуль (1 — целая)
var soot := PackedFloat32Array()
var mmi: MultiMeshInstance3D
var body: StaticBody3D
var school: Node

static func make(p0: Vector2, p1: Vector2, ya: float, yb: float, t: float, openings: Array, ext_dir := Vector3.ZERO) -> SchoolWall:
	var w := SchoolWall.new()
	var d := p1 - p0
	w.length = d.length()
	w.y0 = ya; w.y1 = yb; w.thick = t
	var dir := Vector3(d.x, 0, d.y) / w.length
	var z := dir.cross(Vector3.UP)
	w.transform = Transform3D(Basis(dir, Vector3.UP, z), Vector3(p0.x, 0, p0.y))
	w.exterior = ext_dir != Vector3.ZERO
	w.outward = ext_dir if w.exterior else z
	for o in openings: w.holes.append(o)
	return w

func _ready() -> void:
	_grid()
	soot.resize(nu * nv)
	mmi = MultiMeshInstance3D.new()
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.use_custom_data = true
	var bm := BoxMesh.new()
	mm.mesh = bm
	mm.instance_count = nu * nv
	mmi.multimesh = mm
	mmi.material_override = school.wall_mat if school else null
	add_child(mmi)
	body = StaticBody3D.new()
	body.set_script(preload("res://scripts/school/wall_hits.gd"))
	body.collision_layer = 1
	body.collision_mask = 0
	body.set_meta("school_wall", self)
	add_child(body)
	_refresh(true)

func _grid() -> void:
	us = _breaks(0.0, length, true)
	vs = _breaks(y0, y1, false)
	nu = us.size() - 1; nv = vs.size() - 1
	alive.resize(nu * nv); cut.resize(nu * nv); hp.resize(nu * nv); hp.fill(1.0)
	for j in nv:
		for i in nu:
			var c := Vector2((us[i] + us[i + 1]) * 0.5, (vs[j] + vs[j + 1]) * 0.5)
			var a := 1
			for h in holes:
				if h.has_point(c): a = 0
			alive[j * nu + i] = a
			cut[j * nu + i] = 0

func _breaks(a: float, b: float, horiz: bool) -> PackedFloat32Array:
	var pts: Array[float] = [a, b]
	for h in holes:
		var lo := h.position.x if horiz else h.position.y
		var hi := h.end.x if horiz else h.end.y
		if lo > a + 0.01 and lo < b - 0.01: pts.append(lo)
		if hi > a + 0.01 and hi < b - 0.01: pts.append(hi)
	pts.sort()
	var out := PackedFloat32Array()
	for k in pts.size() - 1:
		var s := pts[k]; var e := pts[k + 1]
		if e - s < 0.02: continue
		var n := maxi(1, ceili((e - s) / CELL - 0.15))
		for m in n: out.append(s + (e - s) * m / n)
	out.append(b)
	return out

func _cell_xf(i: int, j: int) -> Transform3D:
	var c := Vector3((us[i] + us[i + 1]) * 0.5, (vs[j] + vs[j + 1]) * 0.5, 0)
	var s := Vector3(us[i + 1] - us[i], vs[j + 1] - vs[j], thick)
	return Transform3D(Basis.from_scale(s), c)

func _refresh(all: bool) -> void:
	var mm := mmi.multimesh
	var cd := Color(outward.x, 1.0 if exterior else 0.0, outward.z, 0.0)
	for j in nv:
		for i in nu:
			var k := j * nu + i
			if alive[k] == 1:
				mm.set_instance_transform(k, _cell_xf(i, j))
			else:
				mm.set_instance_transform(k, Transform3D(Basis.from_scale(Vector3.ZERO), Vector3.ZERO))
			cd.a = float(cut[k]) + soot[k] * 0.4
			mm.set_instance_custom_data(k, cd)
	_rebuild_collision()
	if not all: cells_changed.emit()

## Проверка подвеса настенных предметов. Точка проецируется на плоскость
## выбранной стены, поэтому предмет может выступать за слой штукатурки.
func supports_point(world_point: Vector3) -> bool:
	var p := to_local(world_point)
	var i := us.bsearch(p.x, false) - 1
	var j := vs.bsearch(p.y, false) - 1
	return i >= 0 and j >= 0 and i < nu and j < nv and alive[j * nu + i] != 0

## Склейка живых ячеек в прямоугольники: ряды → прогоны → объединение по вертикали.
func _rebuild_collision() -> void:
	_clear_decals()
	# Не оставляем фантомные коллайдеры до конца кадра. Несколько изменений
	# одной стены подряд переиспользуют уже созданные формы.
	var shapes: Array[CollisionShape3D] = []
	for c in body.get_children():
		if c is CollisionShape3D and not c.is_queued_for_deletion():
			shapes.append(c)
	var open := {}   # "i0,i1" -> [j0, j1]
	var rects: Array = []
	for j in nv:
		var runs := {}
		var i := 0
		while i < nu:
			if alive[j * nu + i] == 1:
				var s := i
				while i < nu and alive[j * nu + i] == 1: i += 1
				runs["%d,%d" % [s, i]] = true
			else: i += 1
		for key in open.keys():
			if not runs.has(key):
				rects.append([key, open[key][0], open[key][1]]); open.erase(key)
		for key in runs:
			if open.has(key): open[key][1] = j + 1
			else: open[key] = [j, j + 1]
	for key in open: rects.append([key, open[key][0], open[key][1]])
	for r in rects:
		var ii: PackedStringArray = (r[0] as String).split(",")
		var i0 := int(ii[0]); var i1 := int(ii[1])
		var u0 := us[i0]; var u1 := us[i1]; var v0 := vs[r[1]]; var v1 := vs[r[2]]
		var cs: CollisionShape3D
		if shapes.is_empty():
			cs = CollisionShape3D.new()
			cs.shape = BoxShape3D.new()
		else:
			cs = shapes.pop_back()
		(cs.shape as BoxShape3D).size = Vector3(u1 - u0, v1 - v0, thick)
		cs.position = Vector3((u0 + u1) * 0.5, (v0 + v1) * 0.5, 0)
		if not cs.get_parent(): body.add_child(cs)
	for cs in shapes:
		cs.disabled = true
		cs.queue_free()

func world_aabb() -> AABB:
	var a := AABB(Vector3(0, y0, -thick * 0.5), Vector3(length, y1 - y0, thick))
	return global_transform * a

## Взрыв: p — мировая точка, r — радиус выбивания (м). Возвращает число выбитых ячеек.
func blast(p: Vector3, r: float, power: float) -> int:
	var l := to_local(p)
	var dz: float = abs(l.z)
	if dz > r + thick: return 0
	var rr := sqrt(max(r * r - dz * dz, 0.04))
	var removed: Array[Vector2i] = []
	for j in nv:
		for i in nu:
			var k := j * nu + i
			if alive[k] == 0: continue
			var c := Vector2((us[i] + us[i + 1]) * 0.5, (vs[j] + vs[j + 1]) * 0.5)
			var d := c.distance_to(Vector2(l.x, l.y))
			if d < rr * (0.8 + 0.35 * randf()):
				alive[k] = 0; removed.append(Vector2i(i, j))
	if removed.is_empty(): return 0
	for c in removed:
		for o in NEIGHBOURS:
			var q: Vector2i = c + o
			if q.x >= 0 and q.x < nu and q.y >= 0 and q.y < nv: cut[q.y * nu + q.x] = 1
		if school and randf() < 0.55:
			school.spawn_debris(_cell_world(c.x, c.y), _cell_size(c.x, c.y) * randf_range(0.45, 0.85), p, power, exterior)
	_drop_unsupported(p, power)
	_refresh(false)
	return removed.size()

## Урон за одно попадание в долях ячейки (наружная кирпичная стена крепче перегородки).
const BULLET := {"gunship": 0.34, "mg": 0.2, "heli": 0.16, "rifle": 0.12, "police": 0.04}

## Попадание пули: ячейка под точкой теряет прочность, разрушенная — вылетает обломком.
func bullet(info: Dictionary) -> void:
	var l := to_local(info.position)
	var i := us.bsearch(l.x) - 1; var j := vs.bsearch(l.y) - 1
	if i < 0 or i >= nu or j < 0 or j >= nv: return
	var k := j * nu + i
	if alive[k] == 0: return
	var dmg: float = BULLET.get(info.get("source", ""), 0.08) * (1.0 if exterior else 2.0)
	hp[k] -= dmg
	if hp[k] > 0.0: return
	alive[k] = 0
	for o in NEIGHBOURS:
		var q: Vector2i = Vector2i(i, j) + o
		if q.x >= 0 and q.x < nu and q.y >= 0 and q.y < nv: cut[q.y * nu + q.x] = 1
	var v: Vector3 = info.get("velocity", Vector3.ZERO)
	if school:
		school.spawn_debris(_cell_world(i, j), _cell_size(i, j) * 0.7, _cell_world(i, j) - v.normalized(), 3.0, exterior)
		school._dust(_cell_world(i, j), 0.4)
	_drop_unsupported(_cell_world(i, j), 3.0)
	_refresh(false)

func _clear_decals() -> void:
	# дырки от пуль на выбитых ячейках убираем, чтобы не висели в воздухе
	for d in body.get_children():
		if d is Decal:
			var l := to_local((d as Decal).global_position)
			var i := us.bsearch(l.x) - 1; var j := vs.bsearch(l.y) - 1
			if i < 0 or i >= nu or j < 0 or j >= nv or alive[j * nu + i] == 0: d.queue_free()

func _cell_world(i: int, j: int) -> Vector3:
	return to_global(Vector3((us[i] + us[i + 1]) * 0.5, (vs[j] + vs[j + 1]) * 0.5, 0))

func _cell_size(i: int, j: int) -> Vector3:
	return Vector3(us[i + 1] - us[i], vs[j + 1] - vs[j], thick)

## Опора: низ, верх (перекрытие) и торцы стены держат. Всё, что не связано с опорой, падает куском.
func _drop_unsupported(p: Vector3, power: float) -> void:
	var seen := PackedByteArray(); seen.resize(nu * nv)
	var stack: Array[int] = []
	for j in nv:
		for i in nu:
			var k := j * nu + i
			if alive[k] == 1 and (j == 0 or j == nv - 1 or i == 0 or i == nu - 1):
				seen[k] = 1; stack.append(k)
	while not stack.is_empty():
		var k: int = stack.pop_back()
		var i := k % nu; var j := k / nu
		for q in [[i + 1, j], [i - 1, j], [i, j + 1], [i, j - 1]]:
			if q[0] < 0 or q[0] >= nu or q[1] < 0 or q[1] >= nv: continue
			var kk: int = q[1] * nu + q[0]
			if alive[kk] == 1 and seen[kk] == 0: seen[kk] = 1; stack.append(kk)
	# До этого все островки превращались в одно тело, в том числе куски по
	# разные стороны от двери. Выбираем только соседей по общей грани.
	for k in nu * nv:
		if not alive[k] or seen[k]: continue
		var island: Array[Vector2i] = [Vector2i(k % nu, k / nu)]
		alive[k] = 0
		var cursor := 0
		var lo := island[0]
		var hi := island[0]
		while cursor < island.size() and island.size() < CHUNK_CELLS:
			var c := island[cursor]
			cursor += 1
			for offset: Vector2i in NEIGHBOURS:
				var other := c + offset
				if other.x < 0 or other.x >= nu or other.y < 0 or other.y >= nv: continue
				var index := other.y * nu + other.x
				if not alive[index] or seen[index]: continue
				var next_lo := lo.min(other)
				var next_hi := hi.max(other)
				if next_hi.x - next_lo.x >= CHUNK_SPAN or next_hi.y - next_lo.y >= CHUNK_SPAN: continue
				lo = next_lo
				hi = next_hi
				alive[index] = 0
				island.append(other)
				if island.size() == CHUNK_CELLS: break
		if school: _release_island(island, p, power)

func _release_island(island: Array[Vector2i], p: Vector3, power: float) -> void:
	# Склеиваем смежные прямоугольники, сохраняя вогнутые края и проёмы.
	# Весь кусок получает одно тело. Лимит тел задаёт School._track().
	var pending := {}
	for c in island: pending[c] = true
	var boxes := []
	var area := 0.0
	for c in island:
		if not pending.has(c): continue
		var i := c.x + 1
		while pending.has(Vector2i(i, c.y)): i += 1
		var j := c.y
		while j < nv:
			var full := true
			for x in range(c.x, i):
				if not pending.has(Vector2i(x, j)):
					full = false
					break
			if not full: break
			for x in range(c.x, i): pending.erase(Vector2i(x, j))
			j += 1
		var center := Vector3((us[c.x] + us[i]) * 0.5, (vs[c.y] + vs[j]) * 0.5, 0.0)
		var size := Vector3(us[i] - us[c.x], vs[j] - vs[c.y], thick)
		area += size.x * size.y
		boxes.append([to_global(center), size])
	school.spawn_chunk(boxes, global_basis, p, power * 0.3, exterior)
	var chunk: RigidBody3D = school.debris.back()
	chunk.add_to_group("school_wall_chunk")
	chunk.continuous_cd = true
	chunk.angular_damp = 1.1
	chunk.linear_damp = 0.15
	# Крупные фрагменты остаются препятствиями для игрока. Отдельная
	# крошка остаётся на слое обломков и не цепляет капсулу при ходьбе.
	if area >= 0.45:
		chunk.collision_layer |= 1
		chunk.collision_mask |= 8
	var normal := global_basis.z.normalized()
	if normal.dot(chunk.global_position - p) < 0.0: normal = -normal
	var kick := clampf(power * 0.095, 0.0, 1.2)
	chunk.linear_velocity += normal * kick
	chunk.angular_velocity = Vector3.UP.cross(normal) * kick

## Сохраняем бит скола в целой части w и долю копоти в дробной.
func scorch(point: Vector3, loss: float) -> bool:
	var p := to_local(point)
	var broken := false
	for j in range(maxi(0, vs.bsearch(p.y - 0.74) - 1), mini(nv, vs.bsearch(p.y + 0.74))):
		for i in range(maxi(0, us.bsearch(p.x - 0.74) - 1), mini(nu, us.bsearch(p.x + 0.74))):
			var k := j * nu + i
			if alive[k] == 0:
				continue
			var d := _cell_world(i, j).distance_to(point - global_basis.z * p.z)
			var dose := loss * (1.0 - smoothstep(0.38, 0.8, d))
			soot[k] = minf(1.0, soot[k] + dose)
			mmi.multimesh.set_instance_custom_data(k, Color(outward.x, 1.0 if exterior else 0.0, outward.z, cut[k] + soot[k] * 0.4))
			hp[k] -= dose * (0.23 if exterior else 1.12)
			if hp[k] <= 0:
				alive[k] = 0
				broken = true
				if school:
					school.spawn_debris(_cell_world(i, j), _cell_size(i, j) * 0.64, point + Vector3.UP, 0.5, exterior)
				for delta in NEIGHBOURS:
					var q: Vector2i = Vector2i(i,j) + delta
					if q.x >= 0 and q.x < nu and q.y >= 0 and q.y < nv:
						cut[q.y * nu + q.x] = 1
	return broken

func drop_scorched(point: Vector3) -> void:
	_drop_unsupported(point, 0.6)
	_refresh(false)
