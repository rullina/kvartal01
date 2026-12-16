extends Node3D
## Автомат в руках полиции из примитивов: ППС — АК с деревом, SWAT — чёрный с коллиматором.
## Локальные оси: −Z вдоль ствола, +Y вверх. Точки хвата: Grip (правая рука), Fore (левая),
## Muzzle (дуло). Когда хозяина убили, оружие отваливается и падает (drop()).

var muzzle: Marker3D
var grip: Marker3D
var fore: Marker3D
var flash: Node3D
var flash_light: OmniLight3D
var flash_t := 0.0
var swat := false

static var _mats := {}

static func _mat(key: String, c: Color, rough: float, metal := 0.0) -> StandardMaterial3D:
	if not _mats.has(key):
		var m := StandardMaterial3D.new()
		m.albedo_color = c; m.roughness = rough; m.metallic = metal
		_mats[key] = m
	return _mats[key]

## Внешняя модель (GLB, CC0/CC-BY): если файл есть — берём её, иначе собираем из примитивов.
## fit_len — длина модели по стволу в метрах, flip — повернуть на 180°, если дуло смотрит назад,
## offset — сдвиг так, чтобы пистолетная рукоять оказалась у маркера Grip.
const EXTERNAL := {
	# «AKS-74U», jeandiz (Sketchfab). В файле ещё разобранная копия и патроны — берём только узел Empty, без ПБС.
	false: {"path": "res://assets/characters/weapons/pps_aks74u.glb", "fit_len": 0.73, "flip": false, "tilt": -15.6,
		"only": "Empty", "drop": ["suppressor"], "offset": Vector3(0, 0, -0.1),
		"muzzle": Vector3(0, 0.035, -0.48), "grip": Vector3(0, -0.058, -0.049), "fore": Vector3(0, -0.04, -0.367)},
	# «HK 416 A7», r4m (Sketchfab). Ствол вдоль X.
	true: {"path": "res://assets/characters/weapons/swat_rifle.glb", "fit_len": 0.86, "flip": true,
		"only": "", "drop": [], "offset": Vector3(0, -0.06, -0.19),
		"muzzle": Vector3(0, 0.021, -0.573), "grip": Vector3(0, -0.087, -0.044), "fore": Vector3(0, -0.045, -0.32),
		# рядом с винтовкой в файле лежат патроны на подставке — вырезаем (координаты меша)
		"cut": [AABB(Vector3(-0.2, 0.04, -0.32), Vector3(0.45, 0.3, 0.22))]},
}
var external := false

func build(is_swat: bool) -> void:
	swat = is_swat
	var ext: Dictionary = EXTERNAL[is_swat]
	if ResourceLoader.exists(ext.path):
		external = _load_external(ext)
	if not external:
		if swat: _build_swat()
		else: _build_aks74u()
	_finish()
	if external:
		muzzle.position = ext.muzzle; grip.position = ext.grip; fore.position = ext.fore

func _load_external(ext: Dictionary) -> bool:
	var ps := load(ext.path) as PackedScene
	if ps == null: return false
	var n := ps.instantiate() as Node3D
	var meshes: Array[MeshInstance3D] = []
	var only: String = ext.get("only", "")
	for mi in n.find_children("*", "MeshInstance3D", true, false):
		var m := mi as MeshInstance3D
		var path := str(n.get_path_to(m))
		var keep := only == "" or ("/" + only + "/") in ("/" + path)
		for d in ext.get("drop", []):
			if (d as String) in path.to_lower(): keep = false
		if keep:
			meshes.append(m)
			if ext.has("cut"): m.mesh = _cut_mesh(ext.path + str(path), m.mesh, ext.cut)
		else: m.queue_free()
	if meshes.is_empty():
		n.free(); return false
	var box := AABB(); var first := true
	for m in meshes:
		var b := _rel(m, n) * m.get_aabb()
		box = b if first else box.merge(b); first = false
	var holder := Node3D.new(); holder.name = "Model"
	add_child(holder)
	holder.add_child(n)
	var sz := box.size
	var basis := Basis()
	if sz.x >= sz.y and sz.x >= sz.z: basis = Basis(Vector3.UP, PI / 2)
	elif sz.y > sz.z: basis = Basis(Vector3.RIGHT, -PI / 2)
	if ext.flip: basis = Basis(Vector3.UP, PI) * basis
	basis = Basis(Vector3.RIGHT, deg_to_rad(ext.get("tilt", 0.0))) * basis
	var k: float = ext.fit_len / max(sz.x, max(sz.y, sz.z))
	holder.transform = Transform3D(basis.scaled(Vector3.ONE * k), Vector3.ZERO)
	holder.position = -(holder.transform.basis * box.get_center()) + (ext.offset as Vector3)
	return true

