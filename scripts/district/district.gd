extends Node3D
## Квартал из kvartal-12 (buildDistrict + пожарная лестница + фонари), перенесённый в Godot.
## Планировка и координаты — один в один с оригиналом (метры, +Y вверх, вперёд −Z).
## Строится процедурно в _ready(); маркеры и навигация лежат в district.tscn.
##
## API:
##   open_breach()                 — пролом в заборе (полицейская машина таранит), сигнал breach_opened
##   breach_is_open() -> bool
##   break_lamps_in_radius(p, r)   — разбить фонари взрывом
##   roof_height(x, z) -> float    — высота нашей крыши (−INF вне крыши)
##   marker(name) -> Marker3D
##   sky: SkyCycle (set_time(k), k, minutes, freeze)

signal breach_opened

const Batcher := preload("res://scripts/district/batcher.gd")
const LampScript := preload("res://scripts/district/lamp.gd")
const BreachSpan := preload("res://scripts/district/breach_span.gd")
const Blocks := preload("res://scripts/district/blocks_data.gd")
const HouseColors := preload("res://scripts/district/house_colors.gd")
const SkyCycleScript := preload("res://scripts/district/sky_cycle.gd")

## Строить ли далёкие деревья и дома (для быстрых тестов можно выключить)
@export var build_far := true
## Ассеты (PBR-текстуры ambientCG, HDRI и скамейки Poly Haven, листовые карты). false или нет файлов — процедурный вид
@export var use_assets := true
## Создавать ли небо/свет/дождь (SkyCycle). Выключить, если окружение делает сцена-хозяин.
@export var with_sky := true

# Наша крыша (западное крыло школы) — как stairRoof в kvartal-12
const ROOF := {"x": -23.0, "z": -4.5, "a": 5.52, "b": 7.02, "h": 8.5, "r": 1.64, "k": 4.6368}
const BENCH := "res://assets/env/props/bench/painted_wooden_bench_1k.gltf"
const CAR_MODEL := "res://assets/env/props/vaz2107/2107.glb"
const CONTAINER_MODEL := "res://assets/env/props/container/garbage.glb"
const NAV_OPEN := "res://assets/env/district_nav_open.tres"
const LADDER_X := -17.16
const LADDER_Z := -4.5
const LADDER_TOP := 8.5

var B: Batcher
var B_shell: Batcher
var rng_seed := 5245
## Состояние rnd() после этапов построения и по каждому дому: сверка порядка случайных чисел
## с портом на C# (задача U-20, tools/unity-export/district/). Только запись, на игру не влияет.
var rng_marks := {}
var house_log: Array = []
## Трассировка геометрии для сверки с портом на C# (U-20, tools/unity-export/district/). Включает выгрузчик до add_child.
var trace_on := false
var trace_marks := {}   # этап → [экземпляры в B, плоскости земли, solid, cover_body]
var solid_log: Array = []
var cover_log: Array = []
var box_mesh := BoxMesh.new()
var cyl_mesh := CylinderMesh.new()
var orb_mesh := SphereMesh.new()
var ball_mesh := SphereMesh.new()
var mat_city: ShaderMaterial
var mat_facade: ShaderMaterial
var mat_glass: ShaderMaterial
var mat_leaf: ShaderMaterial
var mat_ground: ShaderMaterial
var mat_roof: ShaderMaterial
var mat_metal: ShaderMaterial
var mat_plaster: ShaderMaterial
var mat_facade_panel: ShaderMaterial
var mat_brick: ShaderMaterial
var mat_rust: ShaderMaterial
var mat_bark: ShaderMaterial
var mat_leaf_broad: ShaderMaterial
var mat_leaf_birch: ShaderMaterial
var leaf_card := false   # текущий вид кроны: false — шар, true — листовая карта
var cur_leaf: ShaderMaterial
var card_mesh: ArrayMesh
var assets_ok := false
var bodies := {}
var roofs: Array[Dictionary] = []
var plans: Array = []
var breach_spans: Array[Node3D] = []
var breach_open := false
var lamps: Array[Node3D] = []
var sky: Node
var gable_roof_mesh: ArrayMesh
var gable_wall_mesh: ArrayMesh

# ---------------------------------------------------------------- утилиты

func _mark(stage: String) -> void:
	rng_marks[stage] = rng_seed
	if trace_on:
		trace_marks[stage] = [B.trace.size(), get_node("Ground").get_child_count(), solid_log.size(), cover_log.size()]

func rnd() -> float:
	rng_seed = (rng_seed * 1664525 + 1013904223) & 0xffffffff
	return float(rng_seed) / 4294967296.0

func range_f(a: float, b: float) -> float:
	return a + (b - a) * rnd()

func pick(a: Array) -> Variant:
	return a[int(floor(rnd() * a.size()))]

static func C(h: String) -> Color:
	return Color.html(h)

func box(x: float, y: float, z: float, w: float, h: float, d: float, c: Color, a := 0.0, mat: Material = null,
		shadow := true, rx := 0.0, rz := 0.0, cust := Color(0, 0, 0, 0)) -> void:
	var bas := Basis.from_euler(Vector3(rx, -a, rz)) * Basis.from_scale(Vector3(w, h, d))
	B.add(box_mesh, mat if mat else mat_city, Transform3D(bas, Vector3(x, y, z)), c, shadow, cust)

func box_q(xf: Transform3D, w: float, h: float, d: float, c: Color, mat: Material = null, shadow := true) -> void:
	B.add(box_mesh, mat if mat else mat_city, Transform3D(xf.basis * Basis.from_scale(Vector3(w, h, d)), xf.origin), c, shadow)

func beam(p: Vector3, q: Vector3, r: float, c: Color, shadow := true, mat: Material = null) -> void:
	var v := q - p
	var h := v.length()
	if h < 1e-4: return
	var bas := Basis(Quaternion(Vector3.UP, v / h)) * Basis.from_scale(Vector3(r, h, r))
	B.add(cyl_mesh, mat if mat else mat_city, Transform3D(bas, (p + q) * 0.5), c, shadow)

func body(kind: String) -> StaticBody3D:
	if not bodies.has(kind):
		var b := StaticBody3D.new(); b.name = "Col_" + kind
		b.collision_layer = 1; b.collision_mask = 0
		add_child(b); bodies[kind] = b
	return bodies[kind]

func solid(x: float, z: float, w: float, d: float, a := 0.0, h := 2.0, kind := "prop", y0 := 0.0) -> CollisionShape3D:
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(w, h, d)
	cs.shape = sh; cs.transform = Transform3D(Basis(Vector3.UP, -a), Vector3(x, y0 + h / 2.0, z))
	body(kind).add_child(cs)
	if trace_on: solid_log.append([kind, x, z, w, d, a, h, y0])
	return cs

func cover_body(x: float, z: float, w: float, h: float, d: float, a := 0.0, nm := "Cover") -> StaticBody3D:
	if trace_on: cover_log.append([nm, x, z, w, h, d, a])
	var b := StaticBody3D.new(); b.name = nm
	b.collision_layer = 1; b.collision_mask = 0
	b.add_to_group("cover")
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(w, h, d)
	cs.shape = sh; cs.position = Vector3(0, h / 2.0, 0); b.add_child(cs)
	b.transform = Transform3D(Basis(Vector3.UP, -a), Vector3(x, 0, z))
	get_node("Cover").add_child(b)
	return b

func ground(x: float, z: float, w: float, d: float, col: Color, y := 0.02, a := 0.0, kind := 1) -> void:
	var m := PlaneMesh.new(); m.size = Vector2(w, d)
	var mi := MeshInstance3D.new(); mi.mesh = m; mi.material_override = mat_ground
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.transform = Transform3D(Basis(Vector3.UP, -a), Vector3(x, y, z))
	mi.set_instance_shader_parameter("tint", col)
	mi.set_instance_shader_parameter("kind", float(kind))
	get_node("Ground").add_child(mi)

func road(p: Array, w: float, col: Color, lev := 0.017, kind := 2) -> void:
	for i in range(1, p.size()):
		var x: float = p[i - 1][0]; var z: float = p[i - 1][1]
		var X: float = p[i][0]; var Z: float = p[i][1]
		var a := atan2(Z - z, X - x); var l := Vector2(X - x, Z - z).length()
		ground((x + X) / 2.0, (z + Z) / 2.0, l + w * 0.32, w, col, lev, a, kind)
		if w > 4.0:
			ground((x + X) / 2.0, (z + Z) / 2.0, l + w * 0.5, w + 1.65, C("#9c9a8e"), 0.008, a, 2)

func line(x: float, z: float, X: float, Z: float, d: float, c: Color, y := 0.055) -> void:
	box((x + X) / 2.0, y, (z + Z) / 2.0, Vector2(X - x, Z - z).length() + 0.02, 0.012, d, c, atan2(Z - z, X - x), null, false)

# ---------------------------------------------------------------- построение

func _ready() -> void:
	var t0 := Time.get_ticks_msec()
	for n in ["Ground", "Cover", "Lamps", "Signs"]:
		if not has_node(n):
			var nn := Node3D.new(); nn.name = n; add_child(nn)
	_materials()
	B = Batcher.new(self)
	B.trace_on = trace_on
	var shell := Node3D.new(); shell.name = "SchoolShell"; shell.add_to_group("school_shell"); add_child(shell)
	B_shell = Batcher.new(shell)
	if with_sky:
		sky = SkyCycleScript.new(); sky.name = "SkyCycle"; sky.district = self; add_child(sky)
	_mark("start")
	_ground_and_roads()
	_mark("ground")
	_school()
	_mark("school")
	_block_b()
	_mark("block_b")
	_fences()
	_mark("fences")
	_stadium()
	_mark("stadium")
	_yard()
	_mark("yard")
	if build_far: _houses()
	_mark("houses")
	_poles()
	_mark("poles")
	_cars()
	_mark("cars")
	_trees()
	_mark("trees")
	_fire_escape()
	_mark("fire_escape")
	_cover_props()
	_mark("cover_props")
	_roof_props()
	_mark("roof_props")
	B.flush("City")
	B_shell.flush("Shell")
	body("school_shell").add_to_group("school_shell")
	_lamps()
	_mark("lamps")
	_triggers()
	if sky: sky.register_lamps(lamps)
	if sky: install_beams()
	print("[district] построен за %d мс" % (Time.get_ticks_msec() - t0))

## Запечённые лучи прожекторов и фонарей (scripts/light/beams.gd). Лучи окон школы добавляет game.gd: install_beams(school).
func install_beams(school: Node3D = null) -> void:
	if sky == null: return
	if sky.beams == null:
		sky.beams = LightBeams.new()
		sky.beams.install(self, school)
		sky.beams.set_k(sky.k)
	elif school:
		sky.beams._window_shafts(school)
		sky.beams.set_k(sky.k)

