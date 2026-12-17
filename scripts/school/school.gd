class_name School
extends Node3D
## Интерьер школы «Квартал 01» в мировых координатах kvartal-12 (север = −Z, восток = +X).
## Строится кодом в _ready(): наружные и внутренние стены (разрушаемые ячейки), перекрытия,
## полы, две лестницы, окна со стёклами и шторами, двери, мебель (furnish.gd), свет, люк.
##
## Публичное API:
##   blast(pos: Vector3, radius := 1.4, power := 10.0)  — взрыв (РПГ, граната): дыра в стенах, стёкла, мебель
##   apply_blast(pos, power)                              — то же для общего кода взрывов (группа destructible)
##   set_lights(level: float)                             — 0 темно, 0.3 дежурный свет (по умолчанию), 1 всё
##   room_at(p: Vector3) -> String                        — имя помещения в точке ("" — снаружи)
##   hatch: SchoolHatch                                   — люк с крыши: open(), close(), descend_path()
## Группы: school, destructible.

signal blasted(pos: Vector3, radius: float, cells: int)

const FurnishScript := preload("res://scripts/school/furnish.gd")
const GlassScript := preload("res://scripts/school/glass.gd")
const HatchScript := preload("res://scripts/school/hatch.gd")

const ET := 0.38          # толщина наружной стены
const PT := 0.16          # перегородки
const F1 := 0.6           # пол 1 этажа
const C1 := 4.05          # потолок 1 этажа
const F2 := 4.35          # пол 2 этажа
const C2 := 8.2           # потолок 2 этажа
const TOP := 8.45         # верх чердачного перекрытия
const WIN := Vector2(1.62, 1.94)
const DOOR_W := 1.2       # свободный проём внутренних дверей (было 1,0)
const DOOR_H := 2.3       # высота проёма (было 2,15)
const CZ := 6.0           # южная стена коридора 2 этажа (на 1 этаже 5.0): коридор 2 этажа шире на 1 м
const SILL_H := 0.95 # высота подоконника от чистого пола (стандарт укрытия 0,95–1,0 м; присед EYE=1,01 м)
const ROWS := [2.52, 6.27] # F1(0.60)+SILL_H(0.95)+WIN.y/2(0.97)=2.52; F2(4.35)+0.95+0.97=6.27
const HATCH := HatchScript.CENTER_XZ   # центр люка (x, z)

var wall_mat: ShaderMaterial
var props_mat: ShaderMaterial
var slab_mat: StandardMaterial3D
var glass_mat: StandardMaterial3D
var debris_mats: Array[StandardMaterial3D] = []
var lamp_mat: StandardMaterial3D
var hall_lamp_mat: StandardMaterial3D
var light_level := 0.0
var walls: Array[SchoolWall] = []
var corridor_lamps: Array[Node3D] = []   # светильники коридора 2 этажа (качаются/падают в забеге)
var curtain_mm := {}     # стиль → MultiMesh штор
var curtain_data := {}   # стиль → [[Transform3D, фаза]]
var windows: Array[Dictionary] = []    # {pos, basis, out, size, glass, room}
var doors: Array[Dictionary] = []      # {pos, basis, width, height, wall, leaf?}
var entry_leaves: Array = []            # полотна входных дверей (SchoolDoorLeaf, стекло), сначала закрыты
var door_leaves: Array = []             # створки внутренних дверей (SchoolDoorLeaf), по умолчанию распахнуты
var rooms: Array[Dictionary] = []      # {name, rect: Rect2 (x,z), y0, y1, floor, curtain}
var props: Array[RigidBody3D] = []     # подвижная мебель (заморожена до взрыва)
var debris: Array[Node3D] = []
var lights: Array[Light3D] = []
var hatch: Node3D
var nav: SchoolNav                     # навигационная сетка бойцов (school_nav.gd)
var kit: SchoolMeshKit                 # общий статичный меш деталей
var static_body: StaticBody3D          # коллизия перекрытий, лестниц и т.п.
var rng := RandomNumberGenerator.new()
var fire_floor := preload("res://scripts/school/fire/fire_floor.gd").new()

func _ready() -> void:
	add_to_group("school")
	add_to_group("destructible")
	rng.seed = 1105
	_materials()
	static_body = StaticBody3D.new(); static_body.name = "Static"; add_child(static_body)
	kit = SchoolMeshKit.new()
	_rooms()
	_exterior()
	_partitions()
	_slabs()
	_floors()
	_stairs()
	for w in walls: w.school = self; add_child(w)
	_windows()
	_door_frames()
	var f := FurnishScript.new()
	f.build(self)
	for w in windows:
		(w.glass as Node).shattered.connect(tear_curtains.bind(w))
	_hatch()
	_atmosphere()
	var mi := MeshInstance3D.new(); mi.name = "Details"
	mi.mesh = kit.commit(props_mat); add_child(mi)
	_markers()
	set_lights(0.3)
	var fire := preload("res://scripts/school/fire/school_fire.gd").new()
	fire.name = "Fire"
	add_child(fire)
	_navigation()
	_world_breaker.call_deferred()
	var cells := 0
	for w in walls: cells += w.nu * w.nv
	print("[school] стен %d, ячеек %d, окон %d, предметов %d, помещений %d" % [walls.size(), cells, windows.size(), props.size(), rooms.size()])