static var _cut_cache := {}

## Удаляет треугольники, центр которых попал в один из боксов (лишние предметы в файле модели).
static func _cut_mesh(key: String, mesh: Mesh, boxes: Array) -> Mesh:
	if _cut_cache.has(key): return _cut_cache[key]
	var out := ArrayMesh.new()
	for si in mesh.get_surface_count():
		var arr := mesh.surface_get_arrays(si)
		var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
		var idx: PackedInt32Array = arr[Mesh.ARRAY_INDEX]
		var keep := PackedInt32Array()
		for t in range(0, idx.size(), 3):
			var c := (v[idx[t]] + v[idx[t + 1]] + v[idx[t + 2]]) / 3.0
			var inside := false
			for b in boxes:
				if (b as AABB).has_point(c): inside = true; break
			if not inside:
				keep.append(idx[t]); keep.append(idx[t + 1]); keep.append(idx[t + 2])
		arr[Mesh.ARRAY_INDEX] = keep
		for ci in [Mesh.ARRAY_CUSTOM0, Mesh.ARRAY_CUSTOM1, Mesh.ARRAY_CUSTOM2, Mesh.ARRAY_CUSTOM3]:
			arr[ci] = null
		out.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arr)
		out.surface_set_material(si, mesh.surface_get_material(si))
	_cut_cache[key] = out
	return out

static func _rel(m: Node, root: Node) -> Transform3D:
	var t := Transform3D()
	var c := m
	while c != null and c != root:
		if c is Node3D: t = (c as Node3D).transform * t
		c = c.get_parent()
	return t

## ППС: АКС-74У — короткий ствол с пламегасителем, складной рамочный приклад, магазин «рыжий».
func _build_aks74u() -> void:
	var steel := _mat("steel", Color(0.08, 0.08, 0.085), 0.4, 0.75)
	var poly := _mat("plum", Color(0.17, 0.09, 0.08), 0.6)
	var mag_m := _mat("bakelite", Color(0.34, 0.13, 0.06), 0.5)
	var wood := _mat("wood", Color(0.36, 0.17, 0.07), 0.55)
	_box(Vector3(0.048, 0.062, 0.29), Vector3(0, 0.0, -0.13), steel)          # ствольная коробка
	_box(Vector3(0.044, 0.018, 0.25), Vector3(0, 0.038, -0.13), steel)        # крышка
	var rear := _box(Vector3(0.03, 0.03, 0.05), Vector3(0, 0.05, -0.27), steel)  # целик/откидная крышка
	rear.rotation.x = -0.15
	_box(Vector3(0.052, 0.056, 0.14), Vector3(0, -0.002, -0.34), wood)        # цевьё
	_box(Vector3(0.042, 0.03, 0.13), Vector3(0, 0.044, -0.34), poly)          # газовая трубка
	_cyl(0.011, 0.1, Vector3(0, 0.01, -0.46), steel)                          # ствол
	_cyl(0.019, 0.075, Vector3(0, 0.01, -0.535), steel)                       # пламегаситель
	_cyl(0.0075, 0.06, Vector3(0, 0.055, -0.42), steel).rotation = Vector3(0, 0, 0)  # мушка
	# изогнутый магазин из трёх сегментов
	var segs := [[Vector3(0, -0.06, -0.205), 0.18], [Vector3(0, -0.12, -0.225), 0.42], [Vector3(0, -0.175, -0.26), 0.7]]
	for sg in segs:
		var b := _box(Vector3(0.032, 0.068, 0.07), sg[0], mag_m); b.rotation.x = sg[1]
	var pg := _box(Vector3(0.032, 0.1, 0.042), Vector3(0, -0.075, -0.035), poly); pg.rotation.x = -0.32
	_box(Vector3(0.012, 0.02, 0.07), Vector3(0, -0.04, -0.09), steel)          # спуск. скоба
	# рамочный приклад: две тяги и затыльник
	for x in [-0.018, 0.018]:
		var r := _box(Vector3(0.009, 0.012, 0.26), Vector3(x, -0.0 - 0.02 * (0 if x < 0 else 1), 0.13), steel)
		r.rotation.x = 0.06 if x < 0 else 0.0
	_box(Vector3(0.04, 0.11, 0.018), Vector3(0, -0.03, 0.26), steel)