func _materials() -> void:
	cyl_mesh.top_radius = 0.5; cyl_mesh.bottom_radius = 0.5; cyl_mesh.height = 1.0
	cyl_mesh.radial_segments = 8; cyl_mesh.rings = 1
	orb_mesh.radius = 0.5; orb_mesh.height = 1.0; orb_mesh.radial_segments = 7; orb_mesh.rings = 4
	ball_mesh.radius = 0.5; ball_mesh.height = 1.0; ball_mesh.radial_segments = 12; ball_mesh.rings = 7
	assets_ok = use_assets and ResourceLoader.exists(TEX + "asphalt_albedo_rough.png")
	var city_sh: Shader = load("res://assets/env/city.gdshader")
	mat_city = _city_mat(city_sh, "concrete", 2.5)
	mat_facade = _city_mat(city_sh, "plaster", 3.0)
	mat_plaster = _city_mat(city_sh, "plaster", 3.0)
	mat_facade_panel = _city_mat(city_sh, "concrete", 3.0)
	mat_brick = _city_mat(city_sh, "bricks", 1.6, false)
	mat_metal = _city_mat(city_sh, "metal", 1.5)
	mat_metal.set_shader_parameter("base_rough", 0.6); mat_metal.set_shader_parameter("metal", 0.45)
	mat_rust = _city_mat(city_sh, "rust", 0.8)
	mat_rust.set_shader_parameter("base_rough", 0.5); mat_rust.set_shader_parameter("metal", 0.5)
	mat_bark = _city_mat(city_sh, "bark", 0.9)
	mat_roof = _city_mat(load("res://assets/env/city_roof.gdshader"), "roofsteel", 1.4)
	mat_roof.set_shader_parameter("base_rough", 0.62); mat_roof.set_shader_parameter("metal", 0.25)
	mat_glass = ShaderMaterial.new(); mat_glass.shader = load("res://assets/env/glass.gdshader")
	mat_leaf = ShaderMaterial.new(); mat_leaf.shader = load("res://assets/env/foliage.gdshader")
	mat_ground = ShaderMaterial.new(); mat_ground.shader = load("res://assets/env/ground.gdshader")
	mat_ground.set_shader_parameter("tex_on", 1.0 if assets_ok else 0.0)
	if assets_ok:
		for t in ["grass", "asphalt", "dirt", "rubber", "paving"]:
			mat_ground.set_shader_parameter(t + "_ar", load(TEX + t + "_albedo_rough.png"))
			mat_ground.set_shader_parameter(t + "_n", load(TEX + t + "_normal.jpg"))
		var lc: Shader = load("res://assets/env/leafcard.gdshader")
		mat_leaf_broad = ShaderMaterial.new(); mat_leaf_broad.shader = lc
		mat_leaf_broad.set_shader_parameter("leaf_tex", load(TEX + "leaves_broad.png"))
		mat_leaf_birch = ShaderMaterial.new(); mat_leaf_birch.shader = lc
		mat_leaf_birch.set_shader_parameter("leaf_tex", load(TEX + "leaves_birch.png"))
		card_mesh = _make_card_mesh()
	gable_roof_mesh = _gable_mesh(true)
	gable_wall_mesh = _gable_mesh(false)

const TEX := "res://assets/env/tex/"
# средний линейный цвет текстур ambientCG (для сохранения исходных цветов kvartal-12)
const TEX_MEAN := {"asphalt": Vector3(0.0717, 0.0702, 0.0614), "concrete": Vector3(0.4896, 0.4896, 0.4896),
	"plaster": Vector3(0.6867, 0.6604, 0.6375), "bricks": Vector3(0.4914, 0.3022, 0.1469), "roofsteel": Vector3(0.3266, 0.334, 0.3469),
	"paving": Vector3(0.3179, 0.2865, 0.1604), "grass": Vector3(0.1176, 0.1528, 0.0258), "dirt": Vector3(0.3379, 0.2621, 0.1561),
	"rubber": Vector3(0.0187, 0.0203, 0.0272), "rust": Vector3(0.2651, 0.07, 0.0158), "metal": Vector3(0.3288, 0.2646, 0.2286),
	"bark": Vector3(0.1943, 0.134, 0.0789)}

func _city_mat(sh: Shader, tex: String, scale: float, use_color := true) -> ShaderMaterial:
	var m := ShaderMaterial.new(); m.shader = sh
	if assets_ok:
		m.set_shader_parameter("tex_on", 1.0)
		m.set_shader_parameter("tex_ar", load(TEX + tex + "_albedo_rough.png"))
		m.set_shader_parameter("tex_n", load(TEX + tex + "_normal.jpg"))
		m.set_shader_parameter("tex_mean", TEX_MEAN[tex])
		m.set_shader_parameter("tex_scale", scale)
		m.set_shader_parameter("use_color", 1.0 if use_color else 0.0)
	return m

## Листовая карта кроны: 3 вертикальные плоскости через центр + горизонтальная, нормали «сферические».
func _make_card_mesh() -> ArrayMesh:
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var quads: Array = []
	for i in 3:
		var a := i * PI / 3.0
		var r := Vector3(cos(a), 0, sin(a)) * 0.5
		quads.append([-r + Vector3(0, -0.5, 0), r + Vector3(0, -0.5, 0), r + Vector3(0, 0.5, 0), -r + Vector3(0, 0.5, 0)])
	quads.append([Vector3(-0.5, 0.05, -0.5), Vector3(0.5, 0.05, -0.5), Vector3(0.5, 0.05, 0.5), Vector3(-0.5, 0.05, 0.5)])
	var uvs := [Vector2(0, 1), Vector2(1, 1), Vector2(1, 0), Vector2(0, 0)]
	for q: Array in quads:
		for idx in [0, 1, 2, 0, 2, 3]:
			var v: Vector3 = q[idx]
			st.set_normal((v * Vector3(1, 0.8, 1) + Vector3(0, 0.35, 0)).normalized())
			st.set_uv(uvs[idx]); st.add_vertex(v)
	return st.commit()

## Единичная двускатная крыша: конёк вдоль X на высоте 1, свесы z = ±0.5 на высоте 0.
func _gable_mesh(slopes: bool) -> ArrayMesh:
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var r := Vector3(0.5, 1, 0); var l := Vector3(-0.5, 1, 0)
	if slopes:
		for s: float in [-1.0, 1.0]:
			var e1 := Vector3(-0.5, 0, 0.5 * s); var e2 := Vector3(0.5, 0, 0.5 * s)
			var tris := [l, e1, e2, l, e2, r] if s > 0 else [l, e2, e1, l, r, e2]
			for v: Vector3 in tris: st.add_vertex(v)
	else:
		for s: float in [-1.0, 1.0]:
			var a := Vector3(0.5 * s, 0, -0.5); var b := Vector3(0.5 * s, 0, 0.5); var c := Vector3(0.5 * s, 1, 0)
			if s > 0: st.add_vertex(a); st.add_vertex(c); st.add_vertex(b)
			else: st.add_vertex(a); st.add_vertex(b); st.add_vertex(c)
	st.generate_normals()
	return st.commit()

func _ground_and_roads() -> void:
	ground(0, 0, 2400, 2400, C("#7f9b52"), 0.0, 0.0, 0)
	var gcol := body("ground")
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(850, 0.5, 850)
	cs.shape = sh; cs.position = Vector3(0, -0.25, 0); gcol.add_child(cs)
	var dirt := C("#b9a991"); var asphalt := C("#5f6466"); var path := C("#a9adac")
	road([[-370, 33], [-102, 44.4], [58.6, 47.7], [310, 58.5]], 8.8, asphalt, 0.017, 1)
	road([[-91, -315], [-98.6, -74], [-101.5, 44.4], [-110, 238]], 9, asphalt, 0.025, 1)
	road([[60, -295], [54.6, -69], [60.3, -56], [58.6, 47.7], [49, 71], [53, 260]], 6.4, dirt, 0.016, 2)
	road([[-310, -82], [-98.6, -74], [54.6, -69], [330, -58]], 7, asphalt, 0.019, 1)
	road([[-300, 153], [-107, 160], [52, 167], [300, 175]], 10, asphalt, 0.022, 1)
	road([[-300, 188], [-108, 197], [52, 202], [300, 210]], 10, asphalt, 0.023, 1)
	road([[-190, 26], [-108, 28], [-92, 28], [-77, 31], [54, 35]], 2.8, path, 0.034, 4)
	road([[-117, 159], [-109, 44], [-107, -75], [-101, -201]], 2.4, path, 0.031, 4)
	road([[-92, 28], [-89, -61]], 2.2, path, 0.035, 4)
	road([[15, 14], [15, 36]], 3.5, C("#adb1b0"), 0.038, 4)
	road([[-152, 15], [-152, 29]], 3.6, path, 0.037, 4)
	ground(9, 40.6, 91, 5.1, C("#7b7e7f"), 0.018, 0.028, 1)
	var white := C("#fffbea")
	var x := -110.0
	while x < -93.0:
		line(x, 28, x, 25, 0.63, white); x += 1.25
	for side in [-1, 1]: line(15 + side * 1.86, 15, 15 + side * 1.86, 32, 0.2, white)

func sign_text(text: String, x: float, y: float, z: float, w: float, h: float, bg: Color, fg: Color) -> void:
	box(x, y, z - 0.03, w, h, 0.04, bg, 0.0, null, false)
	var lb := Label3D.new(); lb.text = text; lb.modulate = fg
	lb.pixel_size = h / 110.0; lb.font_size = 64; lb.outline_size = 0
	lb.position = Vector3(x, y, z + 0.0); lb.shaded = true
	get_node("Signs").add_child(lb)

# ---------------- школа (U-образный комплекс) и наш дом — западное крыло

const HATCH_RECT := preload("res://scripts/school/hatch.gd").OPENING

# Срезаем четыре наружные полосы. Один набор треугольников идёт в меш и в коллизию.
func _cut_hatch(poly: PackedVector3Array) -> PackedVector3Array:
	var outside := PackedVector3Array()
	var lo := HATCH_RECT.position
	var hi := HATCH_RECT.end
	for plane: Plane in [Plane(Vector3.LEFT, -lo.x), Plane(Vector3.RIGHT, hi.x),
			Plane(Vector3.FORWARD, -lo.y), Plane(Vector3.BACK, hi.y)]:
		var strip := Geometry3D.clip_polygon(poly, -plane)
		for i in range(1, strip.size() - 1):
			if (strip[i] - strip[0]).cross(strip[i+1] - strip[0]).length_squared() > 1e-10:
				outside.append_array(PackedVector3Array([strip[0], strip[i], strip[i+1]]))
		poly = Geometry3D.clip_polygon(poly, plane)
		if poly.size() < 3: break
	return outside

func _roof_sheet(x: float, y: float, z: float, w: float, h: float, d: float, col: Color, mat: Material, cut: bool) -> void:
	if not cut:
		box(x, y, z, w, h, d, col, 0, mat)
		return
	var lo := HATCH_RECT.position
	var hi := HATCH_RECT.end
	var left := x - w/2.0
	var front := z - d/2.0
	for panel: Rect2 in [Rect2(left, front, lo.x-left, d), Rect2(hi.x, front, x+w/2.0-hi.x, d),
			Rect2(lo.x, front, hi.x-lo.x, lo.y-front), Rect2(lo.x, hi.y, hi.x-lo.x, z+d/2.0-hi.y)]:
		box(panel.get_center().x, y, panel.get_center().y, panel.size.x, h, panel.size.y, col, 0, mat)