# ---------------------------------------------------------------- материалы
func _materials() -> void:
	wall_mat = ShaderMaterial.new(); wall_mat.shader = preload("res://scripts/school/wall.gdshader")
	props_mat = ShaderMaterial.new(); props_mat.shader = preload("res://scripts/school/props.gdshader")
	slab_mat = StandardMaterial3D.new(); slab_mat.albedo_color = Color(0.86, 0.86, 0.83); slab_mat.roughness = 0.95
	glass_mat = StandardMaterial3D.new()
	glass_mat.albedo_color = Color(0.55, 0.65, 0.7, 0.16)
	glass_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	glass_mat.roughness = 0.04; glass_mat.metallic = 0.2; glass_mat.metallic_specular = 0.9
	glass_mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	for c in [Color(0.84, 0.83, 0.78), Color(0.55, 0.31, 0.24), Color(0.6, 0.6, 0.58)]:
		var m := StandardMaterial3D.new(); m.albedo_color = c; m.roughness = 0.95
		debris_mats.append(m)
	lamp_mat = StandardMaterial3D.new(); lamp_mat.albedo_color = Color(0.95, 0.97, 1.0)
	lamp_mat.emission_enabled = true; lamp_mat.emission = Color(0.85, 0.92, 1.0); lamp_mat.emission_energy_multiplier = 0.0
	hall_lamp_mat = lamp_mat.duplicate()

func floor_mat(kind: int, c1: Color, c2 := Color(0.3, 0.27, 0.24)) -> ShaderMaterial:
	var m := ShaderMaterial.new(); m.shader = preload("res://scripts/school/floor.gdshader")
	m.set_shader_parameter("kind", kind); m.set_shader_parameter("c1", c1); m.set_shader_parameter("c2", c2)
	return m

# ---------------------------------------------------------------- помещения
func _room(name: String, x0: float, z0: float, x1: float, z1: float, y0: float, y1: float, fk: int, curtain := "") -> void:
	rooms.append({"name": name, "rect": Rect2(x0, z0, x1 - x0, z1 - z0), "y0": y0, "y1": y1, "floor": fk, "curtain": curtain})

func _rooms() -> void:
	# 1 этаж
	_room("Коридор 1 этажа", -27.62, 2.0, 11.0, 5.0, F1, C1, 0, "heavy")
	_room("Коридор у столовой", -21.0, -5.5, -18.38, 2.0, F1, C1, 0)
	_room("Чёрная лестница", -27.62, -10.62, -18.38, -5.5, F1, C2, 0)
	_room("Столовая", -27.62, -5.5, -21.0, 2.0, F1, C1, 3, "tulle")
	_room("101 Начальные классы", -27.62, 5.0, -18.25, 13.62, F1, C1, 1, "tulle")
	_room("102 Математика", -18.25, 5.0, -7.7, 13.62, F1, C1, 1, "tulle")
	_room("103 Русский язык", -7.7, 5.0, 2.9, 13.62, F1, C1, 1, "tulle")
	_room("Туалет", 2.9, 5.0, 5.7, 13.62, F1, C1, 3)
	_room("Главная лестница", 5.7, 5.0, 11.0, 13.62, F1, C2, 0)
	_room("Вестибюль", 11.0, 2.0, 16.5, 13.62, F1, C1, 0)
	_room("Фойе и гардероб", 16.5, 2.0, 21.62, 13.62, F1, C1, 0)
	_room("Раздевалка мальчиков", 6.93, -4.42, 10.0, -1.4, F1, 5.4, 3)
	_room("Раздевалка девочек", 6.93, -1.4, 10.0, 2.0, F1, 5.4, 3)
	_room("Проход к спортзалу", 10.0, -4.42, 13.0, 2.0, F1, 5.4, 0)
	_room("Спортзал", 13.38, -17.62, 22.09, 1.85, F1, C2, 2)
	# 2 этаж
	_room("Коридор 2 этажа", -27.62, 2.0, 21.62, CZ, F2, C2, 0, "heavy")
	_room("Коридор у библиотеки", -21.0, -5.5, -18.38, 2.0, F2, C2, 0)
	_room("Библиотека", -27.62, -5.5, -21.0, 2.0, F2, C2, 4, "tulle")
	_room("201 Химия", -27.62, CZ, -18.25, 13.62, F2, C2, 1, "tulle")
	_room("202 Физика", -18.25, CZ, -7.7, 13.62, F2, C2, 1, "tulle")
	_room("203 Патриотическое воспитание", -7.7, CZ, 2.9, 13.62, F2, C2, 1, "tulle")
	_room("Учительская", 2.9, CZ, 5.7, 13.62, F2, C2, 4, "tulle")
	_room("204 Информатика", 11.0, CZ, 21.62, 13.62, F2, C2, 4, "tulle")

func room_at(p: Vector3) -> String:
	for r in rooms:
		if (r.rect as Rect2).has_point(Vector2(p.x, p.z)) and p.y >= r.y0 - 0.3 and p.y < r.y1:
			return r.name
	return ""

func room(name: String) -> Dictionary:
	for r in rooms:
		if (r.name as String).begins_with(name): return r
	return {}

# ---------------------------------------------------------------- стены
func _u(a: Vector2, b: Vector2, c: float) -> float:
	if abs(b.x - a.x) > abs(b.y - a.y): return (c - a.x) * sign(b.x - a.x)
	return (c - a.y) * sign(b.y - a.y)

## Наружная стена. wins: координаты окон вдоль оси (float или [coord, [rows]]), doors: [coord, width, y0, y1].
func _ext(a: Vector2, b: Vector2, outv: Vector3, wins: Array, rows: Array, door_list: Array = [], h := 8.5, win_size := WIN) -> void:
	var holes: Array = []
	for w in wins:
		var c: float = w if (w is float or w is int) else w[0]
		var rr: Array = rows if (w is float or w is int) else w[1]
		for y in rr:
			holes.append(Rect2(_u(a, b, c) - win_size.x * 0.5, y - win_size.y * 0.5, win_size.x, win_size.y))
	for d in door_list:
		holes.append(Rect2(_u(a, b, d[0]) - d[1] * 0.5, d[2], d[1], d[3] - d[2]))
	var w := SchoolWall.make(a, b, 0.0, h, ET, holes, outv)
	w.name = "Ext%d" % walls.size()
	walls.append(w)