## SWAT: AR-подобная винтовка: планка, коллиматор, цевьё-рельсы, тактическая рукоять, телескоп. приклад.
func _build_swat() -> void:
	var dark := _mat("dark", Color(0.055, 0.055, 0.06), 0.45, 0.55)
	var poly := _mat("poly", Color(0.075, 0.075, 0.075), 0.7)
	var lens := _mat("lens", Color(0.25, 0.45, 0.6), 0.1, 0.6)
	_box(Vector3(0.045, 0.07, 0.2), Vector3(0, -0.005, -0.1), dark)          # нижний ресивер
	_box(Vector3(0.05, 0.05, 0.24), Vector3(0, 0.05, -0.14), dark)           # верхний
	_box(Vector3(0.024, 0.012, 0.44), Vector3(0, 0.081, -0.24), poly)        # планка
	_box(Vector3(0.058, 0.058, 0.26), Vector3(0, 0.03, -0.39), poly)         # цевьё
	for sx in [-1, 1]:
		_box(Vector3(0.006, 0.02, 0.24), Vector3(0.031 * sx, 0.03, -0.39), dark)  # боковые рельсы
	_cyl(0.011, 0.2, Vector3(0, 0.03, -0.6), dark)                           # ствол
	_cyl(0.017, 0.06, Vector3(0, 0.03, -0.72), dark)                          # ДТК
	var mag := _box(Vector3(0.028, 0.17, 0.07), Vector3(0, -0.1, -0.16), dark); mag.rotation.x = 0.12
	var pg := _box(Vector3(0.032, 0.1, 0.04), Vector3(0, -0.07, -0.02), poly); pg.rotation.x = -0.35
	_box(Vector3(0.03, 0.09, 0.035), Vector3(0, -0.05, -0.42), poly)          # тактическая рукоять
	_box(Vector3(0.026, 0.026, 0.2), Vector3(0, 0.03, 0.08), dark)            # буферная трубка
	_box(Vector3(0.044, 0.075, 0.12), Vector3(0, 0.01, 0.17), poly)            # приклад
	_box(Vector3(0.046, 0.115, 0.02), Vector3(0, -0.005, 0.235), poly)
	# коллиматор (EOTech-подобный): корпус + окно
	_box(Vector3(0.05, 0.022, 0.1), Vector3(0, 0.098, -0.17), dark)
	for sx in [-1, 1]:
		_box(Vector3(0.008, 0.05, 0.08), Vector3(0.022 * sx, 0.13, -0.17), dark)
	_box(Vector3(0.05, 0.01, 0.08), Vector3(0, 0.158, -0.17), dark)
	var l := _box(Vector3(0.036, 0.034, 0.003), Vector3(0, 0.128, -0.21), lens)
	l.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	_box(Vector3(0.022, 0.026, 0.07), Vector3(0.038, 0.03, -0.47), dark)      # фонарь
	_cyl(0.012, 0.004, Vector3(0.038, 0.03, -0.506), _mat("lamp", Color(0.9, 0.9, 0.8), 0.2))