func hip(x: float, z: float, w: float, d: float, h: float, r: float, col: Color) -> void:
	var a := w / 2.0 + 0.52; var b := d / 2.0 + 0.52; var k := minf(a, b) * 0.84
	var cut := x == ROOF.x and z == ROOF.z
	roofs.append({"x": x, "z": z, "a": a, "b": b, "h": h, "r": r, "k": k})
	var pts := [Vector3(-a, 0, b), Vector3(a, 0, b), Vector3(a, 0, -b), Vector3(-a, 0, -b), Vector3(-a + k, r, 0), Vector3(a - k, r, 0)]
	if d > w:
		pts[4] = Vector3(0, r, b - k); pts[5] = Vector3(0, r, -b + k)
	var t: Array = [0, 1, 5, 5, 4, 0, 1, 2, 5, 2, 3, 4, 4, 5, 2, 3, 0, 4] if w >= d else [0, 1, 4, 1, 2, 5, 5, 4, 1, 2, 3, 5, 3, 0, 4, 4, 5, 3]
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var faces := PackedVector3Array()
	# Порядок обхода в three.js неважен (DoubleSide); выбираем нормаль вверх
	for i in range(0, t.size(), 3):
		var p0: Vector3 = pts[t[i]]; var p1: Vector3 = pts[t[i + 1]]; var p2: Vector3 = pts[t[i + 2]]
		if (p1 - p0).cross(p2 - p0).y > 0.0:
			var tmp := p1; p1 = p2; p2 = tmp
		var offset := Vector3(x, h, z)
		var tri := PackedVector3Array([p0 + offset, p1 + offset, p2 + offset])
		if cut: tri = _cut_hatch(tri)
		for p in tri:
			st.set_color(col); st.add_vertex(p); faces.append(p)
	st.generate_normals()
	var mi := MeshInstance3D.new(); mi.mesh = st.commit(); mi.material_override = mat_roof
	add_child(mi)
	var cs := CollisionShape3D.new(); var sh := ConcavePolygonShape3D.new()
	sh.set_faces(faces); sh.backface_collision = true; cs.shape = sh
	body("roof").add_child(cs)
	_roof_sheet(x, h - 0.08, z, w + 1, 0.17, d + 1, col, mat_metal, cut)
	_roof_sheet(x, h - 0.22, z, w + 0.74, 0.13, d + 0.74, C("#62686a"), null, cut)
	if w >= d:
		var i := -a + 0.5
		while i < a:
			var f := minf(1.0, (a - absf(i)) / k)
			for s: float in [-1.0, 1.0]:
				beam(Vector3(x + i, h + 0.012, z + s * b), Vector3(x + i, h + r * f + 0.012, z + s * b * (1 - f)), 0.033, C("#a9afaa"), false, mat_metal)
			i += 0.52
	else:
		var i := -b + 0.5
		while i < b:
			var f := minf(1.0, (b - absf(i)) / k)
			for s: float in [-1.0, 1.0]:
				var start := Vector3(x + s * a, h + 0.012, z + i)
				var end := Vector3(x + s * a * (1 - f), h + r * f + 0.012, z + i)
				if cut and s > 0 and z+i >= HATCH_RECT.position.y and z+i <= HATCH_RECT.end.y:
					beam(start, start.lerp(end, inverse_lerp(start.x, end.x, HATCH_RECT.end.x)), 0.033, C("#a9afaa"), false, mat_metal)
					start = start.lerp(end, inverse_lerp(start.x, end.x, HATCH_RECT.position.x))
				beam(start, end, 0.033, C("#a9afaa"), false, mat_metal)
			i += 0.52

func pane(x: float, z: float, y: float, a: float, w := 1.84, h := 2.04, detail := true) -> void:
	var Cc := cos(a); var S := sin(a)
	var edge := C("#fffef6"); var trim := C("#d9d9ce")
	var lit := 1.0 if rnd() < 0.3 else 0.0
	var tone := rnd()
	var pb := func(dx: float, dy: float, off: float, W: float, H: float, D: float, col: Color, glass := false) -> void:
		var px := x + dx * Cc - off * S; var pz := z + dx * S + off * Cc
		if glass:
			box(px, y + dy, pz, W, H, D, col, a, mat_glass, false, 0, 0, Color(lit, tone, 0, 0))
		else:
			box(px, y + dy, pz, W, H, D, col, a, null, false)
	pb.call(0, 0, 0.025, w + 0.24, h + 0.25, 0.065, C("#b9bcb8"))
	pb.call(0, 0, 0.069, w + 0.13, h + 0.15, 0.065, edge)
	pb.call(0, 0, 0.109, w, h, 0.032, pick([C("#526b79"), C("#607887"), C("#435f70"), C("#6d8693"), C("#4b6573")]), true)
	pb.call(0, h * 0.349, 0.13, w, h * 0.29, 0.016, pick([C("#94adba"), C("#8ca9bb"), C("#819caa")]), true)
	pb.call(0, h * 0.2, 0.15, w, 0.085, 0.061, edge)
	pb.call(0, -h / 2 - 0.088, 0.14, w + 0.32, 0.095, 0.32, trim)
	if detail:
		for s: float in [-1.0, 1.0]: pb.call(w * s * 0.17, -h * 0.147, 0.15, 0.078, h * 0.7, 0.044, edge)
		if rnd() < 0.48: pb.call(0, h * 0.365, 0.168, w, 0.13, 0.024, C("#e3dbcc"))
		pb.call(0, -h * 0.446, 0.14, w, 0.15, 0.019, C("#475d63"))
	else:
		pb.call(0, -h * 0.147, 0.15, 0.075, h * 0.7, 0.044, edge)

func wing(x: float, z: float, w: float, d: float, h: float, r: float, front := 0, shell := false) -> void:
	plans.append([x, z, w, d, 0.0])
	solid(x, z, w, d, 0, h, "school_shell" if shell else "building")
	var plaster := C("#e6e2d4"); var trim := C("#d9d9ce")
	box(x, 0.29, z, w + 0.11, 0.58, d + 0.11, C("#a7a79c"))
	box(x, h - 0.44, z, w + 0.27, 0.22, d + 0.27, trim)
	hip(x, z, w, d, h, r, C("#7d8584"))
	var main_b := B
	if shell: B = B_shell
	box(x, h / 2, z, w, h, d, plaster, 0.0, mat_plaster)
	for side in 4:
		var a := side * PI / 2.0
		var len := d if side % 2 else w
		var depth := w if side % 2 else d
		var N := maxi(1, roundi((len - 1.55) / 2.62))
		if side == 0 and front: continue
		for i in N:
			var u := (i - (N - 1) / 2.0) * (len - 1.55) / N
			var ys: Array = [2.17, 6.12] if h > 7.5 else [h - 2.2]
			for y: float in ys:
				pane(x + u * cos(a) - depth / 2 * sin(a), z + u * sin(a) + depth / 2 * cos(a), y, a, 1.62, 1.94, false)
	B = main_b

func _school() -> void:
	# 4 крыла школы — оболочка в группе school_shell (поток «Школа» заменяет её своей с проёмами)
	wing(-3, 8, 50, 12, 8.57, 2.11, 1, true)
	wing(-23, -4.5, 10, 13, 8.5, 1.64, 0, true)
	wing(17.72, -8, 9.5, 20, 8.52, 1.61, 0, true)
	wing(9.8, -1.4, 6.5, 6.8, 6, 1.1, 0, true)
	wing(25.2, -23.6, 24, 10.4, 5.29, 1.56)
	wing(44.8, -28.5, 15.2, 22.8, 7.4, 2.66)
	var main_b := B
	B = B_shell
	for i in 18:
		if i == 15: continue
		var x := 14.95 + (i - 15) * 2.64
		for y: float in [2.22, 6.21]: pane(x, 14, y, 0, 1.8, 2.07)
	B = main_b
	var slate := C("#748086")
	for x: float in [-27.55, -18.25, -7.69, 2.87, 21.6]:
		box(x, 4.28, 14.065, 0.42, 7.95, 0.14, C("#eae8df"))
		beam(Vector3(x + 0.066, 0.42, 14.22), Vector3(x + 0.066, 8.22, 14.22), 0.119, slate, true, mat_metal)
		beam(Vector3(x + 0.066, 0.46, 14.22), Vector3(x + 0.066, 0.27, 14.52), 0.12, slate, true, mat_metal)
	var trim := C("#d9d9ce")
	for x: float in [-19.0, -3.0, 13.0]:
		box(x, 9.12, 12.48, 1.52, 0.94, 1.6, trim)
		box(x, 9.14, 13.3, 1.31, 0.77, 0.09, C("#50616a"))
		for j in 6: box(x, 8.87 + j * 0.11, 13.36, 1.25, 0.04, 0.05, slate)
		box(x, 9.65, 12.43, 1.79, 0.14, 2.14, C("#7d8584"), 0, mat_metal)
	_door(15, 14)
	# задняя дверь нашего крыла (откуда выбегают люди)
	B = B_shell
	box(-23, 1.25, -11.06, 1.5, 2.5, 0.12, C("#5b6a70"), 0, mat_metal)
	B = main_b
	box(-23, 2.65, -11.2, 2.2, 0.12, 0.6, C("#d9d9ce"))
	for i in 3: box(-23, 0.06 + i * 0.13, -11.4 - i * 0.3, 2.4, 0.13, 0.9 - i * 0.3, C("#b6b3a9"))
	sign_text("ШКОЛА №1", 15, 5.35, 14.62, 3.4, 0.55, C("#20517e"), Color.WHITE)

func _door(x: float, z: float) -> void:
	var edge := C("#fffef6"); var trim := C("#d9d9ce"); var plaster := C("#f3f1e7")
	for i in 4:
		box(x, 0.07 + i * 0.141, z + 1.68 - i * 0.32, 4.6, 0.15, 3.38 - i * 0.64, C("#b6b3a9"))
		solid(x, z + 1.68 - i * 0.32, 4.6, 3.38 - i * 0.64, 0, 0.145 + i * 0.141, "step")
	var main_b := B
	B = B_shell
	box(x, 1.91, z + 0.08, 2.35, 2.9, 0.19, C("#606f75"))
	for s: float in [-1.0, 1.0]:
		box(x + s * 0.544, 1.87, z + 0.195, 1.061, 2.63, 0.06, C("#7c8c92"), 0, mat_glass, true, 0, 0, Color(1, 0.5, 0, 0))
		box(x + s * 0.096, 1.67, z + 0.248, 0.044, 0.38, 0.09, C("#dfdfd8"), 0, mat_metal)
	B = main_b
	for s: float in [-1.0, 1.0]:
		box(x + s * 1.32, 2.24, z + 0.154, 0.33, 3.54, 0.35, edge)
		box(x + s * 1.32, 3.56, z + 0.33, 0.53, 0.52, 0.6, trim)
		box(x + s * 0.831, 4.77, z + 0.449, 1.96, 0.19, 1.45, edge, 0, null, true, 0, -s * 0.49)
	box(x, 3.59, z + 0.12, 2.13, 0.4, 0.12, C("#4a5b61"))
	box(x, 4.17, z + 0.399, 3.48, 0.33, 1.38, edge)
	for j in 14: box(x, 4.31 + j * 0.055, z + 0.25, 3.0 - j * 0.215, 0.07, 0.68, plaster)
	sign_text("БЛОК А", x - 3.28, 4.34, z + 0.2, 2.01, 0.64, C("#20517e"), Color.WHITE)

func _block_b() -> void:
	wing(-152, 11.7, 29.6, 13.7, 8.26, 1.82, 1)
	for i in range(-5, 6):
		for y: float in [2.18, 6.07]:
			if i or y > 4: pane(-152 + i * 2.52, 18.55, y, 0, 1.51, 1.88)
	box(-152, 1.92, 18.66, 2, 2.86, 0.21, C("#76949e"), 0, mat_glass, true, 0, 0, Color(1, 0.3, 0, 0))
	for i in 4:
		box(-152, 0.09 + i * 0.17, 21 - i * 0.33, 11, 0.18, 5 - i * 0.66, C("#b18c74"))
		solid(-152, 21 - i * 0.33, 11, 5 - i * 0.66, 0, 0.18 + i * 0.17, "step")
	var steel := C("#35474a")
	for s: float in [-1.0, 1.0]:
		box(-152 + s * 2.9, 4.49, 21, 6.04, 0.19, 5.86, C("#b74c3c"), 0, mat_metal, true, 0, -s * 0.16)
		for t: float in [19.0, 23.4]: beam(Vector3(-152 + s * 5, 0.7, t), Vector3(-152 + s * 5, 4, t), 0.15, steel, true, mat_metal)
		for i in 16: box(-152 + s * 5.1, 1.18, 18.7 + i * 0.3, 0.05, 1, 0.05, steel, 0, mat_metal)
		box(-152 + s * 5.1, 1.71, 21, 0.1, 0.1, 4.78, steel, 0, mat_metal)
	sign_text("БЛОК Б", -152, 3.41, 18.9, 2.2, 0.54, C("#147399"), Color.WHITE)