## Перегородка (или толстая внутренняя стена). doors: [coord, width, y0, y1].
func _part(a: Vector2, b: Vector2, y0: float, y1: float, door_list: Array = [], t := PT) -> void:
	var holes: Array = []
	for d in door_list:
		holes.append(Rect2(_u(a, b, d[0]) - d[1] * 0.5, d[2], d[1], d[3] - d[2]))
	var w := SchoolWall.make(a, b, y0, y1, t, holes)
	w.name = "Wall%d" % walls.size()
	walls.append(w)

func _exterior() -> void:
	var south: Array = []
	for i in 18:
		if i != 15: south.append(14.95 + (i - 15) * 2.64)
	# юг главного крыла, вход «БЛОК А» на x=15
	_ext(Vector2(-28, 13.81), Vector2(22, 13.81), Vector3(0, 0, 1), south, ROWS, [[15.0, 2.1, F1, 3.3]])
	# запад: западное крыло + торец главного
	_ext(Vector2(-27.81, -11), Vector2(-27.81, 14), Vector3(-1, 0, 0), [-8.79, -5.93, -3.06, -0.19, 4.08, 6.69, 9.31, 11.92], ROWS)
	# север западного крыла: задняя дверь x=−23 (к стадиону)
	_ext(Vector2(-27.62, -10.81), Vector2(-18.0, -10.81), Vector3(0, 0, -1), [-20.18, -25.82, [-23.0, [ROWS[1]]]], ROWS, [[-23.0, 1.3, F1, F1 + DOOR_H]])
	# восток западного крыла (двор), пожарная лестница снаружи на z=−4.5
	_ext(Vector2(-18.19, -10.62), Vector2(-18.19, 2.38), Vector3(1, 0, 0), [-8.79, -5.93, -3.06, -0.19], ROWS)
	# север главного крыла во двор
	_ext(Vector2(-18.0, 2.19), Vector2(6.55, 2.19), Vector3(0, 0, -1), [3.73, 1.04, -1.65, -4.35, -7.04, -9.73, -12.42, -15.11], ROWS)
	# переход к спортзалу (одноэтажный, h=6)
	_ext(Vector2(6.74, -4.8), Vector2(6.74, 2.0), Vector3(-1, 0, 0), [-2.71, -0.09], [3.8], [], 6.0)
	_ext(Vector2(6.93, -4.61), Vector2(13.0, -4.61), Vector3(0, 0, -1), [8.56, 11.04], [3.8], [], 6.0)
	# спортзал
	_ext(Vector2(13.19, -18.0), Vector2(13.19, -4.8), Vector3(-1, 0, 0), [-15.9, -13.27, -10.64, -8.0], ROWS, [], 8.52)
	_ext(Vector2(13.0, -17.81), Vector2(22.47, -17.81), Vector3(0, 0, -1), [15.07, 17.72, 20.37], ROWS, [], 8.52)
	_ext(Vector2(22.28, -17.62), Vector2(22.28, 2.0), Vector3(1, 0, 0), [-15.9, -13.27, -10.64, -8.0, -5.36, -2.73, -0.09], ROWS, [], 8.52)
	# восток главного крыла (фойе)
	_ext(Vector2(21.81, 2.0), Vector2(21.81, 14.0), Vector3(1, 0, 0), [4.08, 6.69, 9.31, 11.92], ROWS)

func _partitions() -> void:
	# Двери 1,2×2,3 м (около двух диаметров капсулы игрока): в бою и в бегущей толпе не застревают.
	# Узкие 0,9 м только у подсобок (туалет).
	var D1 := func(c: float, w := DOOR_W, h := DOOR_H) -> Array: return [c, w, F1, F1 + h]
	var D2 := func(c: float, w := DOOR_W, h := DOOR_H) -> Array: return [c, w, F2, F2 + h]
	# толстые внутренние стены между крыльями (на оба этажа)
	_part(Vector2(-27.62, 2.0), Vector2(-21.0, 2.0), F1, C2, [D1.call(-24.6, 1.6, 2.3), D2.call(-24.6)], 0.25)
	_part(Vector2(6.55, 2.0), Vector2(13.0, 2.0), F1, C2, [[11.55, 2.1, F1, F1 + 2.6]], 0.25)
	_part(Vector2(13.0, 2.0), Vector2(22.47, 2.0), F1, C2, [], 0.3)
	_part(Vector2(13.19, -4.8), Vector2(13.19, 2.0), F1, C2, [[-1.5, 1.8, F1, F1 + 2.5]], 0.38)
	# коридорная стена z=5
	_part(Vector2(-27.62, 5.0), Vector2(5.7, 5.0), F1, C1, [D1.call(-19.6), D1.call(-9.1), D1.call(1.5), D1.call(4.3, 0.9)])
	_part(Vector2(-27.62, CZ), Vector2(5.7, CZ), F2, C2, [D2.call(-19.6), D2.call(-9.1), D2.call(1.5), D2.call(4.3, 0.9)])
	_part(Vector2(11.0, CZ), Vector2(21.62, CZ), F2, C2, [D2.call(12.4)])
	# между кабинетами (оба этажа)
	for x in [-18.25, -7.7, 2.9, 5.7]:
		_part(Vector2(x, 5.0), Vector2(x, 13.62), F1, C1)
		_part(Vector2(x, CZ), Vector2(x, 13.62), F2, C2)
	# лестница / вестибюль (1 эт.: широкий проход), лестница / 204 (2 эт.)
	_part(Vector2(11.0, 5.0), Vector2(11.0, 13.62), F1, C1, [[7.0, 3.4, F1, 3.4]])
	_part(Vector2(11.0, CZ), Vector2(11.0, 13.62), F2, C2)
	# вестибюль / фойе: широкая арка
	_part(Vector2(16.5, 2.0), Vector2(16.5, 13.62), F1, C1, [[7.6, 7.0, F1, 3.4]])
	# западное крыло: столовая/библиотека и чёрная лестница
	_part(Vector2(-21.0, -5.5), Vector2(-21.0, 1.88), F1, C1)
	_part(Vector2(-21.0, -5.5), Vector2(-21.0, 1.88), F2, C2, [D2.call(-3.6)])
	_part(Vector2(-27.62, -5.5), Vector2(-21.0, -5.5), F1, C1)
	_part(Vector2(-27.62, -5.5), Vector2(-21.0, -5.5), F2, C2)
	# раздевалки в переходе
	_part(Vector2(10.0, -4.42), Vector2(10.0, 1.88), F1, 5.4, [D1.call(-3.2), D1.call(0.3)])
	_part(Vector2(6.93, -1.4), Vector2(10.0, -1.4), F1, 5.4)