func _finish() -> void:
	muzzle = _marker("Muzzle", Vector3(0, 0.03, -0.76) if swat else Vector3(0, 0.01, -0.58))
	grip = _marker("Grip", Vector3(0, -0.09, -0.07))
	fore = _marker("Fore", Vector3(0, -0.07, -0.42) if swat else Vector3(0, -0.03, -0.34))
	# Вспышка выстрела: крестик из двух квадов + короткий свет.
	flash = Node3D.new(); muzzle.add_child(flash); flash.visible = false
	var fm := StandardMaterial3D.new()
	fm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	fm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	fm.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	fm.albedo_color = Color(1.0, 0.75, 0.35)
	fm.albedo_texture = _flash_tex()
	fm.cull_mode = BaseMaterial3D.CULL_DISABLED
	for r in [0.0, PI / 2]:
		var q := MeshInstance3D.new(); var qm := QuadMesh.new(); qm.size = Vector2(0.14, 0.32)
		q.mesh = qm; q.material_override = fm; q.rotation = Vector3(PI / 2, 0, r)
		q.position.z = -0.12
		q.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		flash.add_child(q)
	flash_light = OmniLight3D.new()
	flash_light.light_color = Color(1.0, 0.7, 0.35); flash_light.light_energy = 0.0
	flash_light.omni_range = 7.0; flash_light.shadow_enabled = false
	muzzle.add_child(flash_light)

func fire_flash() -> void:
	flash_t = 0.06
	flash.visible = true
	flash.rotation.z = randf() * TAU
	flash_light.light_energy = 4.0

func _process(dt: float) -> void:
	if flash_t > 0.0:
		flash_t -= dt
		if flash_t <= 0.0:
			flash.visible = false; flash_light.light_energy = 0.0

## Оружие падает из рук: становится RigidBody3D на слое обломков (5).
func drop(vel: Vector3) -> void:
	var gt := global_transform
	var body := RigidBody3D.new()
	body.collision_layer = 16; body.collision_mask = 1 | 4
	body.mass = 3.5
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(0.06, 0.12, 0.85)
	cs.shape = sh; cs.position.z = -0.2; body.add_child(cs)
	var scene_root := get_tree().current_scene
	scene_root.add_child(body)
	body.global_transform = gt
	get_parent().remove_child(self)
	body.add_child(self)
	transform = Transform3D.IDENTITY
	body.linear_velocity = vel + Vector3(randf_range(-1, 1), 1.5, randf_range(-1, 1))
	body.angular_velocity = Vector3(randf_range(-4, 4), randf_range(-4, 4), randf_range(-4, 4))
	flash.visible = false; flash_light.light_energy = 0.0

func _box(size: Vector3, pos: Vector3, m: Material) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size
	mi.mesh = bm; mi.material_override = m; mi.position = pos
	add_child(mi); return mi

func _cyl(r: float, length: float, pos: Vector3, m: Material) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var cm := CylinderMesh.new()
	cm.top_radius = r; cm.bottom_radius = r; cm.height = length; cm.radial_segments = 8
	mi.mesh = cm; mi.material_override = m; mi.position = pos; mi.rotation.x = PI / 2
	add_child(mi); return mi

func _marker(n: String, pos: Vector3) -> Marker3D:
	var m := Marker3D.new(); m.name = n; m.position = pos; add_child(m); return m

static var _ftex: Texture2D
static func _flash_tex() -> Texture2D:
	if _ftex: return _ftex
	var s := 64
	var img := Image.create(s, s, false, Image.FORMAT_RGBA8)
	for y in s:
		for x in s:
			var p := Vector2((x + 0.5) / s * 2.0 - 1.0, (y + 0.5) / s * 2.0 - 1.0)
			var a: float = clamp(1.0 - (abs(p.x) * 2.2 + p.length() * 0.6), 0.0, 1.0)
			img.set_pixel(x, y, Color(1, 1, 1, a * a))
	_ftex = ImageTexture.create_from_image(img)
	return _ftex