# ---------------- заборы

func fence(x: float, z: float, X: float, Z: float, h := 1.6, low := false) -> void:
	var l := Vector2(X - x, Z - z).length(); var n := ceili(l / (2.7 if low else 3.05)); var a := atan2(Z - z, X - x)
	var color := C("#f4f3e5") if low else C("#455554")
	var m: Material = mat_city if low else mat_metal
	solid((x + X) / 2, (z + Z) / 2, l, 0.07, a, h, "fence")
	for i in n + 1:
		var u := x + (X - x) * i / n; var w := z + (Z - z) * i / n; var dx := (X - x) / n; var dz := (Z - z) / n
		box(u, h * 0.51, w, 0.082, h * 1.02, 0.082, color, a, m)
		if i == n: break
		if low:
			beam(Vector3(u, 0.09, w), Vector3(u + dx, h, w + dz), 0.044, color, false)
			beam(Vector3(u, h, w), Vector3(u + dx, 0.09, w + dz), 0.044, color, false)
		else:
			for j in range(1, 14):
				box(u + dx * j / 14.0, h * 0.51, w + dz * j / 14.0, 0.029, h * 0.91, 0.029, color, a, m, false)
	for y in [h, 0.11]: box((x + X) / 2, y, (z + Z) / 2, l, 0.063, 0.06, color, a, m)

func breach_fence(x: float, z: float, X: float, Z: float, h := 1.6, start_span := 25, end_span := 28) -> void:
	var l := Vector2(X - x, Z - z).length(); var n := ceili(l / 3.05); var a := atan2(Z - z, X - x)
	var px := func(i: float) -> float: return x + (X - x) * i / n
	var pz := func(i: float) -> float: return z + (Z - z) * i / n
	fence(x, z, px.call(start_span), pz.call(start_span), h)
	fence(px.call(end_span), pz.call(end_span), X, Z, h)
	var mat := StandardMaterial3D.new(); mat.albedo_color = C("#455554"); mat.metallic = 0.6; mat.roughness = 0.45
	var root := Node3D.new(); root.name = "Breach"; add_child(root)
	for i in range(start_span, end_span):
		var u: float = px.call(i); var w: float = pz.call(i); var u2: float = px.call(i + 1); var w2: float = pz.call(i + 1)
		var sl := Vector2(u2 - u, w2 - w).length()
		var sp := BreachSpan.new(); sp.name = "Span%d" % i
		sp.collision_layer = 1; sp.collision_mask = 0
		sp.transform = Transform3D(Basis(Vector3.UP, -a), Vector3((u + u2) / 2, 0, (w + w2) / 2))
		var parts: Array = [[-sl / 2, h * 0.51, 0.082, h * 1.02, 0.082]]
		if i == end_span - 1: parts.append([sl / 2, h * 0.51, 0.082, h * 1.02, 0.082])
		for j in range(1, 14): parts.append([-sl / 2 + sl * j / 14.0, h * 0.51, 0.029, h * 0.91, 0.029])
		parts.append([0.0, h, sl, 0.063, 0.06]); parts.append([0.0, 0.11, sl, 0.063, 0.06])
		for pp: Array in parts:
			var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = Vector3(pp[2], pp[3], pp[4])
			mi.mesh = bm; mi.material_override = mat; mi.position = Vector3(pp[0], pp[1], 0); sp.add_child(mi)
		var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(sl, h, 0.07)
		cs.shape = sh; cs.position = Vector3(0, h / 2, 0); sp.add_child(cs)
		root.add_child(sp); breach_spans.append(sp)

func _fences() -> void:
	for f: Array in [[-78, 29, 12.9, 32], [17.1, 32, 53, 33], [53, 33, 55, -6], [55, -12, 55, -54], [-75, -60, -77, 17], [-77, 21, -78, 29], [-185, 24, -154, 25], [-150, 25, -118, 25], [-118, 25, -115, -48], [-185, 24, -183, -50], [-183, -50, -115, -48]]:
		fence(f[0], f[1], f[2], f[3])
	breach_fence(55, -54, -75, -60, 1.6, 25, 28)
	for f: Array in [[-96, 31, -80, 33], [-80, 33, -25, 35], [-25, 35, 12.7, 36.1], [17.4, 36.2, 50, 37.5], [-185, 29, -155, 29.5], [-149, 29.5, -115, 30.5]]:
		fence(f[0], f[1], f[2], f[3], 0.58, true)

func open_breach() -> void:
	if breach_open: return
	breach_open = true
	for i in breach_spans.size():
		var sp := breach_spans[i]
		sp.knock(1.0 if sp.global_transform.basis.z.z > 0.0 else -1.0)
	if has_node("/root/Sfx"): get_node("/root/Sfx").play_at("fence", marker("Breach").global_position, 2.0)
	var nav := get_node_or_null("Navigation") as NavigationRegion3D
	if nav and ResourceLoader.exists(NAV_OPEN):
		nav.navigation_mesh = load(NAV_OPEN)
	breach_opened.emit()

func breach_is_open() -> bool:
	return breach_open

# ---------------- стадион и спортплощадки

func marking(x: float, z: float, X: float, Z: float) -> void:
	line(x, z, X, Z, 0.117, C("#fffbea"), 0.069)

func rect(x: float, z: float, w: float, d: float) -> void:
	for s: float in [-1.0, 1.0]:
		marking(x - w / 2, z + s * d / 2, x + w / 2, z + s * d / 2)
		marking(x + s * w / 2, z - d / 2, x + s * w / 2, z + d / 2)

func circle(x: float, z: float, r: float) -> void:
	for i in 44:
		var a := TAU * i / 44.0; var b := a + TAU / 44.0
		marking(x + cos(a) * r, z + sin(a) * r, x + cos(b) * r, z + sin(b) * r)

func _stadium() -> void:
	var white := C("#fffbea"); var steel := C("#35474a"); var edge := C("#fffef6")
	ground(-33, -30, 82, 51, C("#6e7471"), 0.019, 0, 1)
	ground(-52, 7, 43, 20, C("#a49c86"), 0.018, 0, 4)
	var pm := PlaneMesh.new(); pm.size = Vector2(80, 40)
	var trk := MeshInstance3D.new(); trk.mesh = pm; trk.name = "Track"
	var sm := ShaderMaterial.new(); sm.shader = load("res://assets/env/stadium.gdshader"); trk.material_override = sm
	sm.set_shader_parameter("tex_on", 1.0 if assets_ok else 0.0)
	if assets_ok:
		sm.set_shader_parameter("grass_ar", load(TEX + "grass_albedo_rough.png"))
		sm.set_shader_parameter("rubber_ar", load(TEX + "rubber_albedo_rough.png"))
		sm.set_shader_parameter("rubber_n", load(TEX + "rubber_normal.jpg"))
	trk.position = Vector3(-33, 0.044, -30); trk.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	get_node("Ground").add_child(trk)
	# футбольное поле на всё внутреннее поле стадиона (центр -33, -30), без баскетбола внутри дорожки
	var fx := -33.0; var fz := -30.0; var hl := 28.0; var hw := 14.0
	ground(-52, 7, 39, 15, C("#b4604d"), 0.032, 0, 3)
	rect(fx, fz, hl * 2, hw * 2); marking(fx, fz - hw, fx, fz + hw); circle(fx, fz, 4.6); circle(fx, fz, 0.15)
	for s: float in [-1.0, 1.0]:
		var gx := fx + s * hl
		rect(gx - s * 4.0, fz, 8.0, 17.0)
		rect(gx - s * 1.5, fz, 3.0, 8.0)
		circle(gx - s * 6.0, fz, 0.15)
		for i in 9:
			var a0 := -1.05 + 2.1 * i / 9.0; var a1 := -1.05 + 2.1 * (i + 1) / 9.0
			var cx := gx - s * 6.0
			if absf(cos(a0)) * 4.0 > 1.9: marking(cx - s * cos(a0) * 4.0, fz + sin(a0) * 4.0, cx - s * cos(a1) * 4.0, fz + sin(a1) * 4.0)
		# ворота 5 × 2.2 м, сетка назад от линии
		var gw := 2.5; var gh := 2.2; var dp := 1.6
		for z: float in [fz - gw, fz + gw]:
			solid(gx, z, 0.12, 0.12, 0, gh, "post")
			beam(Vector3(gx, 0, z), Vector3(gx, gh, z), 0.115, white, true, mat_metal)
			beam(Vector3(gx, gh, z), Vector3(gx + dp * s, 0.14, z), 0.078, white, true, mat_metal)
			for j in range(1, 11): beam(Vector3(gx, gh - j * 0.19, z), Vector3(gx + s * dp * j / 11, gh - j * 0.19, z), 0.022, white, false)
		for j in range(1, 26): beam(Vector3(gx, gh, fz - gw + j * gw * 2.0 / 26.0), Vector3(gx + s * dp, 0.13, fz - gw + j * gw * 2.0 / 26.0), 0.022, white, false)
		beam(Vector3(gx, gh, fz - gw), Vector3(gx, gh, fz + gw), 0.127, white, true, mat_metal)
		beam(Vector3(gx + s * dp, 0.13, fz - gw), Vector3(gx + s * dp, 0.13, fz + gw), 0.05, white, false, mat_metal)
		# угловые флажки
		for z: float in [fz - hw, fz + hw]:
			beam(Vector3(gx, 0, z), Vector3(gx, 1.5, z), 0.035, C("#e9e4d0"), false, mat_metal)
			box(gx + s * 0.18, 1.36, z, 0.34, 0.24, 0.01, C("#e0b52a"), 0, null, false)
	# турники
	for a: float in [-67.0, -58.0, -49.0, -41.0]:
		solid(a + 2.55, 6, 5.2, 0.11, 0, 2.56, "bars"); solid(a + 1.3, 9.34, 2.7, 0.82, 0, 1.32, "bars")
		for t in 4:
			box(a + t * 1.7, 1.28, 6, 0.106, 2.56, 0.106, steel, 0, mat_metal)
			if t < 3: box(a + t * 1.7 + 0.85, 2.49 - t * 0.25, 6, 1.7, 0.086, 0.086, C("#e6a83a"), 0, mat_metal)
		for z: float in [9.0, 9.68]:
			for i: float in [0.0, 2.6]: box(a + i, 0.66, z, 0.1, 1.32, 0.1, steel, 0, mat_metal)
			box(a + 1.3, 1.32, z, 2.7, 0.107, 0.1, C("#eab04d"), 0, mat_metal)

func bench(x: float, z: float, s := 1.0) -> void:
	var steel := C("#35474a")
	var b := cover_body(x, z, 2.24, 1.04, 0.62, 0, "Bench")
	b.add_to_group("bench")
	if assets_ok and ResourceLoader.exists(BENCH):
		# две скамейки Poly Haven (painted_wooden_bench, CC0) рядом = длина скамейки из kvartal-12
		var ps: PackedScene = load(BENCH)
		for u: float in [-0.6, 0.6]:
			var m: Node3D = ps.instantiate()
			m.position = Vector3(u, 0, 0.0)
			m.rotation.y = 0.0 if s > 0 else PI
			b.add_child(m)
		return
	for u: float in [-0.93, 0.93]:
		box(x + u, 0.25, z, 0.11, 0.47, 0.47, steel, 0, mat_metal)
		box(x + u, 0.63, z + 0.25 * s, 0.084, 0.8, 0.08, steel, 0, mat_metal)
	for j in 3:
		box(x, 0.48, z + j * 0.17 - 0.17, 2.34, 0.08, 0.146, C("#bc743f"))
		box(x, 0.65 + j * 0.17, z + 0.277 * s, 2.34, 0.14, 0.07, C("#b96b38"))