# ---------------------------------------------------------------- перекрытия
func _rect_minus(r: Rect2, holes: Array) -> Array:
	var out: Array = [r]
	for h in holes:
		var nxt: Array = []
		for q: Rect2 in out:
			if not q.intersects(h): nxt.append(q); continue
			var i := q.intersection(h)
			if i.position.x > q.position.x: nxt.append(Rect2(q.position.x, q.position.y, i.position.x - q.position.x, q.size.y))
			if i.end.x < q.end.x: nxt.append(Rect2(i.end.x, q.position.y, q.end.x - i.end.x, q.size.y))
			if i.position.y > q.position.y: nxt.append(Rect2(i.position.x, q.position.y, i.size.x, i.position.y - q.position.y))
			if i.end.y < q.end.y: nxt.append(Rect2(i.position.x, i.end.y, i.size.x, q.end.y - i.end.y))
		out = nxt
	return out

func _solid(c: Vector3, s: Vector3, mat: Material = null, parent: Node3D = null, b := Basis()) -> MeshInstance3D:
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = s
	cs.shape = sh; cs.transform = Transform3D(b, c); static_body.add_child(cs)
	if mat == null: return null
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = s; mi.mesh = bm
	mi.material_override = mat; mi.transform = Transform3D(b, c)
	(parent if parent else self).add_child(mi)
	return mi

func _slab(r: Rect2, y0: float, y1: float, holes: Array = []) -> void:
	for q: Rect2 in _rect_minus(r, holes):
		var slab := _solid(Vector3(q.get_center().x, (y0 + y1) * 0.5, q.get_center().y), Vector3(q.size.x, y1 - y0, q.size.y), slab_mat)
		if y1 == F2:
			fire_floor.track(q, slab, static_body.get_child(-1))

func _slabs() -> void:
	var main := Rect2(-27.62, 2.0, 49.24, 11.62)
	var west := Rect2(-27.62, -10.62, 9.24, 12.62)
	var gym := Rect2(13.38, -17.62, 8.71, 19.62)
	var conn := Rect2(6.93, -4.42, 6.07, 6.42)
	var stair_main := Rect2(7.0, 6.0, 3.8, 6.5)
	var stair_back := Rect2(-27.62, -10.62, 7.62, 4.72)
	var hatch_hole := HatchScript.OPENING
	for r in [main, west, gym, conn]: _slab(r, 0.0, F1)
	_slab(Rect2(13.0, -4.42, 0.38, 6.42), 0.0, F1)   # порог под дверью в спортзал: между плитами была щель 0,38 м
	_slab(main, C1, F2, [stair_main]); _slab(west, C1, F2, [stair_back])
	_slab(main, C2, TOP); _slab(west, C2, TOP, [hatch_hole]); _slab(gym, C2, TOP)
	_slab(conn, 5.4, 5.7)
	# крыльцо изнутри: порог главного входа
	_solid(Vector3(15, F1 - 0.05, 13.81), Vector3(2.1, 0.1, ET), slab_mat)

func _floors() -> void:
	var mats := {
		0: floor_mat(0, Color(0.58, 0.55, 0.5), Color(0.38, 0.32, 0.28)),
		1: floor_mat(1, Color(0.47, 0.36, 0.27)),
		2: floor_mat(2, Color(0.62, 0.45, 0.28)),
		3: floor_mat(3, Color(0.78, 0.8, 0.8)),
		4: floor_mat(4, Color(0.5, 0.33, 0.2), Color(0.42, 0.27, 0.16)),
	}
	(mats[2] as ShaderMaterial).set_shader_parameter("center", Vector2(17.73, -7.9))
	var lino := [Color(0.47, 0.36, 0.27), Color(0.5, 0.42, 0.3), Color(0.36, 0.42, 0.38), Color(0.52, 0.34, 0.28)]
	var holes := {
		"Главная лестница": [Rect2(7.0, 6.0, 3.8, 6.5)],
		"Чёрная лестница": [Rect2(-27.62, -10.62, 7.62, 4.72)],
	}
	var li := 0
	for r in rooms:
		var m: Material = mats[r.floor]
		if r.floor == 1:
			m = floor_mat(1, lino[li % lino.size()]); li += 1
		var hs: Array = holes.get(r.name, []) if r.y0 > 1.0 else []
		for q: Rect2 in _rect_minus(r.rect, hs):
			var mi := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = q.size
			mi.mesh = pm; mi.material_override = m
			mi.position = Vector3(q.get_center().x, r.y0 + 0.004, q.get_center().y)
			add_child(mi)
			if r.y0 == F2:
				fire_floor.track(q, mi)

# ---------------------------------------------------------------- лестницы
const STEP_COL := Color(0.62, 0.6, 0.56, 0.5)
const RAIL_COL := Color(0.18, 0.2, 0.22, 0.4)
const WOOD_COL := Color(0.42, 0.25, 0.13, 0.45)

