class_name VehHeliModels
extends RefCounted
## Модели вертолётов (порт heli-models.js): фюзеляж лофтом из суперэллипсов, капот,
## несущий и хвостовой винты, бортстрелок (полицейский) или турель с миниганом (ударный),
## прожекторы, огни. Строятся в body в координатах three.js (нос +Z); Heli разворачивает body.

static func pm(c: Color, rough := 0.5, metal := 0.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new(); m.albedo_color = c; m.roughness = rough; m.metallic = metal
	return m

static var M := {}
static func mats() -> Dictionary:
	if not M.is_empty(): return M
	M = {
		metal = pm(Color("3a3f45"), 0.35, 0.6), dark = pm(Color("15181b"), 0.5, 0.2),
		black = pm(Color("0b0c0d"), 0.6), skid = pm(Color("2a2e33"), 0.35, 0.6),
		tip = pm(Color("d8c23c"), 0.5), lens = pm(Color("101418"), 0.05, 0.4),
		olive = pm(Color("2a2f2b"), 0.6, 0.15), gunmetal = pm(Color("202326"), 0.25, 0.8),
		khaki = pm(Color("2e3328"), 0.9), skin = pm(Color("6b5446"), 0.8), helmet = pm(Color("1c2024"), 0.4),
		lamp = VehModels.emit(Color("eef4ff"), 6.0),
	}
	return M

static func _hull_mat(rough: float) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.vertex_color_use_as_albedo = true
	m.roughness = rough; m.metallic = 0.15
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m

## Несущий/хвостовой винт. axis "x" — ось хвостового винта.
static func rotor(parent: Node3D, R: float, r0: float, blades: int, chord: float, thick: float, axis := "y") -> Dictionary:
	var hub := Node3D.new(); parent.add_child(hub)
	var spin := Node3D.new(); hub.add_child(spin)
	var bm := StandardMaterial3D.new(); bm.albedo_color = Color("1b1d20"); bm.roughness = 0.45
	bm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var k := VehMeshKit.new()
	var blade_nodes: Array = []
	for i in blades:
		var a := i * TAU / blades
		var b := Node3D.new(); b.rotation.y = a; spin.add_child(b)
		var bk := VehMeshKit.new()
		bk.box(R - r0, thick, chord, (R - r0) / 2 + r0, -0.01 * R, 0, bm, Vector3(0.06, 0, 0))
		bk.box(R * 0.06, thick * 1.2, chord * 1.01, R * 0.95, -0.015 * R, 0, mats().tip)
		var mi := bk.instance(false); b.add_child(mi)
		blade_nodes.append(b)
	k.cyl(r0 * 0.9, r0 * 1.1, thick * 4, 16, 0, 0, 0, mats().metal)
	spin.add_child(k.instance(false))
	# диск размытия: полупрозрачный круг
	var disc := MeshInstance3D.new()
	var cm := CylinderMesh.new(); cm.top_radius = R; cm.bottom_radius = R; cm.height = 0.005; cm.radial_segments = 40
	disc.mesh = cm
	var dm := StandardMaterial3D.new(); dm.albedo_color = Color(0.06, 0.065, 0.07, 0.2)
	dm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; dm.roughness = 0.6
	dm.cull_mode = BaseMaterial3D.CULL_DISABLED
	disc.material_override = dm; disc.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	disc.position.y = -0.01 * R
	hub.add_child(disc)
	if axis == "x": hub.rotation.z = PI / 2
	return {hub = hub, spin = spin, disc = disc, disc_mat = dm, blade_mat = bm, blades = blade_nodes, R = R, angle = 0.0}

## Прожектор на подвесе: голова смотрит в −Z (как SpotLight3D).
static func search_head(parent: Node3D, pos: Vector3) -> Node3D:
	var pivot := Node3D.new(); pivot.position = pos; parent.add_child(pivot)
	var k := VehMeshKit.new(); k.cyl(0.04, 0.04, 0.16, 8, 0, 0.08, 0, mats().dark)
	pivot.add_child(k.instance(false))
	var head := Node3D.new(); pivot.add_child(head)
	var hk := VehMeshKit.new()
	hk.cyl(0.2, 0.17, 0.32, 16, 0, 0, 0, mats().dark, Vector3(PI / 2, 0, 0))
	hk.cyl(0.165, 0.165, 0.01, 20, 0, 0, -0.165, mats().lamp, Vector3(PI / 2, 0, 0))
	head.add_child(hk.instance(false))
	return head

## Бортстрелок с пулемётом в двери. gun смотрит в −Z (для look_at).
static func door_gunner(parent: Node3D) -> Dictionary:
	var M2 := mats()
	var g := Node3D.new(); parent.add_child(g)
	var k := VehMeshKit.new()
	k.box(0.42, 0.12, 0.42, 0, 0.32, 0, M2.dark)
	k.cyl(0.19, 0.22, 0.62, 10, 0, 0.72, 0, M2.khaki, Vector3(0, 0, -0.15))
	k.sphere(0.15, 0.05, 1.12, 0, M2.skin)
	k.sphere(0.17, 0.05, 1.17, 0, M2.helmet, Vector3(1, 0.8, 1))
	k.box(0.06, 0.07, 0.2, 0.17, 1.12, 0, M2.black)
	for s in [-1, 1]:
		k.cyl_ab(0.06, 0.05, Vector3(0.05, 0.95, s * 0.2), Vector3(0.42, 0.86, s * 0.12), M2.khaki)
		k.cyl_ab(0.07, 0.06, Vector3(0, 0.35, s * 0.13), Vector3(0.36, 0.32, s * 0.14), M2.khaki)
		k.cyl_ab(0.06, 0.06, Vector3(0.36, 0.32, s * 0.14), Vector3(0.42, -0.05, s * 0.14), M2.khaki)
	k.cyl_ab(0.035, 0.035, Vector3(0.62, 0.28, 0), Vector3(0.62, 0.78, 0), M2.gunmetal, 8)
	g.add_child(k.instance(false))
	var gun := Node3D.new(); gun.position = Vector3(0.62, 0.78, 0); g.add_child(gun)
	var gk := VehMeshKit.new()
	gk.box(0.11, 0.13, 0.55, 0, 0.05, -0.12, M2.gunmetal)
	gk.cyl_ab(0.025, 0.022, Vector3(0, 0.06, -0.38), Vector3(0, 0.06, -1.15), M2.gunmetal)
	gk.cyl_ab(0.04, 0.04, Vector3(0, 0.06, -1.05), Vector3(0, 0.06, -1.2), M2.black)
	gk.box(0.16, 0.16, 0.18, 0.11, -0.08, -0.1, M2.olive)
	gun.add_child(gk.instance(false))
	gun.rotation.y = -PI / 2   # по умолчанию ствол наружу (+X)
	var muzzle := Node3D.new(); muzzle.position = Vector3(0, 0.06, -1.22); gun.add_child(muzzle)
	return {root = g, gun = gun, muzzle = muzzle}

static func _lights(body: Node3D, spec: Dictionary) -> Dictionary:
	var out := {}
	for key in spec:
		var s: Array = spec[key]
		out[key] = VehFx.glow_sprite(body, s[0], s[1], s[2])
	return out

## Полицейский вертолёт (сбиваемый).
static func build_police(body: Node3D) -> Dictionary:
	var M2 := mats()
	var st := [
		[3.30, .98, .10, .06, .06, 2.0], [3.12, .98, .78, .46, .40, 2.2], [2.70, 1.05, 1.36, .76, .58, 2.6],
		[1.90, 1.14, 1.66, .92, .64, 3.2], [.60, 1.20, 1.74, .98, .64, 3.6], [-.70, 1.24, 1.66, .94, .60, 3.4],
		[-1.55, 1.36, 1.22, .72, .40, 2.9], [-2.30, 1.52, .56, .32, .25, 2.3], [-4.50, 1.60, .40, .24, .20, 2.2],
		[-6.60, 1.66, .31, .19, .16, 2.2], [-7.15, 1.70, .22, .15, .12, 2.1], [-7.30, 1.71, .04, .03, .03, 2.0],
	]
	var white := Color("e9edf2"); var navy := Color("16306b"); var stripe := Color("1f4fb8")
	var redl := Color("d9262f"); var glassc := Color("0b1219"); var door := Color("07090c")
	var col := func(x: float, y: float, z: float, yc: float) -> Color:
		var h := (y - yc)
		var side := absf(x)
		# остекление носа и окна кабины
		if z > 2.35 and h > -0.45: return glassc
		if (z > 1.55 and z < 2.3 or z > 0.05 and z < 0.6) and h > 0.12 and h < 0.62 and side > 0.4: return glassc
		if z > 0.75 and z < 2.15 and h > -0.5 and h < 0.1 and side > 0.6: return door
		if h < -0.42: return navy
		if h > -0.32 and h < -0.1 and side > 0.3: return stripe
		if h >= -0.42 and h < -0.36 and side > 0.3: return redl
		return white
	var hull := MeshInstance3D.new()
	hull.mesh = VehMeshKit.loft(st, 40, 7.0, col)
	hull.material_override = _hull_mat(0.3)
	body.add_child(hull)
	var cowl_st := [[1.05, 2.08, .20, .06, .06, 2.4], [.80, 2.12, .86, .30, .12, 3], [-.20, 2.16, 1.06, .38, .14, 3.4],
		[-1.30, 2.12, .96, .32, .14, 3.2], [-1.85, 2.02, .50, .16, .12, 2.6], [-1.95, 2.0, .06, .03, .03, 2]]
	var cowl := MeshInstance3D.new()
	cowl.mesh = VehMeshKit.loft(cowl_st, 28, 6.0, func(_x, _y, _z, _yc): return Color("dfe4ea"))
	cowl.material_override = _hull_mat(0.35)
	body.add_child(cowl)
	var labels: Array = []
	for s in [-1, 1]:
		labels.append(VehModels.label(body, "ПОЛИЦИЯ", Vector3(s * 0.86, 1.0, -0.05), Vector3(0, PI / 2 * s, 0), 0.0055, navy))
		labels.append(VehModels.label(body, "RA-24617", Vector3(s * 0.2, 1.68, -5.0), Vector3(0, PI / 2 * s, 0), 0.0028, Color("1b2a44")))
	var k := VehMeshKit.new()
	var exhaust: Array = []
	for s in [-1, 1]:
		k.cyl_ab(0.11, 0.14, Vector3(s * 0.42, 2.12, -1.35), Vector3(s * 0.62, 2.22, -1.92), M2.dark, 12)
		var o := Node3D.new(); o.position = Vector3(s * 0.64, 2.23, -1.98); body.add_child(o); exhaust.append(o)
		k.box(0.04, 0.18, 0.36, s * 0.52, 2.18, 0.25, M2.black)
	k.cyl_ab(0.09, 0.07, Vector3(0, 2.4, 0), Vector3(0, 2.86, 0), M2.metal, 12)
	k.cyl(0.28, 0.32, 0.12, 16, 0, 2.55, 0, M2.metal)
	# киль, подфюзеляжный киль, стабилизатор
	k.box(0.08, 1.15, 0.5, 0, 2.1, -7.1, pm(Color("dfe4ea"), 0.35), Vector3(-0.45, 0, 0))
	k.box(0.06, 0.45, 0.25, 0, 1.25, -7.0, M2.dark, Vector3(0.3, 0, 0))
	k.box(2.3, 0.05, 0.42, 0, 1.66, -5.55, M2.dark)
	for s in [-1, 1]: k.box(0.05, 0.34, 0.38, s * 1.15, 1.7, -5.58, M2.dark)
	# полозья
	for s in [-1, 1]:
		var x: float = s * 1.02
		k.cyl_ab(0.045, 0.045, Vector3(x, 0.06, -1.9), Vector3(x, 0.06, 1.65), M2.skid)
		k.cyl_ab(0.045, 0.045, Vector3(x, 0.06, 1.65), Vector3(x, 0.24, 2.1), M2.skid)
		for z in [1.0, -1.05]:
			k.cyl_ab(0.05, 0.05, Vector3(s * 0.55, 0.62, z), Vector3(x * 0.98, 0.07, z + 0.05), M2.skid)
	k.cyl_ab(0.01, 0.006, Vector3(0, 2.0, 1.4), Vector3(0, 2.5, 1.0), M2.black, 6)
	# сдвинутая назад дверь правого борта
	k.box(0.05, 1.0, 1.3, 0.9, 1.12, 0.05, pm(Color("1f4fb8"), 0.4))
	k.sphere(0.05, 0.9, 1.4, 0.4, VehModels.emit(Color("ff3020"), 2.0))
	k.sphere(0.05, -0.9, 1.4, 0.4, VehModels.emit(Color("30ff70"), 2.0))
	body.add_child(k.instance())
	var main := rotor(body, 5.35, 0.22, 4, 0.3, 0.05)
	main.hub.position = Vector3(0, 2.88, 0)
	var tail := rotor(body, 0.86, 0.08, 2, 0.14, 0.025, "x")
	tail.hub.position = Vector3(0.17, 2.25, -7.2)
	var gunner := door_gunner(body)
	gunner.root.position = Vector3(0.38, 0.42, 1.85)
	var head := search_head(body, Vector3(0.32, 0.42, 2.35))
	var lights := _lights(body, {
		navR = [Color(1, 0.16, 0.1), 0.55, Vector3(0.9, 1.4, 0.4)], navG = [Color(0.16, 1, 0.4), 0.55, Vector3(-0.9, 1.4, 0.4)],
		tail = [Color(1, 1, 1), 0.45, Vector3(0, 1.72, -7.32)], strobe = [Color(1, 1, 1), 4.5, Vector3(0, 0.48, -1.2)],
		beaconTop = [Color(1, 0.06, 0.06), 1.1, Vector3(0, 2.42, -1.05)],
		flashR = [Color(1, 0.1, 0.1), 1.4, Vector3(-0.35, 0.5, 0.6)], flashB = [Color(0.16, 0.36, 1), 1.4, Vector3(0.35, 0.5, 0.6)],
	})
	return {kind = "police", hull = hull, main = main, tail = tail, gunner = gunner, turret = null,
		search_heads = [head], lights = lights, exhaust = exhaust, labels = labels,
		muzzle = gunner.muzzle, length = 10.6, rotor_r = 5.35,
		hitboxes = [
			{zone = "body", min = Vector3(-.9, .5, -1.7), max = Vector3(.9, 2.2, 3.3)},
			{zone = "engine", min = Vector3(-.55, 1.9, -1.95), max = Vector3(.55, 2.6, 1.05)},
			{zone = "boom", min = Vector3(-.3, 1.3, -6.6), max = Vector3(.3, 1.95, -1.7)},
			{zone = "tail", min = Vector3(-.2, 1.3, -7.6), max = Vector3(.35, 3.1, -6.5)},
		]}

## Тяжёлый ударный вертолёт (неуязвимый): тандемная кабина, крылья с блоками НУР, турель.
static func build_gunship(body: Node3D) -> Dictionary:
	var M2 := mats()
	var st := [
		[5.75, 1.28, .12, .07, .07, 2.0], [5.45, 1.30, .86, .52, .50, 2.4], [4.55, 1.58, 1.30, .86, .70, 2.7],
		[3.00, 1.84, 1.62, 1.06, .82, 3.0], [1.00, 2.00, 2.04, 1.22, .92, 3.5], [-1.50, 2.02, 2.04, 1.18, .88, 3.5],
		[-3.00, 2.12, 1.40, .82, .52, 2.9], [-4.10, 2.28, .78, .44, .34, 2.4], [-7.50, 2.46, .56, .34, .26, 2.3],
		[-10.10, 2.58, .44, .27, .21, 2.2], [-10.70, 2.62, .26, .16, .12, 2.1], [-10.85, 2.63, .05, .03, .03, 2.0],
	]
	var n := FastNoiseLite.new(); n.seed = 771; n.frequency = 0.35
	var col := func(x: float, y: float, z: float, _yc: float) -> Color:
		var v := n.get_noise_3d(x, y, z)
		var c := Color("262a27")
		if v > 0.25: c = Color("2f3430")
		elif v < -0.25: c = Color("1c201e")
		return c
	var hull := MeshInstance3D.new()
	hull.mesh = VehMeshKit.loft(st, 40, 6.0, col)
	hull.material_override = _hull_mat(0.55)
	body.add_child(hull)
	var cowl_st := [[2.30, 2.95, .30, .10, .08, 2.4], [1.90, 3.05, 1.40, .45, .20, 3], [0, 3.12, 1.78, .58, .22, 3.4],
		[-2.40, 3.05, 1.62, .48, .20, 3.2], [-3.30, 2.85, .70, .22, .15, 2.6], [-3.45, 2.82, .06, .03, .03, 2]]
	var cowl := MeshInstance3D.new()
	cowl.mesh = VehMeshKit.loft(cowl_st, 28, 6.0, func(_x, _y, _z, _yc): return Color("252926"))
	cowl.material_override = _hull_mat(0.6)
	body.add_child(cowl)
	var k := VehMeshKit.new()
	# фонари кабин (полусферы)
	var gl := StandardMaterial3D.new(); gl.albedo_color = Color(0.04, 0.06, 0.07, 0.92); gl.roughness = 0.03
	gl.metallic = 0.5; gl.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	gl.emission_enabled = true; gl.emission = Color(0.16, 0.02, 0.02)
	for c in [[4.25, 2.18, 0.78], [2.75, 2.62, 0.86]]:
		k.sphere(1.0, 0, c[1], c[0], gl, Vector3(c[2] * 0.82, c[2] * 0.72, c[2] * 1.3))
	var exhaust: Array = []
	for s in [-1, 1]:
		k.cyl_ab(0.24, 0.22, Vector3(s * 0.78, 3.05, 1.9), Vector3(s * 0.8, 3.05, 2.4), M2.dark, 14)
		k.cyl_ab(0.2, 0.26, Vector3(s * 0.86, 3.0, -2.2), Vector3(s * 1.25, 2.9, -3.05), M2.dark, 14)
		var o := Node3D.new(); o.position = Vector3(s * 1.3, 2.88, -3.15); body.add_child(o); exhaust.append(o)
	k.cyl_ab(0.12, 0.1, Vector3(0, 3.5, 0), Vector3(0, 4.05, 0), M2.metal, 12)
	k.cyl(0.42, 0.5, 0.16, 18, 0, 3.72, 0, M2.metal)
	# крылья с блоками НУР
	for s in [-1, 1]:
		var wx: float = s * 0.95
		k.box(2.6, 0.12, 1.25, wx + s * 1.3, 1.92 - 0.12, -0.3, M2.olive, Vector3(0, 0, s * -0.18))
		k.box(0.1, 0.4, 1.35, wx + s * 2.6, 1.92 - 0.38, -0.3, M2.olive)
		for p in [[1.2, 1.7], [2.2, 1.5]]:
			var px: float = wx + s * p[0]
			var py: float = 1.92 - 0.18 * p[0] - 0.55
			k.cyl(0.24, 0.24, p[1], 16, px, py, -0.15, M2.olive, Vector3(PI / 2, 0, 0))
			k.cyl(0.24, 0.12, 0.3, 16, px, py, -0.15 - p[1] / 2.0 - 0.15, M2.olive, Vector3(PI / 2, 0, 0))
			k.cyl(0.23, 0.23, 0.01, 16, px, py, -0.15 + p[1] / 2.0 + 0.01, M2.black, Vector3(PI / 2, 0, 0))
			k.cyl_ab(0.04, 0.04, Vector3(px, py + 0.25, -0.15), Vector3(px, 1.92 - 0.18 * p[0] - 0.06, -0.15), M2.dark, 8)
	# киль, стабилизатор
	k.box(0.14, 2.1, 0.9, 0, 3.3, -10.6, M2.olive, Vector3(-0.45, 0, 0))
	k.box(3.4, 0.08, 0.75, 0, 2.52, -9.0, M2.olive)
	# шасси
	for s in [-1, 1]:
		k.cyl_ab(0.06, 0.05, Vector3(s * 0.9, 1.25, -0.8), Vector3(s * 1.25, 0.35, -0.9), M2.dark, 8)
		k.cyl(0.34, 0.34, 0.24, 16, s * 1.28, 0.34, -0.9, M2.black, Vector3(0, 0, PI / 2))
	k.cyl_ab(0.05, 0.05, Vector3(0, 0.9, 3.6), Vector3(0, 0.28, 3.7), M2.dark, 8)
	k.cyl(0.24, 0.24, 0.18, 14, 0, 0.25, 3.7, M2.black, Vector3(0, 0, PI / 2))
	body.add_child(k.instance())
	var main := rotor(body, 8.6, 0.38, 5, 0.52, 0.07)
	main.hub.position = Vector3(0, 4.08, 0)
	var tail := rotor(body, 1.65, 0.12, 3, 0.22, 0.03, "x")
	tail.hub.position = Vector3(-0.26, 3.6, -11.1)
	# турель с миниганом: turret крутится по Y, barrels — по X; стволы смотрят в −Z узла
	var turret := Node3D.new(); turret.position = Vector3(0, 0.88, 4.75); body.add_child(turret)
	var tk := VehMeshKit.new(); tk.sphere(0.38, 0, 0, 0, M2.dark); turret.add_child(tk.instance(false))
	var barrels := Node3D.new(); barrels.position = Vector3(0, -0.05, 0.3); turret.add_child(barrels)
	var aim := Node3D.new(); aim.rotation.y = PI; barrels.add_child(aim)   # −Z узла aim = +Z модели
	var spinb := Node3D.new(); aim.add_child(spinb)
	var bk := VehMeshKit.new()
	for i in 6:
		var a := i * TAU / 6
		bk.cyl(0.03, 0.03, 1.3, 8, cos(a) * 0.08, sin(a) * 0.08, -0.65, M2.gunmetal, Vector3(PI / 2, 0, 0))
	for z in [-0.2, -1.1]: bk.torus(0.11, 0.025, 0, 0, z, M2.gunmetal, Vector3(PI / 2, 0, 0))
	spinb.add_child(bk.instance(false))
	var muzzle := Node3D.new(); muzzle.position = Vector3(0, 0, -1.35); aim.add_child(muzzle)
	var heads := [search_head(body, Vector3(0.55, 0.75, 3.4)), search_head(body, Vector3(-0.55, 0.75, 3.4))]
	var lights := _lights(body, {
		navR = [Color(1, 0.16, 0.1), 0.6, Vector3(3.6, 1.55, -0.3)], navG = [Color(0.16, 1, 0.4), 0.6, Vector3(-3.6, 1.55, -0.3)],
		tail = [Color(1, 1, 1), 0.5, Vector3(0, 2.62, -10.9)], strobe = [Color(1, 1, 1), 5.5, Vector3(0, 4.45, -10.8)],
		beaconTop = [Color(1, 0.06, 0.06), 1.3, Vector3(0, 3.5, -1.6)], beaconBot = [Color(1, 0.06, 0.06), 1.3, Vector3(0, 0.9, -0.5)],
	})
	return {kind = "gunship", hull = hull, main = main, tail = tail, gunner = null, turret = turret,
		barrels = barrels, spin_barrels = spinb, search_heads = heads, lights = lights, exhaust = exhaust, labels = [],
		muzzle = muzzle, length = 16.6, rotor_r = 8.6,
		hitboxes = [
			{zone = "body", min = Vector3(-1.05, .8, -3.2), max = Vector3(1.05, 3.4, 5.8)},
			{zone = "wing", min = Vector3(-3.7, 1.1, -1.0), max = Vector3(3.7, 2.2, .5)},
			{zone = "boom", min = Vector3(-.4, 1.9, -10.2), max = Vector3(.4, 3.0, -3.2)},
			{zone = "tail", min = Vector3(-.5, 2.2, -11.8), max = Vector3(.3, 4.6, -9.6)},
		]}