func _yard() -> void:
	for x: float in [-23.0, 4.0, 29.0]: bench(x, 19, -1)
	for x: float in [-40.0, -31.0, -21.0, -11.0]: bench(x, -5.5)
	leaf_card = card_mesh != null; cur_leaf = mat_leaf_broad
	# клумбы у входа
	for x: float in [11.5, 18.5]:
		solid(x, 22, 1.35, 5.8, 0, 0.32, "planter")
		box(x, 0.16, 22, 1.35, 0.26, 5.8, C("#eeeae0"))
		box(x, 0.292, 22, 1.21, 0.06, 5.62, C("#4a3527"))
		for i in 105:
			var u := x + range_f(-0.54, 0.54); var z := range_f(19.34, 24.66)
			crown(u, 0.414, z, 0.36, 0.35, FOREST)
			B.add(orb_mesh, mat_leaf, Transform3D(Basis.from_euler(Vector3(0, rnd() * 6, 0)) * Basis.from_scale(Vector3(0.2, 0.18, 0.19)), Vector3(u, range_f(0.55, 0.69), z)),
				pick([C("#f55940"), C("#ffb536"), C("#ffe1a4"), C("#de4031")]), false)
	leaf_card = false
	# газон перед школой: трава и цветы
	for i in 2900:
		var x := range_f(-80, 52); var z := range_f(17, 32)
		if absf(x - 15) < 2.2 or z > 31 + x * 0.03: continue
		var size := range_f(0.07, 0.35)
		for j in 3:
			B.add(orb_mesh, mat_leaf, Transform3D(Basis.from_euler(Vector3(0.1, rnd() * 3, j * 0.51 - 0.46)) * Basis.from_scale(Vector3(0.058, size, 0.069)), Vector3(x + 0.095 * j, 0.04 + size * 0.28, z)),
				pick([C("#699534"), C("#85a936"), C("#bed263"), C("#739432")]), false)
		if i % 8 == 1:
			B.add(orb_mesh, mat_leaf, Transform3D(Basis.from_scale(Vector3(0.114, 0.083, 0.114)), Vector3(x + 0.1, size * 0.8, z)), pick([C("#fff5cf"), C("#ffd043")]), false)

# ---------------- дома квартала (OSM)

func house(x: float, z: float, w: float, d: float, a: float, f: int, paint: Array = []) -> void:
	var h := f * 3.08 + 0.45; var Cc := cos(a); var S := sin(a)
	var col: Color = pick([C("#d8b78d"), C("#bbae99"), C("#a88464"), C("#d9c8a8"), C("#91adba"), C("#93b6ad"), C("#cab39e"), C("#b7845e"), C("#d6d4be")])
	var top: Color = pick([C("#8b9191"), C("#8b9293"), C("#705d52"), C("#903f36"), C("#53779b"), C("#69757c")])
	var panel := f >= 2
	if panel:
		col = pick([C("#c9c6bb"), C("#b9bdb9"), C("#d3cbb8"), C("#aeb7bb")])
	# Выбор штатных цветов выше сохраняет последовательность rng для всего района.
	if paint.size() == 2:
		col = C(paint[0])
		if not panel and paint[1] != "":
			top = C(paint[1])
	var seed := rnd() * 100.0
	house_log.append([col.to_html(false), top.to_html(false), seed, rng_seed])
	var bxf := func(u: float, y: float, t: float) -> Vector3: return Vector3(x + u * Cc - t * S, y, z + t * Cc + u * S)
	solid(x, z, w, d, a, h, "building")
	plans.append([x, z, w, d, a])
	var flags := 1 | 2 if panel else 4
	var cust := Color(2.4 if not panel else 2.7, 3.08, seed, flags)
	var wall_mat: ShaderMaterial = mat_facade_panel if panel else (mat_brick if seed < 30.0 else mat_facade)
	box(x, h / 2, z, w, h, d, col, a, wall_mat, true, 0, 0, cust)
	box(x, 0.26, z, w + 0.1, 0.52, d + 0.1, C("#817973"), a)
	var rise := minf(2.94, d * 0.29)
	if panel:
		rise = 0.0
		box(x, h + 0.35, z, w + 0.2, 0.7, d + 0.2, col.darkened(0.1), a)
		box(x, h + 0.72, z, w + 0.3, 0.06, d + 0.3, C("#62686a"), a, mat_metal)
		# балконы на длинных сторонах
		var cols := maxi(1, floori((w - 1.2) / 2.7))
		for s: float in [-1.0, 1.0]:
			for c in cols:
				if c % 2: continue
				var u := (c - (cols - 1) / 2.0) * 2.7
				for fl in range(1, f):
					var p: Vector3 = bxf.call(u, fl * 3.08 + 0.45, s * (d / 2 + 0.55))
					box(p.x, p.y, p.z, 2.3, 0.14, 1.1, C("#a7a59d"), a)
					var q: Vector3 = bxf.call(u, fl * 3.08 + 0.95, s * (d / 2 + 1.07))
					box(q.x, q.y, q.z, 2.3, 0.9, 0.06, pick([C("#a7a59d"), C("#8e9a92"), C("#b5a58d")]), a)
		return
	var rx := Transform3D(Basis(Vector3.UP, -a), Vector3(x, h, z))
	B.add(gable_roof_mesh, mat_roof, Transform3D(rx.basis * Basis.from_scale(Vector3(w + 0.93, rise, d + 0.83)), rx.origin + Vector3(0, 0.05, 0)), top)
	B.add(gable_wall_mesh, wall_mat, Transform3D(rx.basis * Basis.from_scale(Vector3(w, rise * 0.97, d)), rx.origin), col)
	var ch: Vector3 = bxf.call(-w * 0.23, h + rise * 0.6 + 0.4, 0.79)
	box(ch.x, ch.y, ch.z, 0.65, 1.56, 0.65, C("#94695a"), a, mat_brick)
	# крыша как выпуклая форма для пуль и прыжков
	var cs := CollisionShape3D.new(); var sh := ConvexPolygonShape3D.new()
	var pts := PackedVector3Array()
	for v in [Vector3(-0.5, 0, -0.5), Vector3(0.5, 0, -0.5), Vector3(-0.5, 0, 0.5), Vector3(0.5, 0, 0.5), Vector3(-0.5, 1, 0), Vector3(0.5, 1, 0)]:
		pts.append(rx * (Vector3(v.x * (w + 0.93), v.y * rise, v.z * (d + 0.83))))
	sh.points = pts; cs.shape = sh; body("roof").add_child(cs)

func _houses() -> void:
	var use_colors: bool = HouseColors.COLORS.size() == Blocks.BLOCKS.size()
	for i in Blocks.BLOCKS.size():
		var q: Array = Blocks.BLOCKS[i]
		var paint: Array = HouseColors.COLORS[i] if use_colors else []
		house(q[0], q[1], q[2], q[3], q[4], int(q[5]), paint)

# ---------------- деревянные заборы, столбы, провода

func boards(x: float, z: float, X: float, Z: float) -> void:
	var a := atan2(Z - z, X - x); var l := Vector2(X - x, Z - z).length(); var n := ceili(l / 17.0)
	solid((x + X) / 2, (z + Z) / 2, l, 0.16, a, 1.85, "fence")
	for i in n:
		var col: Color = pick([C("#9d8870"), C("#71929c"), C("#99a6a3"), C("#884b40"), C("#938476"), C("#738d79"), C("#a39f8c")])
		var u := x + (X - x) * (i + 0.5) / n; var t := z + (Z - z) * (i + 0.5) / n
		box(u, 0.9, t, l / n, 1.8, 0.126, col, a)
		box(u, 1.81, t, l / n, 0.07, 0.21, C("#6f706b"), a)
		for j in range(-3, 4):
			box(u + cos(a) * j * l / n / 7, 0.97, t + sin(a) * j * l / n / 7, 0.11, 1.94, 0.2, C("#625e51"), a)

func pole(x: float, z: float, s := false) -> void:
	var steel := C("#35474a")
	beam(Vector3(x, 0, z), Vector3(x, 8.98, z), 0.238, C("#817569"))
	box(x, 8.49, z, 0.125, 0.139, 2.21, steel, 0, mat_metal)
	for i: float in [-0.88, 0.0, 0.88]: box(x, 8.7, z + i, 0.16, 0.27, 0.16, C("#434543"))
	if s:
		beam(Vector3(x, 6.99, z), Vector3(x + 2.33, 0, z), 0.22, C("#897768"))
		beam(Vector3(x, 7.5, z), Vector3(x, 8.23, z + 2.09), 0.1, C("#748086"), true, mat_metal)
		box(x, 8.2, z + 2.04, 0.41, 0.19, 0.84, C("#687980"), 0, mat_metal)
	solid(x, z, 0.26, 0.26, 0, 9, "post")

func _poles() -> void:
	for q: Array in [[-96, 52, 43, 56.5], [62, 58, 190, 63], [68, 39, 171, 43], [68, 39, 69, -55], [-94, 52, -98, 150], [-87, -81, 42, -77], [-90, -80, -86, -175], [-114, 51, -221, 47], [-114, 51, -119, 144], [-186, -58, -114, -55], [46, 76, 47, 149], [-94, 150, 47, 149], [69, -54, 190, -49]]:
		boards(q[0], q[1], q[2], q[3])
	for side in [0, 1]:
		var x := -181.0
		while x <= 154.0:
			var zz := func(v: float) -> float: return -76 + v * 0.036 if side else 37.83 + v * 0.029
			pole(x, zz.call(x), not side)
			if x < 150:
				for j: float in [-0.88, 0.0, 0.88]:
					for i in 8:
						var a := x + i * 33.5 / 8; var b := a + 33.5 / 8
						var y0 := 8.73 - 0.73 * sin(i * PI / 8); var y1 := 8.73 - 0.73 * sin((i + 1) * PI / 8)
						beam(Vector3(a, y0, zz.call(a) + j), Vector3(b, y1, zz.call(b) + j), 0.026, C("#34383a"), false)
			x += 33.5

# ---------------- машины во дворе (статика)

func car(x: float, z: float, a: float, col: Color) -> void:
	var Cc := cos(a); var S := sin(a)
	var cb := cover_body(x, z, 1.91, 1.6, 4.46, a, "ParkedCar")
	cb.add_to_group("parked_car")
	if assets_ok and ResourceLoader.exists(CAR_MODEL):
		# ВАЗ-2107 (модель из открытого репозитория discover3d/FeliksNovoselskyi__Godot-3d-car), кузов перекрашен
		var h := fit_model(CAR_MODEL, cb, Vector3(1.85, 1.6, 4.4))
		h.rotation.y = PI if rnd() < 0.5 else 0.0
		_recolor(h, col)
		return
	var b := func(u: float, y: float, t: float, w: float, h: float, d: float, k: Color, m: Material = null) -> void:
		box(x + u * Cc - t * S, y, z + u * S + t * Cc, w, h, d, k, a, m)
	var paint := mat_metal
	b.call(0, 0.72, 0, 1.85, 0.62, 4.4, col, paint)
	b.call(0, 1.24, 0.06, 1.66, 0.6, 2.6, C("#22313a"), mat_glass)
	b.call(0, 1.57, 0.06, 1.7, 0.08, 2.55, col, paint)
	for s: float in [-1.0, 1.0]:
		b.call(s * 0.84, 1.24, 0.06, 0.06, 0.55, 0.1, col, paint)
		for t: float in [-1.0, 1.0]:
			var p := Vector3(x + s * 0.86 * Cc - t * 1.37 * S, 0.36, z + s * 0.86 * S + t * 1.37 * Cc)
			var ax := Vector3(Cc, 0, S)
			beam(p - ax * 0.12, p + ax * 0.12, 0.72, C("#1b1f21"))
			beam(p + ax * 0.12, p + ax * 0.125, 0.4, C("#9aa0a0"), false, mat_metal)
			b.call(s * 0.61, 0.82, t * 2.21, 0.42, 0.16, 0.05, C("#fffbea") if t < 0 else C("#bb3830"))
		b.call(0, 0.48, 2.21 * s, 1.8, 0.17, 0.1, C("#384248"), paint)
		b.call(0, 0.66, 2.23 * s, 0.52, 0.12, 0.05, C("#fffbea"))