## Марш: прямоугольник в плане, подъём от a до b по оси (axis: "x" или "z"), ступени + наклонная коллизия.
func _flight(x0: float, x1: float, z0: float, z1: float, ya: float, yb: float, axis: String, rail_sides: Array) -> void:
	var n := 12
	var run := (z1 - z0) if axis == "z" else (x1 - x0)
	var width := (x1 - x0) if axis == "z" else (z1 - z0)
	var rise := (yb - ya) / n
	for i in n:
		var t0 := float(i) / n; var t1 := float(i + 1) / n
		var y := ya + rise * (i + 1)
		var c: Vector3; var s: Vector3
		if axis == "z":
			c = Vector3((x0 + x1) * 0.5, y - 0.09, z0 + run * (t0 + t1) * 0.5)
			s = Vector3(width, 0.18, abs(run) / n + 0.02)
		else:
			c = Vector3(x0 + run * (t0 + t1) * 0.5, y - 0.09, (z0 + z1) * 0.5)
			s = Vector3(abs(run) / n + 0.02, 0.18, width)
		kit.box(c, s, STEP_COL)
		# косоур под ступенью
		kit.box(c - Vector3(0, 0.15, 0), s * Vector3(1, 0.4, 1) if axis == "z" else s * Vector3(1, 0.4, 1), Color(0.55, 0.55, 0.52, 0.9))
	# наклонная плита снизу (видна из-под марша)
	var mid := Vector3((x0 + x1) * 0.5, (ya + yb) * 0.5 - 0.22, (z0 + z1) * 0.5)
	var length := Vector2(abs(run), yb - ya).length()
	var ang := atan2(yb - ya, abs(run))
	var b: Basis
	if axis == "z": b = Basis(Vector3.RIGHT, -ang * sign(run))
	else: b = Basis(Vector3.BACK, ang * sign(run))
	var sz := Vector3(width, 0.12, length) if axis == "z" else Vector3(length, 0.12, width)
	kit.box(mid, sz, Color(0.8, 0.8, 0.77, 0.95), b)
	# коллизия-пандус по носкам ступеней
	_solid(Vector3((x0 + x1) * 0.5, (ya + yb) * 0.5 - 0.07, (z0 + z1) * 0.5), sz, null, null, b)
	# перила
	for side in rail_sides:
		var p0: Vector3; var p1: Vector3
		if axis == "z":
			p0 = Vector3(side, ya + 0.9, z0); p1 = Vector3(side, yb + 0.9, z1)
		else:
			p0 = Vector3(x0, ya + 0.9, side); p1 = Vector3(x1, yb + 0.9, side)
		kit.rod(p0, p1, 0.035, WOOD_COL)
		for k in 9:
			var t := (k + 0.5) / 9.0
			var q := p0.lerp(p1, t)
			kit.box(q - Vector3(0, 0.45, 0), Vector3(0.025, 0.9, 0.025), RAIL_COL)

func _railing(a: Vector3, b: Vector3) -> void:
	kit.rod(a + Vector3(0, 0.95, 0), b + Vector3(0, 0.95, 0), 0.035, WOOD_COL)
	var n := int(a.distance_to(b) / 0.14)
	for k in n + 1:
		var q := a.lerp(b, float(k) / max(n, 1))
		kit.box(q + Vector3(0, 0.475, 0), Vector3(0.022, 0.95, 0.022), RAIL_COL)
	_solid((a + b) * 0.5 + Vector3(0, 0.5, 0), Vector3(max(abs(b.x - a.x), 0.05), 1.0, max(abs(b.z - a.z), 0.05)))

func _stairs() -> void:
	var mid1 := (F1 + F2) * 0.5
	# главная лестница: марш 1 на юг (x 9.0..10.8, 1.8 м), площадка у южной стены, марш 2 на север (x 7.0..8.8, 1.8 м)
	_flight(9.0, 10.8, 6.0, 10.5, F1, mid1, "z", [10.8, 9.0])
	_flight(7.0, 8.8, 10.5, 6.0, mid1, F2, "z", [8.8])
	_solid(Vector3(8.9, mid1 - 0.1, 11.55), Vector3(3.8, 0.2, 2.1), slab_mat)
	# ограждения проёма на 2 этаже
	_railing(Vector3(8.8, F2, 6.0), Vector3(10.8, F2, 6.0))
	_railing(Vector3(10.8, F2, 6.0), Vector3(10.8, F2, 12.5))
	_railing(Vector3(7.0, F2, 12.5), Vector3(10.8, F2, 12.5))
	_railing(Vector3(7.0, F2, 6.0), Vector3(7.0, F2, 12.5))
	# чёрная лестница: марш 1 на запад (z -7.8..-6.0, 1.8 м), площадка у западной стены, марш 2 на восток (z -10.62..-8.82, 1.8 м)
	_flight(-20.0, -25.0, -7.8, -6.0, F1, mid1, "x", [-7.8])
	_flight(-25.0, -20.0, -10.62, -8.82, mid1, F2, "x", [-8.82])
	_solid(Vector3(-26.31, mid1 - 0.1, -8.31), Vector3(2.62, 0.2, 4.62), slab_mat)
	_railing(Vector3(-20.0, F2, -8.82), Vector3(-20.0, F2, -5.9))
	_railing(Vector3(-27.62, F2, -5.9), Vector3(-20.0, F2, -5.9))

# ---------------------------------------------------------------- окна и двери
func _windows() -> void:
	for w in walls:
		if not w.exterior: continue
		for h: Rect2 in w.holes:
			if h.size.x > 1.9: continue   # двери
			if h.position.y < 0.7 and h.size.y > 2.0: continue
			var c := w.to_global(Vector3(h.get_center().x, h.get_center().y, 0))
			var b := w.global_transform.basis
			var outv := w.outward
			var inside := c - outv * 0.6
			var rn := room_at(Vector3(inside.x, c.y - 0.8, inside.z))
			_window_unit(c, b, outv, h.size, w.thick, rn)

