class_name VehModels
extends RefCounted
## Модели машин из примитивов (порт buildPoliceCar / buildSwatVan из kvartal-12).
## Строятся в координатах three.js (нос +Z) внутри pivot; Vehicle поворачивает pivot на 180°,
## чтобы наружу машина смотрела в −Z, как принято в Godot.
## Материалы у каждой машины свои: после взрыва они обугливаются независимо.

const PLATES := ["А 0142", "А 0189", "А 0217", "А 0264", "А 0301", "А 0355"]

static func mat(c: Color, rough := 0.6, metal := 0.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c; m.roughness = rough; m.metallic = metal
	return m

static func emit(c: Color, energy := 2.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.emission_enabled = true; m.emission = c; m.emission_energy_multiplier = energy
	return m

static func glass(c: Color, a := 0.78) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = Color(c, a); m.roughness = 0.05; m.metallic = 0.3
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	return m

static func label(parent: Node3D, text: String, pos: Vector3, rot: Vector3, px: float, col := Color.WHITE, size := 64) -> Label3D:
	var l := Label3D.new()
	l.text = text; l.font_size = size; l.pixel_size = px
	l.modulate = col; l.outline_size = 0
	l.shaded = true; l.double_sided = false
	l.position = pos; l.rotation = rot
	l.alpha_cut = Label3D.ALPHA_CUT_OPAQUE_PREPASS
	parent.add_child(l)
	return l

## Колесо УАЗа: шина, протектор, диск, ступица, болты. Ось вращения — X.
static func uaz_wheel(rubber: Material, rim: Material, steel: Material, chrome: Material) -> Node3D:
	var k := VehMeshKit.new()
	k.cyl(0.435, 0.435, 0.27, 22, 0, 0, 0, rubber, Vector3(0, 0, PI / 2))
	for i in 16:
		var a := i * TAU / 16
		k.box(0.3, 0.038, 0.085, 0, cos(a) * 0.435, sin(a) * 0.435, rubber, Vector3(-a, 0, 0))
	k.cyl(0.23, 0.23, 0.285, 18, 0, 0, 0, rim, Vector3(0, 0, PI / 2))
	k.cyl(0.08, 0.09, 0.30, 12, 0, 0, 0, steel, Vector3(0, 0, PI / 2))
	for i in 5:
		var a := i * TAU / 5
		k.cyl(0.016, 0.016, 0.30, 6, 0, cos(a) * 0.14, sin(a) * 0.14, chrome, Vector3(0, 0, PI / 2))
	var n := Node3D.new()
	n.add_child(k.instance())
	return n

## УАЗ ППС («буханка»-патрульный внедорожник, как в kvartal-12). Возвращает словарь частей.
static func build_uaz(pivot: Node3D, idx: int) -> Dictionary:
	var body := mat(Color("dce3ea"), 0.35)
	var blue := mat(Color("13458f"), 0.35)
	var steel := mat(Color("1c2228"), 0.6, 0.3)
	var rubber := mat(Color("15181b"), 0.92)
	var interior := mat(Color("141a20"), 0.9)
	var seat := mat(Color("222930"), 0.9)
	var chrome := mat(Color("b8c4ce"), 0.15, 0.9)
	var rim := mat(Color("7c8791"), 0.3, 0.7)
	var gl := glass(Color("11202c"))
	var head := emit(Color("fff5d8"), 4.0)
	var amber := emit(Color("ff9c22"), 1.5)
	var tail := emit(Color("d41e22"), 1.5)
	var rev := emit(Color("dde4ec"), 0.6)
	var red := emit(Color("ff2832"), 0.4)
	var bl := emit(Color("2282ff"), 0.4)
	var k := VehMeshKit.new()
	# днище, мосты, выхлоп
	for s in [-1, 1]:
		k.box(0.11, 0.14, 3.88, s * 0.46, 0.42, -0.02, steel)
		k.box(0.14, 0.05, 1.52, s * 0.90, 0.48, -0.04, steel)
		k.box(0.28, 0.34, 0.04, s * 0.82, 0.34, -1.68, rubber)
	for az in [1.28, -1.24]:
		k.cyl(0.06, 0.06, 1.62, 10, 0, 0.42, az, steel, Vector3(0, 0, PI / 2))
		k.cyl(0.13, 0.13, 0.22, 10, 0.14, 0.42, az, steel, Vector3(PI / 2, 0, 0))
	k.cyl(0.09, 0.09, 0.56, 10, -0.36, 0.36, -1.45, steel, Vector3(PI / 2, 0, 0))
	k.cyl(0.035, 0.035, 0.42, 8, -0.36, 0.36, -1.88, chrome, Vector3(PI / 2, 0, 0))
	# кузов
	k.box(1.72, 0.58, 1.56, 0, 0.86, -0.02, body)
	k.box(1.42, 0.56, 1.12, 0, 0.88, 1.32, body)
	k.box(1.46, 0.58, 0.96, 0, 0.86, -1.28, body)
	k.box(1.76, 0.56, 0.34, 0, 0.86, -1.82, body)
	k.box(1.76, 0.14, 3.88, 0, 0.56, -0.04, steel)
	k.box(0.68, 0.46, 0.76, 0, 0.92, 1.28, steel)        # мотор (виден, когда сорвёт капот)
	k.cyl(0.12, 0.12, 0.14, 10, 0, 1.20, 1.22, chrome)
	for s in [-1, 1]:
		k.box(0.28, 0.10, 1.02, s * 0.78, 1.18, 1.34, body)
		k.box(0.26, 0.34, 0.18, s * 0.78, 0.99, 1.82, body)
		k.box(0.26, 0.36, 0.16, s * 0.78, 0.98, 0.82, body)
		for az in [1.28, -1.24]:
			k.box(0.12, 0.08, 0.62, s * 0.92, 1.10, az, rubber)
			k.box(0.12, 0.26, 0.09, s * 0.92, 0.96, az + 0.34, rubber)
			k.box(0.12, 0.26, 0.09, s * 0.92, 0.96, az - 0.34, rubber)
		k.box(0.18, 0.30, 0.98, s * 0.82, 1.04, -1.28, body)
		k.box(0.07, 0.06, 0.14, s * 0.78, 1.25, 1.62, steel)
		k.box(0.06, 0.045, 0.04, s * 0.78, 1.25, 1.69, amber)
		# синяя полоса по борту с белыми кантами
		k.box(0.02, 0.18, 3.46, s * 0.875, 0.88, -0.12, blue)
		k.box(0.022, 0.012, 3.46, s * 0.876, 0.98, -0.12, mat(Color("eef4fa"), 0.4))
		k.box(0.022, 0.012, 3.46, s * 0.876, 0.78, -0.12, mat(Color("eef4fa"), 0.4))
	# решётка, фары, кенгурятник
	k.box(1.56, 0.18, 0.26, 0, 1.23, 0.68, body)
	k.box(1.56, 0.52, 0.10, 0, 0.98, 1.90, body)
	k.box(0.88, 0.36, 0.08, 0, 0.99, 1.93, steel)
	for i in range(-5, 6): k.box(0.032, 0.32, 0.04, i * 0.072, 0.99, 1.97, body)
	for s in [-1, 1]:
		k.cyl(0.135, 0.135, 0.06, 16, s * 0.58, 1.03, 1.94, chrome, Vector3(PI / 2, 0, 0))
		k.cyl(0.112, 0.112, 0.04, 16, s * 0.58, 1.03, 1.96, head, Vector3(PI / 2, 0, 0))
		k.cyl(0.05, 0.05, 0.05, 12, s * 0.64, 0.82, 1.95, amber, Vector3(PI / 2, 0, 0))
	k.box(1.88, 0.15, 0.18, 0, 0.56, 2.04, steel)
	for s in [-1, 1]:
		k.box(0.09, 0.24, 0.10, s * 0.48, 0.62, 2.14, rubber)
		k.cyl(0.026, 0.026, 0.54, 8, s * 0.42, 0.86, 2.09, steel)
		k.cyl(0.024, 0.024, 0.46, 8, s * 0.74, 0.86, 2.06, steel)
	k.cyl(0.026, 0.026, 1.52, 8, 0, 1.11, 2.08, steel, Vector3(0, 0, PI / 2))
	k.cyl(0.024, 0.024, 1.52, 8, 0, 0.84, 2.08, steel, Vector3(0, 0, PI / 2))
	# зад: фонари, бампер
	for s in [-1, 1]:
		k.box(0.54, 0.14, 0.16, s * 0.64, 0.56, -2.02, steel)
		k.box(0.14, 0.30, 0.06, s * 0.76, 0.92, -2.01, steel)
		k.box(0.11, 0.13, 0.04, s * 0.76, 0.99, -2.03, tail)
		k.box(0.11, 0.08, 0.04, s * 0.76, 0.88, -2.03, amber)
		k.box(0.11, 0.06, 0.04, s * 0.76, 0.80, -2.03, rev)
	# салон
	k.box(1.54, 0.08, 2.24, 0, 0.64, -0.52, interior)
	k.box(1.52, 0.32, 0.34, 0, 1.14, 0.42, interior)
	k.torus(0.18, 0.024, 0.42, 1.26, 0.16, rubber, Vector3(PI / 2 - 0.55, 0, 0))
	for s in [-1, 1]:
		k.box(0.46, 0.12, 0.48, s * 0.42, 0.82, -0.14, seat)
		k.box(0.44, 0.56, 0.12, s * 0.42, 1.12, -0.36, seat)
		k.box(0.24, 0.18, 0.10, s * 0.42, 1.48, -0.37, seat)
	k.box(1.38, 0.14, 0.48, 0, 0.84, -1.08, seat)
	k.box(1.38, 0.52, 0.14, 0, 1.12, -1.30, seat)
	# лобовое стекло (наклон −0.22), стойки, крыша
	var ws := Transform3D(Basis.from_euler(Vector3(-0.22, 0, 0)), Vector3(0, 1.26, 0.64))
	var wbox := func(w: float, h: float, d: float, x: float, y: float, z: float, m: Material) -> void:
		k.add_mesh(VehMeshKit._prim("box", func(): return BoxMesh.new()), ws * Transform3D(Basis().scaled(Vector3(w, h, d)), Vector3(x, y, z)), m)
	wbox.call(1.62, 0.08, 0.07, 0, 0.04, 0, body)
	wbox.call(1.62, 0.09, 0.07, 0, 0.70, 0, body)
	for s in [-1, 1]: wbox.call(0.09, 0.70, 0.07, s * 0.78, 0.37, 0, body)
	wbox.call(0.055, 0.64, 0.06, 0, 0.37, 0, body)
	wbox.call(1.48, 0.58, 0.03, 0, 0.37, -0.01, gl)
	for s in [-1, 1]:
		k.box(0.08, 0.74, 0.10, s * 0.82, 1.58, -0.18, body)
		k.box(0.09, 0.74, 0.11, s * 0.82, 1.58, -1.06, body)
		k.box(0.12, 0.74, 0.14, s * 0.82, 1.58, -1.90, body)
		k.box(0.09, 0.08, 2.44, s * 0.82, 1.93, -0.72, body)
		k.box(0.03, 0.58, 1.64, s * 0.83, 1.58, -1.04, gl)
		k.box(0.04, 0.04, 0.14, s * 0.90, 1.12, -0.88, steel)
	k.box(1.56, 0.74, 0.08, 0, 1.58, -1.96, body)
	k.box(1.22, 0.50, 0.05, 0, 1.62, -1.98, gl)
	k.box(1.48, 0.22, 0.02, 0, 1.02, -2.015, blue)
	k.box(1.72, 0.10, 2.50, 0, 1.99, -0.74, body)
	k.box(1.60, 0.07, 2.34, 0, 2.06, -0.74, body)
	k.box(1.78, 0.04, 2.56, 0, 1.96, -0.74, blue)
	# люстра на крыше
	for s in [-1, 1]: k.box(0.14, 0.09, 0.20, s * 0.68, 2.11, 0.02, steel)
	k.box(1.32, 0.05, 0.24, 0, 2.14, 0.02, steel)
	k.box(0.32, 0.14, 0.24, 0, 2.22, 0.02, chrome)
	var mesh := k.instance()
	pivot.add_child(mesh)
	# надписи
	var labels: Array = []
	for s in [-1, 1]:
		var rot := Vector3(0, PI / 2 if s > 0 else -PI / 2, 0)
		labels.append(label(pivot, "ПОЛИЦИЯ", Vector3(s * 0.888, 0.88, 0.25 * -s * 0 + 0.0), rot, 0.0024))
		labels.append(label(pivot, "102", Vector3(s * 0.888, 0.88, s * 1.25 * -1 + 0.0), rot, 0.002, Color("dce8ff")))
	labels.append(label(pivot, "ПОЛИЦИЯ   ППС", Vector3(0, 1.02, -2.03), Vector3(0, PI, 0), 0.0019))
	var plate: String = PLATES[idx % PLATES.size()] + " 77"
	labels.append(label(pivot, plate, Vector3(0, 0.68, 2.135), Vector3.ZERO, 0.0012, Color("dce8ff")))
	# капот (отлетает при взрыве)
	var hood := Node3D.new(); pivot.add_child(hood)
	var hk := VehMeshKit.new()
	hk.box(1.18, 0.28, 1.16, 0, 1.24, 1.30, body)
	hk.box(1.14, 0.08, 1.10, 0, 1.39, 1.28, body)
	hk.box(1.14, 0.012, 0.3, 0, 1.437, 1.28, blue)
	hood.add_child(hk.instance())
	labels.append(label(hood, "ПОЛИЦИЯ", Vector3(0, 1.445, 1.28), Vector3(-PI / 2, 0, 0), 0.0016))
	# двери (распахиваются при остановке)
	var doors: Array = []
	for s in [-1, 1]:
		var hinge := Node3D.new(); hinge.position = Vector3(s * 0.87, 0.95, 0.58); pivot.add_child(hinge)
		var dk := VehMeshKit.new()
		dk.box(0.07, 0.68, 0.78, 0, -0.06, -0.39, body)
		dk.box(0.078, 0.18, 0.78, 0, -0.07, -0.39, blue)
		dk.box(0.05, 0.62, 0.06, 0, 0.58, -0.75, body)
		dk.box(0.05, 0.06, 0.78, 0, 0.90, -0.39, body)
		dk.box(0.04, 0.58, 0.03, 0, 0.58, -0.24, steel)
		dk.box(0.025, 0.54, 0.68, 0, 0.58, -0.40, gl)
		dk.box(0.16, 0.022, 0.022, s * 0.10, 0.44, -0.14, steel)
		hinge.add_child(dk.instance())
		doors.append({hinge = hinge, side = s})
	# колёса
	var wheels: Array = []
	for sx in [-1, 1]:
		for sz in [1.28, -1.24]:
			var w := uaz_wheel(rubber, rim, steel, chrome)
			w.position = Vector3(sx * 0.90, 0.43, sz)
			pivot.add_child(w); wheels.append(w)
	var spare := uaz_wheel(rubber, rim, steel, chrome)
	spare.scale = Vector3.ONE * 0.88; spare.rotation.y = PI / 2; spare.position = Vector3(0.34, 1.12, -2.16)
	pivot.add_child(spare)
	# мигалки: линзы (свой материал) + ореолы + свет
	var lk := VehMeshKit.new(); lk.box(0.46, 0.14, 0.22, 0.42, 2.22, 0.02, red)
	var lens_r := lk.instance(false); pivot.add_child(lens_r)
	var lk2 := VehMeshKit.new(); lk2.box(0.46, 0.14, 0.22, -0.42, 2.22, 0.02, bl)
	var lens_b := lk2.instance(false); pivot.add_child(lens_b)
	return {
		kind = "uaz", mesh = mesh, hood = hood, doors = doors, wheels = wheels, labels = labels,
		lens_red = lens_r, lens_blue = lens_b, mat_red = red, mat_blue = bl,
		bar_red = Vector3(0.42, 2.26, 0.02), bar_blue = Vector3(-0.42, 2.26, 0.02),
		head_pos = [Vector3(-0.58, 1.03, 2.0), Vector3(0.58, 1.03, 2.0)], head_mat = head, tail_mat = tail,
		char_mats = [body, blue, steel, rim, chrome, seat, interior, rubber], glass_mat = gl,
		engine = Vector3(0, 1.15, 1.25), hood_size = Vector3(1.16, 0.09, 1.12),
		wheel_r = 0.435, door_open = 1.05,
		hitboxes = [
			{zone = "engine", min = Vector3(-0.80, 0.38, 0.66), max = Vector3(0.80, 1.42, 2.02)},
			{zone = "body", min = Vector3(-0.85, 0.38, -1.98), max = Vector3(0.85, 2.04, 0.66)},
			{zone = "wheel", min = Vector3(-0.96, 0.02, 0.84), max = Vector3(0.96, 0.85, 1.72)},
			{zone = "wheel", min = Vector3(-0.96, 0.02, -1.68), max = Vector3(0.96, 0.85, -0.80)},
		],
		unload = [Vector3(-1.45, 0, 0.1), Vector3(1.45, 0, 0.1), Vector3(-1.5, 0, -1.2), Vector3(1.5, 0, -1.2)],
	}

## Броневик SWAT (buildSwatVan): бронекорпус, бойницы, таран, задние двери.
static func build_swat(pivot: Node3D, idx: int) -> Dictionary:
	var armor := mat(Color("161b22"), 0.55, 0.35)
	var trim := mat(Color("232a34"), 0.5, 0.3)
	var dark := mat(Color("101419"), 0.6, 0.3)
	var rubber := mat(Color("0f1215"), 0.92)
	var rim := mat(Color("303844"), 0.4, 0.6)
	var stripe := mat(Color("3b82f6"), 0.4)
	var gl := glass(Color("0a1622"), 0.86)
	var head := emit(Color("eef6ff"), 4.0)
	var tail := emit(Color("d41e22"), 1.5)
	var red := emit(Color("ff2832"), 0.4)
	var bl := emit(Color("2282ff"), 0.4)
	var k := VehMeshKit.new()
	k.box(2.14, 0.42, 5.4, 0, 0.64, -0.12, dark)
	k.box(2.16, 1.52, 3.72, 0, 1.56, -0.92, armor)
	k.box(2.08, 0.22, 3.58, 0, 2.38, -0.92, trim)
	k.box(0.95, 0.14, 0.95, 0, 2.52, -0.75, dark)
	# рёбра брони и заклёпки
	for z in [-2.4, -1.6, -0.8, 0.0, 0.7]:
		for s in [-1, 1]: k.box(0.04, 1.3, 0.06, s * 1.09, 1.5, z, trim)
	k.box(2.24, 0.44, 0.42, 0, 0.76, 2.68, dark)
	for sx in [-0.65, 0.0, 0.65]: k.box(0.10, 0.62, 0.14, sx, 1.16, 2.80, trim)
	k.box(1.96, 0.12, 0.14, 0, 1.44, 2.80, trim)
	k.box(1.90, 0.54, 0.10, 0, 1.94, 0.96, gl, Vector3(-0.26, 0, 0))
	k.box(0.14, 0.56, 0.14, 0, 1.94, 0.98, dark)
	for sx in [-1.09, 1.09]:
		for pz in [-0.25, -1.25, -2.15]:
			k.box(0.05, 0.24, 0.42, sx, 1.88, pz, gl)
			k.box(0.07, 0.05, 0.48, sx, 2.02, pz, dark)
		k.box(0.02, 0.09, 3.6, sx * 1.005, 1.06, -0.95, stripe)
	for sx in [-0.76, 0.76]:
		k.box(0.32, 0.20, 0.08, sx, 1.16, 2.59, head)
		k.box(0.26, 0.18, 0.08, sx, 1.04, -2.79, tail)
	# кабина: передняя часть корпуса вокруг двигателя
	for s in [-1, 1]:
		k.box(0.1, 0.9, 1.5, s * 1.03, 1.4, 1.75, armor)
	k.box(1.52, 0.10, 0.30, 0, 2.52, 0.52, dark)
	var mesh := k.instance(); pivot.add_child(mesh)
	var labels: Array = []
	for s in [-1, 1]:
		labels.append(label(pivot, "S.W.A.T.", Vector3(s * 1.1, 1.36, -0.95), Vector3(0, PI / 2 if s > 0 else -PI / 2, 0), 0.006, Color("f4f8ff")))
	labels.append(label(pivot, "S.W.A.T.", Vector3(0, 1.92, -2.80), Vector3(0, PI, 0), 0.0045, Color("f4f8ff")))
	var hood := Node3D.new(); pivot.add_child(hood)
	var hk := VehMeshKit.new()
	hk.box(1.94, 0.76, 1.62, 0, 1.22, 1.76, armor)
	hk.box(1.82, 0.14, 1.44, 0, 1.62, 1.68, trim)
	hood.add_child(hk.instance())
	var wheels: Array = []
	for p in [Vector3(-1.08, 0.5, 1.72), Vector3(1.08, 0.5, 1.72), Vector3(-1.08, 0.5, -1.82), Vector3(1.08, 0.5, -1.82)]:
		var wk := VehMeshKit.new()
		wk.cyl(0.5, 0.5, 0.36, 18, 0, 0, 0, rubber, Vector3(0, 0, PI / 2))
		wk.cyl(0.27, 0.27, 0.38, 10, 0, 0, 0, rim, Vector3(0, 0, PI / 2))
		for i in 6:
			var a := i * TAU / 6
			wk.box(0.4, 0.06, 0.1, 0, cos(a) * 0.5, sin(a) * 0.5, rubber, Vector3(-a, 0, 0))
		var w := Node3D.new(); w.add_child(wk.instance()); w.position = p
		pivot.add_child(w); wheels.append(w)
	var doors: Array = []
	for side in [-1, 1]:
		var hinge := Node3D.new(); hinge.position = Vector3(side * 0.96, 1.45, -2.78); pivot.add_child(hinge)
		var dk := VehMeshKit.new()
		dk.box(0.94, 1.46, 0.08, -side * 0.47, 0, 0, armor)
		dk.box(0.3, 0.16, 0.04, -side * 0.47, 0.35, -0.05, gl)
		hinge.add_child(dk.instance())
		doors.append({hinge = hinge, side = -side})
	var lk := VehMeshKit.new(); lk.box(0.54, 0.15, 0.24, 0.46, 2.62, 0.52, red)
	var lens_r := lk.instance(false); pivot.add_child(lens_r)
	var lk2 := VehMeshKit.new(); lk2.box(0.54, 0.15, 0.24, -0.46, 2.62, 0.52, bl)
	var lens_b := lk2.instance(false); pivot.add_child(lens_b)
	return {
		kind = "swat", mesh = mesh, hood = hood, doors = doors, wheels = wheels, labels = labels,
		lens_red = lens_r, lens_blue = lens_b, mat_red = red, mat_blue = bl,
		bar_red = Vector3(0.46, 2.66, 0.52), bar_blue = Vector3(-0.46, 2.66, 0.52),
		head_pos = [Vector3(-0.76, 1.16, 2.7), Vector3(0.76, 1.16, 2.7)], head_mat = head, tail_mat = tail,
		char_mats = [armor, trim, dark, rim, stripe, rubber], glass_mat = gl,
		engine = Vector3(0, 1.3, 1.8), hood_size = Vector3(1.9, 0.7, 1.6),
		wheel_r = 0.5, door_open = 1.7,
		hitboxes = [
			{zone = "engine", min = Vector3(-1.08, 0.44, 1.10), max = Vector3(1.08, 1.72, 2.82)},
			{zone = "body", min = Vector3(-1.12, 0.44, -2.88), max = Vector3(1.12, 2.52, 1.10)},
			{zone = "wheel", min = Vector3(-1.18, 0.02, 1.20), max = Vector3(1.18, 1.02, 2.24)},
			{zone = "wheel", min = Vector3(-1.18, 0.02, -2.35), max = Vector3(1.18, 1.02, -1.30)},
		],
		unload = [Vector3(-0.55, 0, -3.6), Vector3(0.55, 0, -3.6), Vector3(-1.3, 0, -4.4), Vector3(1.3, 0, -4.4)],
	}