## Перекрасить красные материалы кузова в цвет машины
func _recolor(n: Node, col: Color) -> void:
	for c in n.get_children(): _recolor(c, col)
	if n is MeshInstance3D:
		var mi := n as MeshInstance3D
		for i in mi.mesh.get_surface_count():
			var m := mi.get_active_material(i) as BaseMaterial3D
			if m and m.albedo_color.r > 0.45 and m.albedo_color.g < 0.25 and m.albedo_color.b < 0.25:
				var d: BaseMaterial3D = m.duplicate()
				d.albedo_color = col; d.metallic = 0.1; d.roughness = 0.45
				mi.set_surface_override_material(i, d)

func _cars() -> void:
	for x: float in [-19.0, -16.0, -10.0, -7.0, 26.0, 30.0, 33.0, 40.0, 45.0]:
		car(x, 40.4 + x * 0.033, range_f(0.025, 0.24), pick([C("#e8e6dc"), C("#d8c9a0"), C("#8e2a22"), C("#3d6b4a"), C("#2b485c"), C("#6f757b"), C("#c9a640"), C("#93433d")]))

# ---------------- деревья

const FOREST := ["#477c38", "#619339", "#779e39", "#92af43", "#54832f", "#739930", "#87a839"]
const LIME := ["#8eaa3d", "#a7bc46", "#a2b742", "#c8c851", "#86a639"]

func crown(x: float, y: float, z: float, w: float, h: float, pal: Array, large := false) -> void:
	var col := C(pick(pal))
	var bas := Basis.from_euler(Vector3(rnd() * 0.56, rnd() * 6, rnd() * 0.5)) * Basis.from_scale(Vector3(w, h, w * range_f(0.71, 1.15)))
	if leaf_card and card_mesh:
		if large:  # плотная тёмная сердцевина кроны, чтобы не просвечивало небо
			B.add(ball_mesh, mat_leaf, Transform3D(bas.scaled(Vector3(0.62, 0.62, 0.62)), Vector3(x, y, z)), col.darkened(0.25), true)
		B.add(card_mesh, cur_leaf, Transform3D(bas.scaled(Vector3(1.35, 1.35, 1.35)), Vector3(x, y, z)), col, true)
		return
	B.add(ball_mesh if large else orb_mesh, mat_leaf, Transform3D(bas, Vector3(x, y, z)), col, true)

func tree(x: float, z: float, h: float, birch := true, detail := 1) -> void:
	var w := h * range_f(0.195, 0.31); var dx := range_f(-0.09, 0.09) * h
	var pal: Array = LIME if rnd() < 0.34 else FOREST
	solid(x, z, maxf(0.25, h * 0.028), maxf(0.25, h * 0.028), 0, h * 0.74, "tree")
	var bark := C("#e9e5d3") if birch else C("#6a5643")
	leaf_card = card_mesh != null
	cur_leaf = mat_leaf_birch if birch else mat_leaf_broad
	beam(Vector3(x, 0, z), Vector3(x + dx * 0.35, h * 0.39, z), h * 0.034, bark, true, mat_bark)
	beam(Vector3(x + dx * 0.35, h * 0.39, z), Vector3(x + dx, h * 0.87, z), h * 0.017, bark, true, mat_bark)
	if detail and birch:
		for j in 16:
			var y := range_f(0.13, 0.38 * h)
			box(x + dx * y / h, y, z, h * 0.035, range_f(0.034, 0.157), h * 0.033, C("#4e4a40"), rnd() * 4, null, false, range_f(-0.22, 0.22))
	if detail:
		for j in 7:
			var a := j * 2.4; var r := w * range_f(0.48, 0.82); var y := range_f(0.48, 0.72) * h
			beam(Vector3(x + dx * 0.31, 0.36 * h, z), Vector3(x + dx * 0.5 + r * cos(a), y, z + r * sin(a)), h * 0.011, C("#c6bb9e") if birch else bark)
	if not detail:
		crown(x + dx, h * 0.68, z, w * 2.26, h * 0.7, pal, true)
		return
	crown(x + dx, h * 0.715, z, w * 1.6, h * 0.62, pal, true)
	for i in 21:
		var a := i * 2.4; var y := range_f(0.45, 0.91)
		var r := w * range_f(0.46, 0.94) * sqrt(maxf(0.0, 1 - pow((y - 0.59) * 2.1, 2)))
		var xx := x + dx * y + cos(a) * r; var zz := z + sin(a) * r
		crown(xx, y * h, zz, w * range_f(0.72, 1.29), h * range_f(0.18, 0.36), FOREST if y < 0.58 else pal, i % 3 == 1)
		if Vector2(x, z).length() < 95 or absf(x + 152) < 29:
			for k in 4:
				var b := a + range_f(-1.6, 1.6)
				crown(xx + cos(b) * w * 0.42, y * h + range_f(-0.125, 0.124) * h, zz + sin(b) * w * 0.42, w * range_f(0.22, 0.54), h * range_f(0.08, 0.19), pal)

func shrub(x: float, z: float, s: float) -> void:
	leaf_card = card_mesh != null; cur_leaf = mat_leaf_broad
	for j in 7:
		crown(x + range_f(-0.65, 0.65) * s, range_f(0.26, 0.52) * s, z + range_f(-0.32, 0.32) * s, s * range_f(0.55, 1.03), range_f(0.65, 1.05) * s, FOREST)

func _trees() -> void:
	for q: Array in [[-12, 26, 15], [-15, 25, 14], [-33, 25, 12], [-41, 26, 14], [-52, 26, 15], [-59, 24, 11], [-69, 24, 13], [38, 24, 13], [40, 22, 12], [41, 3, 12], [51, -1, 14], [-86, 15, 10], [-176, 20, 14], [-139, 21, 13], [-128, 17, 12], [-163, 21, 11], [-133, -18, 15], [-120, -35, 15], [-149, -17, 14], [-180, -25, 13], [66, 9, 14], [69, 28, 11], [-8, 54, 13], [12, 55, 15], [45, 56, 11], [-63, 53, 12], [-80, 51, 11]]:
		tree(q[0], q[1], q[2])
	for j in 39: tree(range_f(-183, -119), range_f(-50, -4), range_f(7, 17), rnd() < 0.7, int(j % 3 == 0))
	if build_far:
		var x := -210.0
		while x < 216.0:
			tree(x, 180 + x * 0.035, range_f(7, 11), false, 0); x += 8.0
		for i in 395:
			var tx := range_f(-276, 268); var tz := range_f(-244, 250)
			if (tx > -195 and tx < 66 and absf(tz) < 80) or absf(tx - 57) < 6 or absf(tx + 102) < 8 or absf(tz - 46) < 8 or absf(tz + 71) < 8 or absf(tz - 182) < 31: continue
			var inside := false
			for p: Array in plans:
				if absf(tx - p[0]) < p[2] * 0.5 and absf(tz - p[1]) < p[3] * 0.5: inside = true; break
			if inside: continue
			tree(tx, tz, range_f(7, 18), rnd() > 0.46, int(Vector2(tx, tz).length() < 125))
	for x in [-69, -63, -57, -52, -45, -40, -36, -31, -27, -21, -17, -14, -10, -5, -2, 4, 9, 21, 24, 31, 35, 39, 45, 48]:
		shrub(x, range_f(27, 29.5), range_f(0.52, 1.36))
	for i in 5:
		for j in 4: shrub(24 + i * 2.33, 20 + j * 1.97, 0.58)
	for j in 40: shrub(-81.5, range_f(-54, 12), range_f(0.86, 1.88))
	tree(5.7, 24.3, 10.7, true)
	tree(22.6, 22.5, 11.6, true)

# ---------------- пожарная лестница на восточном свесе нашей крыши

func roof_height(x: float, z: float) -> float:
	var q := ROOF
	var u: float = q.a - absf(x - q.x); var v: float = q.b - absf(z - q.z)
	if u < -1e-6 or v < -1e-6: return -INF
	return q.h + q.r * maxf(0.0, minf(u / q.a, v / q.k) if q.a < q.b else minf(u / q.k, v / q.b))

func _fire_escape() -> void:
	var top := LADDER_TOP; var half := 0.515; var wall := 0.84; var exit_depth := 1.34
	var frame := Transform3D(Basis(Vector3.UP, -PI / 2), Vector3(LADDER_X, 0, LADDER_Z))
	var oxide := Color.hex(0x963b24ff); var painted := Color.hex(0xc85327ff); var iron := Color.hex(0x405057ff)
	var rust := Color.hex(0x733523ff); var wear := Color.hex(0xb7a794ff); var amber := Color.hex(0xe49232ff)
	var rod := func(a: Vector3, b: Vector3, r: float, col: Color) -> void: beam(frame * a, frame * b, r * 2.0, col, true, mat_rust)
	var plate := func(x: float, y: float, z: float, w: float, h: float, d: float, col: Color) -> void:
		box_q(frame * Transform3D(Basis(), Vector3(x, y, z)), w, h, d, col, mat_rust)
	for side: float in [-1.0, 1.0]:
		var sx := side * half
		plate.call(sx, top * 0.5 + 0.084, 0, 0.078, top + 0.04, 0.09, oxide)
		plate.call(sx, top * 0.5 + 0.084, -0.046, 0.054, top + 0.032, 0.006, painted)
		for h: float in [0.38, 1.65, 3.38, 4.86, 6.38, 7.89]:
			plate.call(sx, h, wall - 0.022, 0.184, 0.314, 0.045, iron)
			plate.call(sx, h, wall / 2, 0.068, 0.084, wall, oxide)
			rod.call(Vector3(sx, h - 0.28, wall - 0.02), Vector3(sx, h, 0.13), 0.029, rust)
		var prev := Vector3(sx, top, 0)
		for i in 11:
			var ang := i * PI / 20
			var nxt := Vector3(sx, top + 0.85 + 0.26 * sin(ang), 0.26 * (1 - cos(ang)))
			rod.call(prev, nxt, 0.046, painted); prev = nxt
		var end := Vector3(sx, top + 1.19, exit_depth - 0.21)
		rod.call(prev, end, 0.045, painted)
		var wend: Vector3 = frame * end
		rod.call(end, Vector3(sx, roof_height(wend.x, wend.z), end.z), 0.044, oxide)
		plate.call(sx, top + 0.03, 0, 0.107, 0.14, 0.112, amber)
	for i in range(1, 29):
		var h := i * top / 28.0
		rod.call(Vector3(-half, h, 0), Vector3(half, h, 0), 0.027, iron)
		rod.call(Vector3(-0.37, h + 0.003, -0.002), Vector3(0.37, h + 0.003, -0.002), 0.028, amber if i % 5 == 1 else wear)
	var cage := func(t: float, h: float) -> Vector3: return Vector3(0.68 * cos(t), h, -0.025 - 0.98 * sin(t))
	for h: float in [2.55, 3.91, 5.27, 6.63, 7.99, 8.96]:
		for j in 18:
			rod.call(cage.call(j * PI / 18, h), cage.call((j + 1) * PI / 18, h), 0.023, amber if h == 2.55 else oxide)
		for side: float in [-1.0, 1.0]: plate.call(side * 0.594, h, 0, 0.207, 0.059, 0.057, oxide)
	for k in range(1, 6): rod.call(cage.call(k * PI / 6, 2.55), cage.call(k * PI / 6, 8.96), 0.015, oxide)
	var lx := -0.87
	for h: float in [2.93, 7.42]:
		plate.call(lx, h, wall - 0.25, 0.13, 0.13, 0.16, iron)
		plate.call(lx, h, wall - 0.51, 0.09, 0.084, 0.51, iron)
		plate.call(lx, h, wall - 0.71, 0.43, 0.064, 0.24, iron)
	# столкновения: боковины и поручни
	for side: float in [-1.0, 1.0]:
		var w := frame * Vector3(side * half, 0, 0)
		solid(w.x, w.z, 0.09, 0.08, 0, top + 0.86, "ladder")
	# зона лазания для игрока
	var area := Area3D.new(); area.name = "Ladder"; area.add_to_group("ladder")
	area.collision_layer = 0; area.collision_mask = 8
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(1.0, top + 1.4, 1.1)
	cs.shape = sh; area.add_child(cs)
	area.position = Vector3(LADDER_X + 0.45, (top + 1.4) / 2.0, LADDER_Z)
	area.set_meta("bottom", Vector3(LADDER_X + 0.55, 0, LADDER_Z))
	area.set_meta("top", Vector3(LADDER_X, top, LADDER_Z))
	area.set_meta("exit", Vector3(LADDER_X - exit_depth, roof_height(LADDER_X - exit_depth, LADDER_Z), LADDER_Z))
	area.set_meta("facing", Vector3.LEFT)
	add_child(area)