func _window_unit(c: Vector3, b: Basis, outv: Vector3, s: Vector2, t: float, rn: String) -> void:
	var fc := Color(0.93, 0.93, 0.9, 0.35)
	var plane := c + outv * (t * 0.5 - 0.12)
	var ax := b.x; var up := Vector3.UP
	var fb := Basis(ax, up, ax.cross(up))
	# рама: короб, импост, фрамуга
	var fw := 0.07
	kit.box(plane + up * (s.y * 0.5 - fw * 0.5), Vector3(s.x, fw, 0.1), fc, fb)
	kit.box(plane - up * (s.y * 0.5 - fw * 0.5), Vector3(s.x, fw, 0.1), fc, fb)
	kit.box(plane + ax * (s.x * 0.5 - fw * 0.5), Vector3(fw, s.y, 0.1), fc, fb)
	kit.box(plane - ax * (s.x * 0.5 - fw * 0.5), Vector3(fw, s.y, 0.1), fc, fb)
	kit.box(plane, Vector3(0.06, s.y, 0.09), fc, fb)
	kit.box(plane + up * (s.y * 0.2), Vector3(s.x, 0.06, 0.09), fc, fb)
	# откос и подоконник
	var inner := c - outv * (t * 0.5)
	kit.box(inner - up * (s.y * 0.5 - 0.02) - outv * 0.06, Vector3(s.x + 0.2, 0.04, 0.32), Color(0.95, 0.95, 0.93, 0.3), fb)
	# стекло
	var g := StaticBody3D.new(); g.set_script(GlassScript)
	g.collision_layer = 1; g.collision_mask = 0
	var gm := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = Vector3(s.x - 0.1, s.y - 0.1, 0.012)
	gm.mesh = bm; gm.material_override = glass_mat; gm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	g.add_child(gm); g.mesh = gm; g.size = s
	g.inward = -outv; g.floor_y = F1 if c.y < 4.2 else F2
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = bm.size; cs.shape = sh; g.add_child(cs)
	add_child(g)
	g.global_transform = Transform3D(fb, plane - outv * 0.02)
	# батарея под окном
	var floor_y := F1 if c.y < 4.2 else F2
	var low := c.y - s.y * 0.5
	if rn != "" and not rn.begins_with("Спортзал") and low - floor_y > 0.5:
		var rc := inner - outv * 0.12
		var n := 10
		for k in n:
			var off := (k - (n - 1) * 0.5) * 0.085
			kit.box(Vector3(rc.x, floor_y + 0.42, rc.z) + ax * off, Vector3(0.06, 0.55, 0.09), Color(0.88, 0.87, 0.82, 0.4), fb)
		kit.rod(Vector3(rc.x, floor_y + 0.2, rc.z) - ax * 0.6, Vector3(rc.x, floor_y + 0.2, rc.z) - ax * 0.6 - outv * 0.0 + Vector3(0, -0.2, 0), 0.015, Color(0.8, 0.8, 0.76, 0.4))
	windows.append({"pos": c, "basis": fb, "out": outv, "size": s, "glass": g, "room": rn, "floor_y": floor_y})

func _door_frames() -> void:
	# наличники всех дверных проёмов перегородок
	for w in walls:
		for h: Rect2 in w.holes:
			if w.exterior and h.size.x < 1.9 and not (h.position.y < 0.7 and h.size.y > 2.0): continue
			var c := w.to_global(Vector3(h.get_center().x, h.position.y, 0))
			var b := w.global_transform.basis
			var col := Color(0.92, 0.9, 0.84, 0.4)
			var tz := w.thick + 0.04
			kit.box(c + b.x * (h.size.x * 0.5 + 0.04) + Vector3(0, h.size.y * 0.5, 0), Vector3(0.08, h.size.y, tz), col, b)
			kit.box(c - b.x * (h.size.x * 0.5 + 0.04) + Vector3(0, h.size.y * 0.5, 0), Vector3(0.08, h.size.y, tz), col, b)
			kit.box(c + Vector3(0, h.size.y + 0.04, 0), Vector3(h.size.x + 0.16, 0.08, tz), col, b)
			doors.append({"pos": c, "basis": b, "width": h.size.x, "height": h.size.y, "wall": w})
			if w.exterior: _entry_door(c, b, h.size, w.outward, w.thick)
			elif h.size.x <= 1.25 and h.size.y <= 2.4: doors[-1].leaf = _door_leaf(c, b, h.size)

## Створка внутренней двери кабинета: стоит распахнутой в коридор (проход свободен, как и раньше),
## игрок закрывает и открывает её на F (door_use.gd). Забег (strafe.gd) закрывает створки коридора 2 этажа.
func _door_leaf(c: Vector3, b: Basis, sz: Vector2) -> SchoolDoorLeaf:
	var leaf := SchoolDoorLeaf.make(Vector3(c.x, c.y, c.z), b, sz.x, sz.y)
	add_child(leaf)
	# в кабинетах плотно стоят парты, поэтому створка распахнута в коридор (−Z), остальные проёмы раскрываем в сторону −X
	var side := Vector3(0, 0, 1) if absf(b.z.z) > 0.5 else Vector3(1, 0, 0)
	leaf.open_now(leaf.hinge + side)
	door_leaves.append(leaf)
	return leaf

## Наружная дверь: два полотна с остеклением, закрыты (коллизия есть).
func _entry_door(c: Vector3, b: Basis, sz: Vector2, outv: Vector3, t: float) -> void:
	# В свободном вступлении оставляем открытым только главный вход.
	if get_tree().get_meta("free_arrival", false) and c.distance_to(Vector3(15, F1, 13.81)) < 0.1:
		# Пологий настил поверх ступеней района. Игрок не умеет шагать на уступы.
		var slope := atan2(0.68, 3.05)
		_solid(Vector3(15, 0.24, 16.85), Vector3(2.0, 0.12, 3.13), slab_mat, null, Basis(Vector3.RIGHT, slope))
		_solid(Vector3(15, 0.57, 14.65), Vector3(2.0, 0.14, 1.42), slab_mat)
		return
	var leaves := 2 if sz.x > 1.5 else 1
	var lw := sz.x / leaves
	var plane := c + outv * (t * 0.5 - 0.1)
	for i in leaves:
		var off := (i - (leaves - 1) * 0.5) * lw
		var lc := plane + b.x * off
		# петли у внешнего края проёма: правое полотно пары ставим с базисом, развёрнутым на 180°
		var lb := b if i == 0 else Basis(Vector3.UP, PI) * b
		var leaf := SchoolDoorLeaf.make(lc, lb, lw, sz.y, true)
		add_child(leaf)
		entry_leaves.append(leaf)