# ---------------- крыша нашего крыла: вентшахты, будка выхода, складированный материал
# Свободно оставлено: круг r 4 у YarikDrop (раскладное укрытие Ярика), восточная полоса
# у лестницы / винтовки / ящика с пулемётом и люк потока «Школа» (-18.95, -1.65).

func _roof_span(x: float, z: float, w: float, d: float) -> Vector2:
	var lo := INF; var hi := -INF
	for sx: float in [-0.5, 0.0, 0.5]:
		for sz: float in [-0.5, 0.0, 0.5]:
			var h := roof_height(x + sx * w, z + sz * d)
			lo = minf(lo, h); hi = maxf(hi, h)
	return Vector2(lo - 0.06, hi)

func _roof_block(x: float, z: float, w: float, d: float, above: float, col: Color, mat: Material, nm: String) -> float:
	var r := _roof_span(x, z, w, d)
	var top := r.y + above; var h := top - r.x
	box(x, r.x + h * 0.5, z, w, h, d, col, 0, mat)
	var b := cover_body(x, z, w, h, d, 0, nm); b.position.y = r.x
	return top

func _roof_props() -> void:
	var brick := C("#8a4b3a"); var cap := C("#9a9a92"); var dark := C("#1d2326"); var tin := C("#6d7a7f")
	var wood := C("#6b5236"); var felt := C("#2a2c2e")
	# вентшахты (кирпич, бетонный оголовок, продухи)
	for v: Array in [[-25.3, -2.4, 1.5, 0.9, 1.45], [-21.7, 0.5, 0.95, 0.95, 1.25]]:
		var x: float = v[0]; var z: float = v[1]; var w: float = v[2]; var d: float = v[3]
		var top := _roof_block(x, z, w, d, v[4], brick, mat_brick, "RoofVent")
		box(x, top + 0.05, z, w + 0.16, 0.1, d + 0.16, cap)
		for s: float in [-1.0, 1.0]:
			box(x, top - 0.3, z + s * (d * 0.5 + 0.005), w * 0.6, 0.22, 0.02, dark, 0, null, false)
			box(x + s * (w * 0.5 + 0.005), top - 0.3, z, 0.02, 0.22, d * 0.4, dark, 0, null, false)
		solid(x, z, w + 0.16, d + 0.16, 0, 0.1, "roof", top)
	# телевизионная антенна на первой шахте
	var ax := -25.3 + 0.55; var az := -2.4; var ay := _roof_span(-25.3, -2.4, 1.5, 0.9).y + 1.55
	beam(Vector3(ax, ay - 0.1, az), Vector3(ax, ay + 2.4, az), 0.05, tin, true, mat_metal)
	for i in 3:
		var y := ay + 1.4 + i * 0.4; var l := 1.3 - i * 0.3
		beam(Vector3(ax, y, az - l * 0.5), Vector3(ax, y, az + l * 0.5), 0.025, tin, true, mat_metal)
		for j in 5:
			var t := az - l * 0.5 + l * j / 4.0
			beam(Vector3(ax - 0.25, y, t), Vector3(ax + 0.25, y, t), 0.015, tin, true, mat_metal)
	# будка выхода на крышу: оштукатуренная, дверь на восток, односкатный козырёк
	var bx := -26.4; var bz := 0.6; var bw := 1.7; var bd := 1.5
	var btop := _roof_block(bx, bz, bw, bd, 2.15, C("#d9d6cb"), mat_plaster, "RoofExit")
	box(bx, btop + 0.08, bz, bw + 0.4, 0.07, bd + 0.4, tin, 0, mat_metal, true, 0, 0.08)
	solid(bx, bz, bw + 0.4, bd + 0.4, 0, 0.12, "roof", btop)
	var dy := roof_height(bx + bw * 0.5 + 0.2, bz)
	box(bx + bw * 0.5 + 0.02, dy + 0.95, bz, 0.06, 1.9, 0.86, C("#4f5d61"), 0, mat_metal)
	box(bx + bw * 0.5 + 0.06, dy + 0.95, bz + 0.3, 0.05, 0.05, 0.14, C("#b8b8b0"), 0, mat_metal)
	box(bx + bw * 0.5 + 0.03, dy + 1.95, bz, 0.08, 0.08, 1.0, cap)
	# поддон с кирпичом и рулоны рубероида у западного свеса
	var px := -27.0; var pz := -4.4
	var pr := _roof_span(px, pz, 1.2, 1.0)
	box(px, pr.y + 0.06, pz, 1.2, 0.14, 1.0, wood)
	var ptop := _roof_block(px, pz, 1.1, 0.9, 0.95, brick, mat_brick, "RoofPallet")
	box(px, ptop + 0.01, pz, 1.12, 0.02, 0.92, C("#3a4a3f"), 0, null, false)
	for i in 3:
		var rz := pz + 0.95 + i * 0.42; var rx := px + 0.1
		var rh := maxf(roof_height(rx - 0.5, rz), roof_height(rx + 0.5, rz))
		beam(Vector3(rx - 0.5, rh + 0.2, rz), Vector3(rx + 0.5, rh + 0.2, rz), 0.4, felt)
	var fr := _roof_span(px + 0.1, pz + 1.37, 1.0, 1.25)
	var fb := cover_body(px + 0.1, pz + 1.37, 1.0, fr.y + 0.4 - fr.x, 1.25, 0, "RoofFelt"); fb.position.y = fr.x
	beam(Vector3(px + 0.1 - 0.45, fr.y + 0.55, pz + 1.16), Vector3(px + 0.1 + 0.45, fr.y + 0.55, pz + 1.16), 0.4, felt)
	# ящики у северного свеса
	for c: Array in [[-23.4, 1.1, 0.9, 0.0], [-22.6, 1.3, 0.7, 0.0], [-23.35, 1.1, 0.7, 1.0]]:
		var cx: float = c[0]; var cz: float = c[1]; var cs: float = c[2]
		if c[3] > 0.0:
			var rr := _roof_span(-23.4, 1.1, 0.9, 0.9)
			box(cx, rr.y + 0.9 + cs * 0.5, cz, cs, cs, cs, wood, 0.2)
			var cb := cover_body(cx, cz, cs, cs, cs, 0.2, "RoofCrate"); cb.position.y = rr.y + 0.9
		else:
			var t := _roof_block(cx, cz, cs, cs, cs, wood, null, "RoofCrate")
			box(cx, t - cs * 0.5, cz + cs * 0.5 + 0.01, cs * 0.9, 0.06, 0.02, C("#4a3a26"), 0, null, false)

# ---------------- укрытия для полиции у стадиона

func _cover_props() -> void:
	var concrete := C("#a3a39b"); var green := C("#3f5f4a"); var steel := C("#35474a")
	# скамейки запасных у южной бровки: без навеса, бетонное основание и стальная спинка 1.1 м (укрытие полиции)
	for x: float in [-40.0, -21.0]:
		cover_body(x, -45.2, 5.0, 1.15, 0.7, 0, "TeamBench")
		box(x, 0.12, -45.2, 5.0, 0.24, 0.7, C("#9a9a92"))
		box(x, 0.68, -45.47, 5.0, 0.9, 0.08, C("#2c5d8f"), 0, mat_metal)
		box(x, 1.15, -45.47, 5.04, 0.06, 0.12, C("#e6e3d6"), 0, mat_metal)
		box(x, 0.5, -45.12, 4.8, 0.06, 0.42, C("#a8693a"))
		for u in 6: box(x - 2.2 + u * 0.88, 0.37, -45.12, 0.06, 0.26, 0.36, steel, 0, mat_metal)
	# трибуны за южной прямой (по бокам — проход полиции от пролома оставлен свободным, x -39…-12)
	for st: Array in [[-51.5, 23.0], [-6.0, 10.0]]:
		_grandstand(st[0], st[1])
	# табло над западной трибуной, смотрит на поле
	var tx := -51.5; var tz := -56.3
	for u: float in [-2.6, 2.6]:
		beam(Vector3(tx + u, 0, tz), Vector3(tx + u, 6.0, tz), 0.22, steel, true, mat_metal)
		solid(tx + u, tz, 0.24, 0.24, 0, 6.0, "post")
	box(tx, 5.6, tz, 6.6, 2.4, 0.3, C("#1d2328"), 0, mat_metal)
	sign_text("ШКОЛА  0 : 0  ГОСТИ", tx, 5.9, tz + 0.2, 6.2, 0.7, C("#14181b"), C("#ffb640"))
	sign_text("СТАДИОН", tx, 5.0, tz + 0.2, 3.0, 0.5, C("#14181b"), C("#e8f0f2"))
	# мусорные контейнеры у задней двери и у стадиона
	for p: Array in [[-30.0, -12.6, 0.0], [-33.0, -12.6, 0.0]]:
		var x: float = p[0]; var z: float = p[1]; var a: float = p[2]
		var cb := cover_body(x, z, 1.9, 1.3, 1.2, a, "Container")
		if assets_ok and ResourceLoader.exists(CONTAINER_MODEL):
			fit_model(CONTAINER_MODEL, cb, Vector3(1.9, 1.3, 1.2), false)
			continue
		box(x, 0.65, z, 1.9, 1.1, 1.2, green, a, mat_metal)
		box(x, 1.25, z, 1.95, 0.1, 1.25, green.darkened(0.2), a, mat_metal)