# ---------------------------------------------------------------- люк
func _hatch() -> void:
	hatch = HatchScript.new()
	hatch.name = "Hatch"
	add_child(hatch)
	hatch.build(self, Vector3(HATCH.x, F2, HATCH.y))

# ---------------------------------------------------------------- свет и воздух
func _atmosphere() -> void:
	# пыль в воздухе: даёт лучи от луны/солнца через окна (нужен volumetric fog в Environment)
	var fv := FogVolume.new(); fv.name = "Dust"
	fv.size = Vector3(52, 8.6, 34)
	fv.position = Vector3(-3, 4.3, -2)
	var fm := FogMaterial.new(); fm.density = 0.045; fm.albedo = Color(0.9, 0.88, 0.85)
	fm.height_falloff = 0.0; fm.edge_fade = 0.05
	fv.material = fm
	add_child(fv)

## Свет: 0 — всё выключено, 0.3 — дежурный (коридоры, лестницы, вестибюль), 1 — всё включено.
func set_lights(level: float) -> void:
	light_level = level
	var halls: float = clamp(level / 0.3, 0.0, 1.0) * (0.3 if level < 0.99 else 1.0)
	var rooms_on := level >= 0.99
	lamp_mat.emission_energy_multiplier = 1.6 if rooms_on else 0.0
	hall_lamp_mat.emission_energy_multiplier = 1.6 * halls
	for l in lights:
		var hall: bool = l.get_meta("hall", false)
		var k: float = halls if hall else (1.0 if rooms_on else 0.0)
		l.visible = k > 0.01
		l.light_energy = float(l.get_meta("energy", 1.0)) * k

func _markers() -> void:
	var m := {
		"SchoolEntrance": Vector3(15, F1, 12.6),
		"SchoolBackDoorInside": Vector3(-23, F1, -10.0),
		"HatchTop": hatch.top_point(),
		"HatchBottom": Vector3(HATCH.x - 0.5, F2, HATCH.y),
		"Corridor2Window": Vector3(-5, F2, 3.0),
		"GymCenter": Vector3(17.7, F1, -7.9),
	}
	for k in m:
		var mk := Marker3D.new(); mk.name = k; mk.position = m[k]; add_child(mk)

## Навмеш по готовой статичной коллизии (после мебели и люка: они на слое 1 только как твёрдые стены).
func _navigation() -> void:
	nav = SchoolNav.new(); nav.name = "Nav"
	add_child(nav)
	nav.bake_from(self)
	blasted.connect(func(_p, _r, _c): nav.request_rebake())   # пробоины открывают новые проходы

# ---------------------------------------------------------------- разрушение
var breaker: Node

## Ломаемые предметы карты (лавки, ящики на крыше, заборы, блоки) — если карта рядом.
func _world_breaker() -> void:
	var d: Node3D = null
	for n in get_parent().get_children():
		if n.has_method("hide_school_shell"): d = n
	if d == null: return
	breaker = preload("res://scripts/school/world_breaker.gd").new()
	breaker.name = "WorldBreaker"
	add_child(breaker)
	breaker.setup(d)
func apply_blast(pos: Vector3, power: float) -> void:
	blast(pos, clamp(power * 1.4, 0.8, 2.2), power * 10.0)
	# взрывная волна выбивает стёкла и дальше
	for win in windows:
		var d: float = (win.pos as Vector3).distance_to(pos)
		if d < 7.0 * power + 2.0: win.glass.shatter((win.pos - pos).normalized() * 4.0)

## Взрыв: выбивает ячейки стен в радиусе, бьёт стёкла, раскидывает мебель.
func blast(pos: Vector3, radius := 1.4, power := 10.0) -> int:
	var n := 0
	var zone := AABB(pos - Vector3.ONE * (radius + 0.5), Vector3.ONE * (radius * 2 + 1.0))
	for w in walls:
		if w.world_aabb().intersects(zone): n += w.blast(pos, radius, power)
	for win in windows:
		if (win.pos as Vector3).distance_to(pos) < radius * 3.0 + 1.0:
			win.glass.shatter((win.pos - pos).normalized() * power)
	for p in props:
		if not is_instance_valid(p): continue
		var d := p.global_position.distance_to(pos)
		if d < radius * 3.0:
			p.freeze = false
			var dir := (p.global_position - pos + Vector3(0, 0.3, 0)).normalized()
			p.apply_central_impulse(dir * power * p.mass * 0.6 / max(d, 0.5))
			p.apply_torque_impulse(Vector3(randf() - 0.5, randf() - 0.5, randf() - 0.5) * p.mass * 2.0)
	if n > 0: _dust(pos, radius)
	blasted.emit(pos, radius, n)
	return n

const DEBRIS_MAX := 260

func spawn_debris(at: Vector3, size: Vector3, from: Vector3, power: float, ext: bool) -> void:
	var rb := RigidBody3D.new()
	rb.collision_layer = 1 << 4; rb.collision_mask = 1 | (1 << 4)
	rb.mass = max(size.x * size.y * size.z * 1600.0, 2.0)
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size; mi.mesh = bm
	mi.material_override = debris_mats[1 if randf() < 0.6 else (0 if not ext else 2)]
	rb.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = size; cs.shape = sh; rb.add_child(cs)
	add_child(rb)
	rb.global_position = at
	rb.rotation = Vector3(randf(), randf(), randf()) * 0.6
	var dir := (at - from).normalized() + Vector3(randf() - 0.5, randf() * 0.4, randf() - 0.5) * 0.6
	rb.linear_velocity = dir * power * randf_range(0.4, 1.0)
	rb.angular_velocity = Vector3(randf() - 0.5, randf() - 0.5, randf() - 0.5) * 8.0
	_track(rb)