func _grandstand(cx: float, w: float) -> void:
	# бетонные ступени 5 рядов, лицом на север (к полю); фронт z -51, спинка z -55.6
	var conc := C("#9b9c96"); var front := -51.0; var seat := [C("#2e6aa8"), C("#c6402f"), C("#e3b533"), C("#2e6aa8"), C("#e8e6dc")]
	box(cx, 0.5, front - 0.1, w, 1.0, 0.2, C("#b9b7ad"))
	for r in 5:
		var z := front - 0.45 - r * 0.85; var top := 0.55 + r * 0.42
		box(cx, top * 0.5, z, w, top, 0.85, conc)
		box(cx, top + 0.06, z - 0.12, w - 0.4, 0.12, 0.36, seat[r], 0, mat_metal)
	var back := front - 0.45 - 4 * 0.85 - 0.5
	box(cx, 1.5, back, w, 3.0, 0.2, conc.darkened(0.08))
	for i in int(w / 2.5) + 1:
		var x := cx - w * 0.5 + i * w / int(w / 2.5)
		beam(Vector3(x, 3.0, back), Vector3(x, 4.0, back), 0.05, C("#35474a"), true, mat_metal)
	beam(Vector3(cx - w * 0.5, 4.0, back), Vector3(cx + w * 0.5, 4.0, back), 0.05, C("#35474a"), true, mat_metal)
	# лестницы-проходы по краям
	for s: float in [-1.0, 1.0]:
		box(cx + s * (w * 0.5 + 0.05), 1.5, (front + back) * 0.5, 0.1, 3.0, front - back, conc.darkened(0.05))
	var cb := cover_body(cx, (front + back) * 0.5 - 0.1, w, 1.0, 0.2, 0, "Stand")
	cb.position.z = front - 0.1
	var st := StaticBody3D.new(); st.name = "StandSteps"; st.collision_layer = 1; st.collision_mask = 0
	for r in 5:
		var top := 0.55 + r * 0.42
		var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(w, top, 0.85)
		cs.shape = sh; cs.position = Vector3(cx, top * 0.5, front - 0.45 - r * 0.85); st.add_child(cs)
	var cs2 := CollisionShape3D.new(); var sh2 := BoxShape3D.new(); sh2.size = Vector3(w, 4.0, 0.2)
	cs2.shape = sh2; cs2.position = Vector3(cx, 2.0, back); st.add_child(cs2)
	get_node("Cover").add_child(st)

# ---------------- фонари

func _bulb(parent: Node3D, pos: Vector3, size: Vector3, col: Color, energy := 5.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size; mi.mesh = bm
	var m := StandardMaterial3D.new(); m.albedo_color = col; m.emission_enabled = true; m.emission = col
	m.emission_energy_multiplier = energy; m.set_meta("e", energy)
	mi.material_override = m; mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = pos; parent.add_child(mi)
	return mi

func _lamp(at: Vector3, kind: String, radius: float, rot_y := 0.0) -> Node3D:
	var l: StaticBody3D = LampScript.new(); l.name = "%s%d" % [kind, lamps.size()]
	l.position = at
	get_node("Lamps").add_child(l)
	var warm := Color(1.0, 0.72, 0.42)
	var lights: Array[Light3D] = []; var bulbs: Array[MeshInstance3D] = []
	if kind == "Street":
		var sp := SpotLight3D.new(); sp.light_color = warm; sp.light_energy = 9.0; sp.spot_range = 24.0
		sp.spot_angle = 62.0; sp.spot_attenuation = 0.8; sp.rotation_degrees = Vector3(-90, 0, 0)
		sp.light_volumetric_fog_energy = 1.4; sp.position = Vector3(0, -0.15, 0)
		l.add_child(sp); lights.append(sp)
		bulbs.append(_bulb(l, Vector3(0, -0.1, 0), Vector3(0.5, 0.06, 0.24), Color(1, 0.93, 0.8), 8.0))
		l.setup(lights, bulbs, Vector3(0.55, 0.3, 0.9))
	elif kind == "Wall":
		var om := OmniLight3D.new(); om.light_color = warm; om.light_energy = 3.0; om.omni_range = absf(radius) * 1.2
		om.omni_attenuation = 1.2; om.position = Vector3(0, -0.2, 0); om.light_volumetric_fog_energy = 0.8
		l.add_child(om); lights.append(om)
		bulbs.append(_bulb(l, Vector3.ZERO, Vector3(0.5, 0.12, 0.22), Color(1, 0.93, 0.8), 6.0))
		l.rotation.y = rot_y
		l.setup(lights, bulbs, Vector3(0.6, 0.3, 0.4))
	return l

func _lamps() -> void:
	var x := -181.0
	while x <= 154.0:
		lamps.append(_lamp(Vector3(x, 8.09, 39.87 + x * 0.029), "Street", 17)); x += 33.5
	for p: Array in [[15, 3.94, 15.04, 10], [-152, 3.97, 23.61, 12], [-28.62, 8.17, -3.2, 9], [-23, 3.2, -11.3, 15], [13, 5.03, -23.6, 14]]:
		lamps.append(_lamp(Vector3(p[0], p[1], p[2]), "Wall", p[3]))
	for h: float in [2.93, 7.42]:
		var w := Transform3D(Basis(Vector3.UP, -PI / 2), Vector3(LADDER_X, 0, LADDER_Z)) * Vector3(-0.87, h - 0.086, 0.84 - 0.71)
		lamps.append(_lamp(w, "Wall", 6.6, PI / 2))
	# прожекторы стадиона (4 мачты по 2 лампы)
	var n := 0
	for xz: Array in [[-66.5, -53.0], [0.5, -53.0], [-66.5, -7.5], [0.5, -7.5]]:
		var mx: float = xz[0]; var mz: float = xz[1]
		var sgn := 1.0 if mz < -30 else -1.0
		beam(Vector3(mx, 0, mz), Vector3(mx, 12, mz), 0.32, C("#344453"), true, mat_metal)
		solid(mx, mz, 0.4, 0.4, 0, 11.4, "post")
		box(mx, 12, mz, 2.87, 1.19, 0.16, C("#28313c"), 0, mat_metal)
		var l: StaticBody3D = LampScript.new(); l.name = "Flood%d" % n; n += 1
		l.position = Vector3(mx, 12, mz + 0.1 * sgn)
		get_node("Lamps").add_child(l)
		var aim := Vector3(-33, 0, -30).lerp(Vector3(mx + (14 if mx < -33 else -14), 0, mz + 12 * sgn), 0.3)
		var lights: Array[Light3D] = []; var bulbs: Array[MeshInstance3D] = []
		for i: float in [-1.0, 1.0]:
			var sp := SpotLight3D.new(); sp.light_color = Color(0.78, 0.9, 1.0); sp.light_energy = 6.5
			sp.spot_range = 55.0; sp.spot_angle = 38.0; sp.spot_attenuation = 0.6
			sp.light_volumetric_fog_energy = 0.7
			sp.shadow_enabled = i > 0.0
			sp.position = Vector3(i * 0.68, 0, 0)
			l.add_child(sp)
			sp.look_at_from_position(l.position + sp.position, aim + Vector3(i * 4, 0, 0))
			sp.position = Vector3(i * 0.68, 0, 0)
			lights.append(sp)
		for i in range(-2, 3):
			for j: float in [-1.0, 1.0]:
				var b := _bulb(l, Vector3(i * 0.536, j * 0.255, 0.1 * sgn), Vector3(0.47, 0.41, 0.06), Color(0.9, 0.97, 1.0), 9.0)
				b.rotation.x = 0.31 * sgn
				bulbs.append(b)
		l.setup(lights, bulbs, Vector3(2.9, 1.2, 0.5), true)
		lamps.append(l)

## Габариты модели (по всем MeshInstance3D)
static func model_aabb(n: Node, xf := Transform3D()) -> AABB:
	var out := AABB(); var first := true
	var stack: Array = [[n, xf]]
	while stack.size():
		var it: Array = stack.pop_back()
		var node: Node = it[0]; var t: Transform3D = it[1]
		if node is Node3D and node != n: t = t * (node as Node3D).transform
		if node is MeshInstance3D:
			var a: AABB = t * (node as MeshInstance3D).get_aabb()
			out = a if first else out.merge(a); first = false
		for c in node.get_children(): stack.append([c, t])
	return out

## Поставить модель так, чтобы её габарит совпал с size (центр по XZ, низ на y=0), в узел parent
func fit_model(path: String, parent: Node3D, size: Vector3, uniform := true) -> Node3D:
	var m: Node3D = (load(path) as PackedScene).instantiate()
	var a := model_aabb(m)
	var k := size / a.size
	if uniform: k = Vector3.ONE * minf(k.x, minf(k.y, k.z))
	var holder := Node3D.new(); holder.name = m.name + "Fit"
	holder.add_child(m)
	m.scale = k
	m.position = Vector3(-a.get_center().x * k.x, -a.position.y * k.y, -a.get_center().z * k.z)
	parent.add_child(holder)
	return holder

## Все материалы района, которым SkyCycle передаёт мокрость, ночь и дождь
func all_mats() -> Array:
	var out: Array = []
	for m in [mat_city, mat_facade, mat_plaster, mat_facade_panel, mat_brick, mat_metal, mat_rust, mat_bark, mat_roof,
			mat_glass, mat_leaf, mat_leaf_broad, mat_leaf_birch, mat_ground]:
		if m != null: out.append(m)
	return out

func break_lamps_in_radius(center: Vector3, radius: float) -> void:
	for l in lamps:
		if is_instance_valid(l) and l.global_position.distance_to(center) < radius:
			l.break_lamp((l.global_position - center).normalized())

# ---------------- триггеры и маркеры

func _triggers() -> void:
	# машина (слой 3) въехала в пролом — забор падает
	var ar := Area3D.new(); ar.name = "BreachTrigger"
	ar.collision_layer = 0; ar.collision_mask = 4
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(10, 3, 4)
	cs.shape = sh; ar.add_child(cs)
	ar.transform = Transform3D(Basis(Vector3.UP, -atan2(-6.0, -130.0)), Vector3(-25.2, 1.5, -57.4))
	ar.body_entered.connect(func(_b: Node3D) -> void: open_breach())
	add_child(ar)

## Убрать коробку 4 крыльев школы (фасады, стёкла, двери и их коллизии) — вместо неё
## ставится оболочка с проёмами из потока «Школа». Крыши, карнизы, цоколь, водостоки остаются.
func hide_school_shell() -> void:
	for n in get_tree().get_nodes_in_group("school_shell"):
		if n is Node3D: (n as Node3D).visible = false
		if n is CollisionObject3D:
			(n as CollisionObject3D).collision_layer = 0
			(n as CollisionObject3D).process_mode = Node.PROCESS_MODE_DISABLED
	remove_benches_inside_school()

## Контур зданий школы (x, z) для проверок «внутри ли здания»: основной корпус, западное крыло, спортзал, переход.
static func in_school_footprint(p: Vector3) -> bool:
	return (p.x > -27.6 and p.x < 21.6 and p.z > 2.0 and p.z < 13.6) \
		or (p.x > -27.6 and p.x < -18.4 and p.z > -10.6 and p.z < 2.0) \
		or (p.x > 13.4 and p.x < 22.0 and p.z > -17.6 and p.z < 2.0) \
		or (p.x > 6.9 and p.x < 13.0 and p.z > -4.4 and p.z < 2.0)

## Уличные лавки старой карты, оказавшиеся внутри школы (одна стояла на входе в чёрную лестницу), убираем.
func remove_benches_inside_school() -> void:
	for n in get_tree().get_nodes_in_group("bench"):
		if n is Node3D and (n as Node3D).global_position.y < 1.0 and in_school_footprint((n as Node3D).global_position):
			if n is CollisionObject3D: (n as CollisionObject3D).collision_layer = 0
			n.remove_from_group("cover")
			n.queue_free()

func marker(n: String) -> Marker3D:
	return get_node_or_null("Markers/" + n) as Marker3D