## Кусок стены без опоры: одно тело из нескольких ячеек.
func spawn_chunk(cells: Array, b: Basis, from: Vector3, power: float, ext: bool) -> void:
	var center := Vector3.ZERO
	for c in cells: center += c[0]
	center /= cells.size()
	var rb := RigidBody3D.new()
	rb.collision_layer = 1 << 4; rb.collision_mask = 1 | (1 << 4)
	var k := SchoolMeshKit.new()
	var vol := 0.0
	for c in cells:
		var local: Vector3 = b.inverse() * (c[0] - center)
		var s: Vector3 = c[1]
		k.box(local, s * 0.98, Color(0.86, 0.85, 0.8, 0.9) if not ext else Color(0.9, 0.89, 0.83, 0.9))
		var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = s * 0.96; cs.shape = sh
		cs.position = local; rb.add_child(cs)
		vol += s.x * s.y * s.z
	var mi := MeshInstance3D.new(); mi.mesh = k.commit(props_mat); rb.add_child(mi)
	rb.mass = max(vol * 1600.0, 5.0)
	add_child(rb)
	rb.global_transform = Transform3D(b, center)
	rb.linear_velocity = (center - from).normalized() * power * 0.2
	_track(rb)

func _track(n: Node3D) -> void:
	debris.append(n)
	get_tree().call_group("body_manager", "watch_debris", n)
	while debris.size() > DEBRIS_MAX:
		var old: Node3D = debris.pop_front()
		if is_instance_valid(old): old.queue_free()
	var item: WeakRef = weakref(n)
	get_tree().create_timer(9.0).timeout.connect(func():
		var obj := item.get_ref() as RigidBody3D
		if obj and obj.linear_velocity.length() < 0.3: obj.freeze = true)

var _puff: Texture2D
func _puff_texture() -> Texture2D:
	if _puff: return _puff
	var g := Gradient.new()
	g.set_color(0, Color(1, 1, 1, 1)); g.set_color(1, Color(1, 1, 1, 0))
	var t := GradientTexture2D.new(); t.gradient = g; t.fill = GradientTexture2D.FILL_RADIAL
	t.fill_from = Vector2(0.5, 0.5); t.fill_to = Vector2(1.0, 0.5); t.width = 64; t.height = 64
	_puff = t
	return t

func _dust(p: Vector3, r: float) -> void:
	var ps := CPUParticles3D.new()
	ps.one_shot = true; ps.amount = 60; ps.lifetime = 4.0; ps.explosiveness = 0.9
	ps.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE; ps.emission_sphere_radius = r * 0.6
	ps.spread = 180; ps.initial_velocity_min = 0.5; ps.initial_velocity_max = 3.0
	ps.gravity = Vector3(0, -0.3, 0); ps.damping_min = 1.0; ps.damping_max = 2.0
	ps.scale_amount_min = 1.0; ps.scale_amount_max = 3.0
	var q := QuadMesh.new(); q.size = Vector2(0.5, 0.5)
	var m := StandardMaterial3D.new(); m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; m.vertex_color_use_as_albedo = true
	m.albedo_texture = _puff_texture()
	q.material = m; ps.mesh = q
	var grad := Gradient.new()
	grad.set_color(0, Color(0.7, 0.67, 0.62, 0.35)); grad.set_color(1, Color(0.7, 0.67, 0.62, 0.0))
	ps.color_ramp = grad
	add_child(ps); ps.global_position = p; ps.emitting = true
	get_tree().create_timer(4.5).timeout.connect(ps.queue_free)


# ---------------------------------------------------------------- шторы рвутся
const CURTAIN_TINT := {"heavy": Color(0.55, 0.16, 0.12), "tulle": Color(0.93, 0.92, 0.86), "drape": Color(0.75, 0.55, 0.25)}

## Окно разбито: шторы хлещет сквозняком и рвёт в лоскуты, летят обрывки ткани.
func tear_curtains(_glass: Node, win: Dictionary) -> void:
	for ref in win.get("curtains", []):
		var style: String = ref[0]; var idx: int = ref[1]
		var mm: MultiMesh = curtain_mm.get(style)
		if mm == null: continue
		var data: Array = curtain_data[style]
		var phase: float = data[idx][1]
		var wind := 0.4 if style == "heavy" else 0.7
		var tw := create_tween()
		tw.tween_method(func(k: float): mm.set_instance_custom_data(idx, Color(phase, wind, k, mm.get_instance_custom_data(idx).a)), 0.0, 1.0, 0.45)
		# лоскуты ткани
		var ps := CPUParticles3D.new()
		ps.one_shot = true; ps.amount = 22; ps.lifetime = 2.6; ps.explosiveness = 0.9
		ps.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
		ps.emission_box_extents = Vector3(win.size.x * 0.4, win.size.y * 0.45, 0.1)
		ps.direction = win.out * -1.0
		ps.spread = 50; ps.initial_velocity_min = 1.0; ps.initial_velocity_max = 4.5
		ps.gravity = Vector3(0, -1.6, 0); ps.damping_min = 0.6; ps.damping_max = 1.2
		ps.angular_velocity_min = -300; ps.angular_velocity_max = 300
		var q := QuadMesh.new(); q.size = Vector2(0.11, 0.17)
		var m := StandardMaterial3D.new(); m.albedo_color = CURTAIN_TINT[style]; m.cull_mode = BaseMaterial3D.CULL_DISABLED
		q.material = m; ps.mesh = q
		ps.scale_amount_min = 0.4; ps.scale_amount_max = 1.5
		add_child(ps)
		ps.global_position = win.pos - (win.out as Vector3) * 0.4
		ps.emitting = true
		get_tree().create_timer(3.2).timeout.connect(ps.queue_free)
