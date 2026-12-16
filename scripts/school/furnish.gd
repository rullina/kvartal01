extends RefCounted
## Наполнение школы: мебель, доски, плакаты, шторы, лампы, спортзал, гардероб, столовая, библиотека.
## Статичные детали идут в общий меш school.kit, парты и стулья — отдельные RigidBody (заморожены
## до взрыва), шторы — MultiMesh со своим шейдером.

var s: School
var kit: SchoolMeshKit
var lamps: SchoolMeshKit
var hall_lamps: SchoolMeshKit
var rng := RandomNumberGenerator.new()
var desk_mesh: ArrayMesh
var chair_mesh: ArrayMesh
var curtain_xf := {"heavy": [], "tulle": [], "drape": []}

const WOOD := Color(0.55, 0.36, 0.2, 0.55)
const WOOD_D := Color(0.36, 0.22, 0.12, 0.5)
const LAM := Color(0.78, 0.7, 0.55, 0.45)
const METAL := Color(0.25, 0.27, 0.29, 0.4)
const GREEN_M := Color(0.2, 0.38, 0.3, 0.45)
const WHITE := Color(0.92, 0.92, 0.9, 0.6)

func build(school: School) -> void:
	s = school
	kit = s.kit
	lamps = SchoolMeshKit.new()
	hall_lamps = SchoolMeshKit.new()
	rng.seed = 7
	_prop_meshes()
	for r in s.rooms:
		var n: String = r.name
		if n.begins_with("101"): _classroom(r, "primary")
		elif n.begins_with("102"): _classroom(r, "math")
		elif n.begins_with("103"): _classroom(r, "russian")
		elif n.begins_with("201"): _classroom(r, "chem")
		elif n.begins_with("202"): _classroom(r, "phys")
		elif n.begins_with("203"): _classroom(r, "hist")
		elif n.begins_with("204"): _computers(r)
		elif n.begins_with("Коридор"): _corridor(r)
		elif n == "Столовая": _canteen(r)
		elif n == "Библиотека": _library(r)
		elif n == "Учительская": _teachers(r)
		elif n == "Туалет": _wc(r)
		elif n == "Вестибюль": _vestibule(r)
		elif n == "Фойе и гардероб": _foyer(r)
		elif n.begins_with("Раздевалка"): _changing(r)
		elif n == "Спортзал": _gym(r)
		if not n.begins_with("Спортзал"): _ceiling_lamps(r)
	_curtains()
	for pair in [[lamps, s.lamp_mat, "Lamps"], [hall_lamps, s.hall_lamp_mat, "HallLamps"]]:
		var lm := MeshInstance3D.new(); lm.name = pair[2]; lm.mesh = (pair[0] as SchoolMeshKit).commit(pair[1])
		lm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		s.add_child(lm)

# ------------------------------------------------------------ общие детали
func label(text: String, pos: Vector3, rot_y: float, size := 48, col := Color.WHITE, px := 0.004, outline := 0) -> Label3D:
	var l := Label3D.new()
	l.text = text; l.font_size = size; l.pixel_size = px; l.modulate = col
	l.outline_size = outline; l.double_sided = false
	l.position = pos; l.rotation.y = rot_y
	l.shaded = true
	s.add_child(l)
	return l

func solid(c: Vector3, sz: Vector3) -> void:
	s._solid(c, sz)

## Поворот «лицом» к нормали стены: 0 — смотрит на +Z.
func face_rot(n: Vector3) -> float:
	return atan2(n.x, n.z)

func _prop_meshes() -> void:
	var k := SchoolMeshKit.new()
	# парта двухместная: столешница 1.2×0.5, металлический каркас, полка
	k.box(Vector3(0, 0.74, 0), Vector3(0.5, 0.03, 1.2), LAM)
	k.box(Vector3(0, 0.725, 0), Vector3(0.52, 0.02, 1.22), WOOD_D)
	for z in [-0.55, 0.55]:
		k.box(Vector3(0, 0.36, z), Vector3(0.04, 0.72, 0.04), GREEN_M)
		k.box(Vector3(0, 0.03, z), Vector3(0.46, 0.04, 0.05), GREEN_M)
	k.box(Vector3(0.05, 0.6, 0), Vector3(0.32, 0.02, 1.1), Color(0.6, 0.55, 0.45, 0.6))
	k.box(Vector3(0, 0.66, 0), Vector3(0.02, 0.1, 1.1), GREEN_M)
	desk_mesh = k.commit(s.props_mat)
	var c := SchoolMeshKit.new()
	c.box(Vector3(0, 0.45, 0), Vector3(0.4, 0.025, 0.4), LAM)
	c.box(Vector3(0.18, 0.72, 0), Vector3(0.02, 0.22, 0.38), LAM)
	for p in [Vector2(-0.17, -0.17), Vector2(-0.17, 0.17), Vector2(0.17, -0.17), Vector2(0.17, 0.17)]:
		c.box(Vector3(p.x, 0.22, p.y), Vector3(0.025, 0.44, 0.025), GREEN_M)
	for z in [-0.17, 0.17]:
		c.box(Vector3(0.18, 0.6, z), Vector3(0.02, 0.32, 0.02), GREEN_M)
	chair_mesh = c.commit(s.props_mat)

## Подвижный предмет (заморожен до взрыва, пули оставляют дырки).
func body(mesh: Mesh, xf: Transform3D, mass: float) -> RigidBody3D:
	var rb := RigidBody3D.new()
	rb.collision_layer = 1; rb.collision_mask = 1 | (1 << 4)
	rb.freeze_mode = RigidBody3D.FREEZE_MODE_STATIC; rb.freeze = true
	rb.mass = mass
	var mi := MeshInstance3D.new(); mi.mesh = mesh; rb.add_child(mi)
	preload("res://scripts/school/furniture_physics.gd").configure(rb, mesh == desk_mesh)
	s.add_child(rb)
	rb.global_transform = xf
	s.props.append(rb)
	return rb

func desk(p: Vector3, yaw: float) -> void:
	body(desk_mesh, Transform3D(Basis(Vector3.UP, yaw), p), 14.0)

func chair(p: Vector3, yaw: float) -> void:
	var b := Basis(Vector3.UP, yaw + rng.randf_range(-0.15, 0.15))
	body(chair_mesh, Transform3D(b, p), 4.0)

func cabinet(c: Vector3, w: float, h: float, d: float, n: Vector3, col := WOOD, glass := true) -> void:
	# шкаф у стены, n — нормаль от стены в комнату
	var ax := Vector3(n.z, 0, -n.x)
	var b := Basis(ax, Vector3.UP, n)
	kit.box(c + Vector3(0, h * 0.5, 0), Vector3(w, h, d), col, b)
	var doors := maxi(1, roundi(w / 0.5))
	for i in doors:
		var off := (i - (doors - 1) * 0.5) * (w / doors)
		var dc := col.darkened(0.15)
		kit.box(c + ax * off + n * (d * 0.5 + 0.01) + Vector3(0, h * 0.27, 0), Vector3(w / doors - 0.03, h * 0.5, 0.02), dc, b)
		if glass:
			kit.box(c + ax * off + n * (d * 0.5 + 0.01) + Vector3(0, h * 0.76, 0), Vector3(w / doors - 0.06, h * 0.42, 0.015), Color(0.35, 0.42, 0.45, 0.1), b)
			for sh in 3:
				for bk in 5:
					var bc := Color.from_hsv(rng.randf(), 0.5, rng.randf_range(0.3, 0.7), 0.8)
					var bw := rng.randf_range(0.03, 0.06)
					var bh := rng.randf_range(0.17, 0.25)
					kit.box(c + ax * (off - w / doors * 0.35 + bk * 0.075) + n * 0.0 + Vector3(0, h * 0.58 + sh * 0.15 + bh * 0.5 - 0.06, 0), Vector3(bw, bh, d * 0.6), bc, b)
		kit.box(c + ax * (off + w / doors * 0.35) + n * (d * 0.5 + 0.03) + Vector3(0, h * 0.5, 0), Vector3(0.02, 0.1, 0.02), METAL, b)
	solid(c + Vector3(0, h * 0.5, 0), Vector3(abs(ax.x) * w + abs(n.x) * d, h, abs(ax.z) * w + abs(n.z) * d))

func table(c: Vector3, sx: float, sz: float, h := 0.76, top := WOOD, legs := METAL) -> void:
	kit.box(c + Vector3(0, h - 0.015, 0), Vector3(sx, 0.03, sz), top)
	for p in [Vector2(-1, -1), Vector2(-1, 1), Vector2(1, -1), Vector2(1, 1)]:
		kit.box(c + Vector3(p.x * (sx * 0.5 - 0.05), (h - 0.03) * 0.5, p.y * (sz * 0.5 - 0.05)), Vector3(0.04, h - 0.03, 0.04), legs)
	solid(c + Vector3(0, h * 0.5, 0), Vector3(sx, h, sz))

func bench(c: Vector3, length: float, along_x: bool) -> void:
	var sz := Vector3(length, 0.04, 0.32) if along_x else Vector3(0.32, 0.04, length)
	kit.box(c + Vector3(0, 0.44, 0), sz, WOOD)
	for t in [-0.42, 0.42]:
		var o := Vector3(t * length, 0, 0) if along_x else Vector3(0, 0, t * length)
		kit.box(c + o + Vector3(0, 0.21, 0), Vector3(0.04, 0.42, 0.3) if along_x else Vector3(0.3, 0.42, 0.04), METAL)
	solid(c + Vector3(0, 0.23, 0), Vector3(sz.x, 0.46, sz.z))

func plant(c: Vector3, big := false) -> void:
	var r := 0.22 if big else 0.09
	var h := 0.45 if big else 0.14
	kit.box(c + Vector3(0, h * 0.5, 0), Vector3(r * 2, h, r * 2), Color(0.55, 0.3, 0.2, 0.8))
	var leaves := 14 if big else 6
	for i in leaves:
		var a := rng.randf() * TAU
		var l := rng.randf_range(0.25, 0.9) * (1.0 if big else 0.3)
		var tip := c + Vector3(cos(a) * l * 0.5, h + l * rng.randf_range(0.6, 1.4), sin(a) * l * 0.5)
		kit.rod(c + Vector3(0, h, 0), tip, 0.012 if big else 0.006, Color(0.2, 0.42, 0.18, 0.6), 4)
		kit.box(tip, Vector3(0.34, 0.015, 0.15) * (1.0 if big else 0.45), Color(0.18, 0.45 + rng.randf() * 0.15, 0.17, 0.6), Basis(Vector3.UP, a).rotated(Vector3(cos(a), 0, sin(a)).cross(Vector3.UP), 0.4))

## Доска на стене: центр (у стены), нормаль в комнату.
func blackboard(c: Vector3, n: Vector3, text: String, w := 3.6) -> void:
	var ax := Vector3(n.z, 0, -n.x)
	var b := Basis(ax, Vector3.UP, n)
	kit.box(c, Vector3(w + 0.12, 1.32, 0.05), WOOD_D, b)
	kit.box(c + n * 0.03, Vector3(w, 1.2, 0.02), Color(0.12, 0.2, 0.15, 0.85), b)
	kit.box(c + n * 0.08 - Vector3(0, 0.64, 0), Vector3(w, 0.03, 0.1), WOOD_D, b)
	for i in 3:
		kit.box(c + n * 0.08 - Vector3(0, 0.62, 0) + ax * (0.3 + i * 0.12), Vector3(0.08, 0.015, 0.015), WHITE, b)
	var l := label(text, c + n * 0.045 + Vector3(0, 0.1, 0), face_rot(n), 44, Color(0.92, 0.94, 0.9, 0.92), 0.0042)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT
	l.width = w / 0.0042 * 0.9
	l.autowrap_mode = TextServer.AUTOWRAP_WORD

func poster(c: Vector3, n: Vector3, w: float, h: float, bg: Color, title: String, body_text := "", tcol := Color(0.1, 0.1, 0.1)) -> void:
	var ax := Vector3(n.z, 0, -n.x)
	var b := Basis(ax, Vector3.UP, n)
	kit.box(c, Vector3(w + 0.04, h + 0.04, 0.015), Color(0.85, 0.85, 0.82, 0.8), b)
	kit.box(c + n * 0.009, Vector3(w, h, 0.01), Color(bg.r, bg.g, bg.b, 0.8), b)
	if title != "":
		label(title, c + n * 0.016 + Vector3(0, h * 0.36, 0), face_rot(n), 32, tcol, min(0.0025, w / 420.0))
	if body_text != "":
		var l := label(body_text, c + n * 0.016 - Vector3(0, h * 0.06, 0), face_rot(n), 24, tcol.lightened(0.15), min(0.0022, w / 380.0))
		l.autowrap_mode = TextServer.AUTOWRAP_WORD; l.width = w * 0.9 / l.pixel_size

func picture(c: Vector3, n: Vector3, w: float, h: float, tex: Texture2D, frame := WOOD_D) -> void:
	var ax := Vector3(n.z, 0, -n.x)
	var b := Basis(ax, Vector3.UP, n)
	kit.box(c, Vector3(w + 0.06, h + 0.06, 0.03), frame, b)
	var mi := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2(w, h); mi.mesh = q
	var m := StandardMaterial3D.new(); m.albedo_texture = tex; m.roughness = 0.6
	mi.material_override = m
	s.add_child(mi)
	mi.global_transform = Transform3D(b, c + n * 0.017)

func portrait(c: Vector3, n: Vector3, name: String) -> void:
	var img := Image.create(48, 64, false, Image.FORMAT_RGB8)
	var bg := Color.from_hsv(rng.randf_range(0.05, 0.12), 0.35, 0.35)
	img.fill(bg)
	for y in 64:
		for x in 48:
			var dx := (x - 24) / 11.0; var dy := (y - 24) / 14.0
			if dx * dx + dy * dy < 1.0: img.set_pixel(x, y, Color(0.78, 0.62, 0.5) * (0.85 + 0.15 * (1.0 - dx)))
			var hx := (x - 24) / 13.0; var hy := (y - 16) / 9.0
			if hx * hx + hy * hy < 1.0 and y < 20: img.set_pixel(x, y, Color(0.18, 0.13, 0.1))
			if y > 40 and abs(x - 24) < 8 + (y - 40) * 0.8: img.set_pixel(x, y, Color(0.1, 0.1, 0.12))
	picture(c, n, 0.42, 0.56, ImageTexture.create_from_image(img), Color(0.6, 0.48, 0.2, 0.3))
	label(name, c + n * 0.02 - Vector3(0, 0.36, 0), face_rot(n), 28, Color(0.15, 0.12, 0.1), 0.0025)

func periodic_table() -> Texture2D:
	var img := Image.create(180, 110, false, Image.FORMAT_RGB8)
	img.fill(Color(0.95, 0.94, 0.88))
	var layout := ["1000000000000000001", "1100000000001111111", "1100000000001111111", "1111111111111111111",
		"1111111111111111111", "1111111111111111111", "1111111111111111111"]
	for r in 7:
		for c in 19:
			if layout[r][c] != "1": continue
			var col := Color(0.95, 0.6, 0.6) if c < 2 else (Color(0.95, 0.85, 0.5) if c >= 12 else Color(0.6, 0.75, 0.95))
			if c >= 17: col = Color(0.7, 0.9, 0.7)
			for y in 12:
				for x in 8:
					img.set_pixel(5 + c * 9 + x, 10 + r * 13 + y, col if (x > 0 and y > 0) else Color(0.3, 0.3, 0.3))
	return ImageTexture.create_from_image(img)

# Рамка, изображение и коллизия перемещаются вместе при потере подвеса.
func framed(c: Vector3, n: Vector3, w: float, h: float, tex: Texture2D) -> void:
	var frame := RigidBody3D.new()
	frame.freeze = true
	frame.collision_layer = 16
	frame.collision_mask = 1
	frame.mass = 1.8 * w * h
	frame.add_to_group("school_print")
	var basis := Basis(Vector3(n.z,0,-n.x), Vector3.UP,n)
	frame.transform = Transform3D(basis, c)
	var rim := SchoolMeshKit.new()
	rim.box(Vector3.ZERO,Vector3(w+0.08,h+0.08,0.04),WOOD_D)
	rim.box(Vector3(0,0,0.022),Vector3(w+0.026,h+0.026,0.01),Color(0.84,0.66,0.32,0.45))
	var wood := MeshInstance3D.new()
	wood.mesh = rim.commit(s.props_mat)
	frame.add_child(wood)
	var art := MeshInstance3D.new()
	var quad := QuadMesh.new()
	quad.size = Vector2(w,h)
	art.mesh = quad
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = tex
	mat.roughness = 0.82
	mat.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	art.material_override = mat
	art.position.z = 0.029
	frame.add_child(art)
	var col := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = Vector3(w+0.08,h+0.08,0.045)
	col.shape = sh
	frame.add_child(col)
	s.add_child(frame)
	var anchor := c + Vector3.UP * (h*0.5-0.06)
	for wall in s.walls:
		if not wall.world_aabb().grow(0.09).has_point(anchor) or not wall.supports_point(anchor): continue
		wall.cells_changed.connect(func(): _check_hook(wall, frame, anchor, n))
		break

static func _check_hook(wall: Node, frame: RigidBody3D, anchor: Vector3, normal: Vector3) -> void:
	if not is_instance_valid(frame) or not frame.freeze or wall.supports_point(anchor): return
	frame.freeze = false
	frame.linear_velocity = normal * 0.65
	frame.angular_velocity = normal.cross(Vector3.UP) * 1.15

func clock(c: Vector3, n: Vector3) -> void:
	var b := Basis(Vector3(n.z, 0, -n.x), Vector3.UP, n)
	kit.box(c, Vector3(0.34, 0.34, 0.05), WHITE, b)
	kit.box(c + n * 0.03, Vector3(0.02, 0.13, 0.01), Color(0.1, 0.1, 0.1, 0.5), b.rotated(n, 0.5))
	kit.box(c + n * 0.032, Vector3(0.015, 0.09, 0.01), Color(0.1, 0.1, 0.1, 0.5), b.rotated(n, 2.4))

# ------------------------------------------------------------ кабинеты
func _classroom(r: Dictionary, kind: String) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	var x0 := rc.position.x + 0.1; var x1 := rc.end.x - 0.1
	var z0 := rc.position.y + 0.1; var z1 := rc.end.y - 0.2
	var zc := (z0 + z1) * 0.5
	var east := Vector3(1, 0, 0)
	# доска на западной стене
	var texts := {
		"primary": "Четырнадцатое декабря\nКлассная работа\nМама мыла раму.",
		"math": "14 декабря\nКлассная работа\nx² + 5x − 6 = 0\nD = b² − 4ac = 49",
		"russian": "Четырнадцатое декабря\nСочинение\n«Зимнее утро»",
		"chem": "14.12\nH₂SO₄ + 2NaOH → Na₂SO₄ + 2H₂O\nД/з: §24, упр. 3",
		"phys": "14.12\nЗакон Ома\nI = U / R\nF = ma",
		"hist": "География. Самостоятельная работа\nНазовите соседние государства.\nВремя пошло.",
	}
	blackboard(Vector3(x0 + 0.02, y + 1.55, zc - 0.3), east, texts.get(kind, ""))
	clock(Vector3(x0 + 0.02, y + 2.65, zc - 0.3), east)
	# стол учителя и стул
	table(Vector3(x0 + 1.5, y, z1 - 2.2), 0.7, 1.3, 0.76, WOOD)
	kit.box(Vector3(x0 + 1.5, y + 0.8, z1 - 2.5), Vector3(0.25, 0.05, 0.35), Color(0.85, 0.85, 0.8, 0.6))
	kit.box(Vector3(x0 + 1.5, y + 0.79, z1 - 1.8), Vector3(0.3, 0.02, 0.22), Color(0.2, 0.35, 0.6, 0.6))
	chair(Vector3(x0 + 0.85, y, z1 - 2.2), PI)
	if kind == "chem":
		# вытяжной шкаф и демонстрационный стол с раковиной
		var jar := preload("res://scripts/school/fire/fuel_jar.gd").new()
		jar.position = Vector3(x0 + 1.84, y + 1.04, zc - 0.5)
		s.add_child(jar)
		cabinet(Vector3(x0 + 0.45, y, z0 + 0.9), 1.4, 2.2, 0.8, east, Color(0.85, 0.85, 0.82, 0.4), true)
		table(Vector3(x0 + 1.6, y, zc - 0.3), 0.8, 2.4, 0.9, Color(0.15, 0.15, 0.17, 0.25))
		kit.box(Vector3(x0 + 1.6, y + 0.91, zc + 0.5), Vector3(0.4, 0.02, 0.4), Color(0.6, 0.6, 0.62, 0.2))
		for i in 6:
			kit.rod(Vector3(x0 + 1.5, y + 0.9, zc - 1.2 + i * 0.15), Vector3(x0 + 1.5, y + 1.1, zc - 1.2 + i * 0.15), 0.025, Color(0.7, 0.85, 0.9, 0.1), 6)
	if kind == "phys":
		table(Vector3(x0 + 1.6, y, zc - 0.3), 0.8, 2.4, 0.9, WOOD_D)
		kit.box(Vector3(x0 + 1.6, y + 1.0, zc - 0.8), Vector3(0.3, 0.2, 0.4), Color(0.2, 0.3, 0.55, 0.4))
		kit.rod(Vector3(x0 + 1.6, y + 0.9, zc + 0.3), Vector3(x0 + 1.6, y + 1.5, zc + 0.3), 0.015, METAL)
		kit.box(Vector3(x0 + 1.6, y + 1.2, zc + 0.3), Vector3(0.1, 0.1, 0.1), Color(0.8, 0.6, 0.2, 0.3))
	# парты: 3 ряда вдоль окон, ученики смотрят на запад (свет слева)
	var cols := [z0 + 1.35, zc + 0.05, z1 - 1.5]
	var x := x0 + 3.1
	while x < x1 - 1.0:
		for zcol in cols:
			desk(Vector3(x, y, zcol), 0.0)
			for side in [-0.3, 0.3]:
				if rng.randf() < 0.93: chair(Vector3(x + 0.48, y, zcol + side), PI * 0.0)
		x += 1.35
	# шкафы у задней (восточной) стены
	cabinet(Vector3(x1 - 0.25, y, zc - 1.5), 2.6, 2.0, 0.45, -east, WOOD, true)
	if kind != "chem":
		cabinet(Vector3(x1 - 0.25, y, zc + 1.6), 1.6, 1.2, 0.45, -east, WOOD, false)
	# стены: плакаты и портреты
	var north := Vector3(0, 0, 1)
	var wz := rc.position.y + 0.09
	match kind:
		"primary":
			label("А а  Б б  В в  Г г  Д д  Е е  Ё ё  Ж ж  З з  И и  Й й  К к  Л л  М м", Vector3(x0 + 0.02, y + 2.5, zc - 0.3), PI / 2, 40, Color(0.75, 0.2, 0.15), 0.0035)
			poster(Vector3(x0 + 4.5, y + 1.9, wz), north, 0.9, 0.7, Color(1.0, 0.85, 0.3), "ПРАВИЛА\nДОРОЖНОГО ДВИЖЕНИЯ")
			poster(Vector3(x0 + 6.0, y + 1.9, wz), north, 0.9, 0.7, Color(0.55, 0.8, 1.0), "ВРЕМЕНА ГОДА")
		"math":
			poster(Vector3(x0 + 4.2, y + 1.9, wz), north, 1.1, 0.8, Color(0.95, 0.95, 0.85), "ТАБЛИЦА УМНОЖЕНИЯ", "2×2=4  3×3=9  4×4=16  5×5=25  6×6=36  7×7=49  8×8=64  9×9=81")
			poster(Vector3(x0 + 6.0, y + 1.9, wz), north, 1.0, 0.8, Color(0.85, 0.92, 1.0), "ФОРМУЛЫ", "(a+b)² = a²+2ab+b²\n(a−b)² = a²−2ab+b²\na²−b² = (a−b)(a+b)")
		"russian":
			for i in 3:
				portrait(Vector3(x0 + 4.0 + i * 1.6, y + 2.1, wz), north, ["Пушкин", "Толстой", "Чехов"][i])
		"chem":
			picture(Vector3(x0 + 5.3, y + 2.0, wz), north, 2.7, 1.65, periodic_table())
			label("ПЕРИОДИЧЕСКАЯ СИСТЕМА ЭЛЕМЕНТОВ Д. И. МЕНДЕЛЕЕВА", Vector3(x0 + 5.3, y + 2.95, wz + 0.02), 0.0, 32, Color(0.15, 0.15, 0.2), 0.0035)
		"phys":
			poster(Vector3(x0 + 4.2, y + 1.9, wz), north, 1.1, 0.8, Color(0.9, 0.95, 1.0), "МЕЖДУНАРОДНАЯ СИСТЕМА ЕДИНИЦ", "метр · килограмм · секунда · ампер · кельвин · моль · кандела")
			portrait(Vector3(x0 + 6.2, y + 2.1, wz), north, "Ньютон")
			portrait(Vector3(x0 + 7.4, y + 2.1, wz), north, "Ломоносов")
		"hist":
			framed(Vector3(-4.35,y+1.87,rc.position.y+0.112),north,3.36,2.24,preload("res://assets/satire/map.png"))
			framed(Vector3(-7.587,y+1.83,rc.position.y+1.6),east,1.2,1.6,preload("res://assets/satire/portrait.png"))
			framed(Vector3(-7.587,y+1.83,12.0),east,1.2,1.6,preload("res://assets/satire/portrait.png"))
			for bx in [-6.88,-1.82]:
				framed(Vector3(bx,y+1.87,rc.position.y+0.112),north,0.92,1.54,preload("res://assets/satire/banner.png"))
			for j in 5:
				var pos := Vector3(-7.58,y+2.92,7.68+j*0.64)
				if j == 2: continue
				kit.box(pos,Vector3(0.39,0.48,0.012),Color(0.12,0.18,0.30),Basis(Vector3.UP,PI/2))
				label("Z",pos+east*0.012,PI/2,80,WHITE,0.005)
	# цветы на подоконниках
	for w in s.windows:
		if w.room == r.name and rng.randf() < 0.6:
			var p: Vector3 = w.pos - (w.out as Vector3) * 0.32
			plant(Vector3(p.x, w.pos.y - w.size.y * 0.5 + 0.0, p.z) + (w.basis as Basis).x * rng.randf_range(-0.5, 0.5))
	# табличка у двери в коридоре
	_door_plate(r)

func _door_plate(r: Dictionary) -> void:
	for d in s.doors:
		var p: Vector3 = d.pos
		var wz: float = (r.rect as Rect2).position.y
		if abs(p.z - wz) < 0.2 and (r.rect as Rect2).has_point(Vector2(p.x, wz + 0.3)) and abs(p.y - r.y0) < 0.3:
			var c := Vector3(p.x + 0.94, r.y0 + 1.6, wz - 0.1)
			kit.box(c, Vector3(0.54, 0.2, 0.02), Color(0.15, 0.3, 0.55, 0.4))
			var nm: String = "203 Патриотизм" if r.name.begins_with("203") else r.name
			label(nm, c - Vector3(0, 0, 0.012), PI, 22, Color(0.95, 0.95, 0.95), 0.0016)

func _computers(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	var x0 := rc.position.x + 0.1; var x1 := rc.end.x - 0.1
	var z0 := rc.position.y + 0.1; var z1 := rc.end.y - 0.2
	var zc := (z0 + z1) * 0.5
	blackboard(Vector3(x0 + 0.02, y + 1.55, zc), Vector3(1, 0, 0), "print(\"Привет, мир!\")\nОшибка 403\nМир недоступен в вашем регионе.", 3.0)
	framed(Vector3(11.115,y+1.92,rc.position.y+1.53),Vector3.RIGHT,0.81,1.08,preload("res://assets/satire/portrait.png"))
	# столы с мониторами вдоль северной и южной стен
	var index := 0
	for row in [z0 + 0.45, z1 - 0.55]:
		var n := Vector3(0, 0, 1) if row < zc else Vector3(0, 0, -1)
		var x := x0 + (2.46 if n.z > 0 else 0.9)
		while x < x1 - 2.0:
			table(Vector3(x, y, row), 1.1, 0.65, 0.75, Color(0.85, 0.83, 0.78, 0.5))
			var mc := Vector3(x, y + 1.02, row - n.z * 0.15)
			kit.box(mc, Vector3(0.48, 0.36, 0.05), Color(0.12, 0.12, 0.13, 0.4))
			kit.box(Vector3(x, y + 0.81, row - n.z * 0.21), Vector3(0.15, 0.12, 0.12), Color(0.12, 0.12, 0.13, 0.4))
			kit.box(Vector3(x, y + 0.77, row + n.z * 0.08), Vector3(0.44, 0.02, 0.15), Color(0.15, 0.15, 0.16, 0.4))
			kit.box(Vector3(x + 0.42, y + 0.25, row), Vector3(0.18, 0.42, 0.42), Color(0.85, 0.85, 0.82, 0.5))
			var sm := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2(0.42, 0.3); sm.mesh = q
			var screen := StandardMaterial3D.new()
			screen.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			screen.albedo_texture = load("res://assets/satire/screen%d.png" % (index % 6))
			screen.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
			sm.material_override = screen
			sm.add_to_group("school_pc")
			sm.set_meta("page", index % 6)
			index += 1
			s.add_child(sm)
			sm.global_transform = Transform3D(Basis(Vector3.UP, 0.0 if n.z > 0 else PI), mc + n * 0.027)
			chair(Vector3(x, y, row + n.z * 0.65), PI / 2 * 0 + (PI if n.z > 0 else 0.0) + PI / 2)
			x += 1.3
	table(Vector3(x0 + 2.0, y, zc), 1.6, 0.8)
	cabinet(Vector3(x0 + 0.3, y, zc + 2.22), 0.6, 1.9, 0.6, Vector3(1, 0, 0), Color(0.18, 0.18, 0.2, 0.4), false)
	poster(Vector3(x0 + 4.0, y + 1.9, rc.position.y + 0.09), Vector3(0, 0, 1), 1.0, 0.7, Color(0.2, 0.25, 0.35), "ТЕХНИКА БЕЗОПАСНОСТИ\nВ КАБИНЕТЕ ИНФОРМАТИКИ", "", Color(0.95, 0.95, 0.9))
	_door_plate(r)
	# Корпус настенного громкоговорителя с прорезями.
	var speaker := Vector3(11.165,y+2.73,11.85)
	kit.box(speaker,Vector3(0.15,0.43,0.60),Color(0.77,0.74,0.67,0.6))
	for j in 11:
		kit.box(speaker + Vector3(0.078,-0.145+j*0.029,0),Vector3(0.008,0.013,0.49),Color(0.11,0.11,0.1,0.6))

## Сдвигает центр предмета вдоль коридора, чтобы он не перекрывал дверь рядом (по z) с запасом под капсулу игрока.
## half — полуширина предмета с запасом. Двери берутся из s.doors (стена вдоль x).
func _clear_of_doors(x: float, z: float, half: float) -> float:
	for _pass in 3:
		var moved := false
		for d in s.doors:
			var dp: Vector3 = d.pos
			if absf(dp.z - z) > 1.4: continue
			var reach: float = float(d.width) * 0.5 + half
			if absf(dp.x - x) < reach:
				x = dp.x - reach if x <= dp.x else dp.x + reach
				moved = true
		if not moved: break
	return x

func _corridor(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	if rc.size.x > 10.0:
		# лавки и цветы у окон, стенды на стене кабинетов
		var x := rc.position.x + 2.5
		var i := 0
		while x < rc.end.x - 2.0:
			if i % 3 == 0: bench(Vector3(_clear_of_doors(x, rc.position.y + 0.65, 0.8 + 0.45), y, rc.position.y + 0.65), 1.6, true)
			elif i % 3 == 1: plant(Vector3(x, y, rc.position.y + 0.6), true)
			x += 3.4; i += 1
		var titles := ["ДОСКА ПОЧЁТА", "НАШИ ДОСТИЖЕНИЯ", "РАСПИСАНИЕ УРОКОВ", "ГОТОВИМСЯ К ЕГЭ", "БЕЗОПАСНОСТЬ"]
		var cols := [Color(0.75, 0.2, 0.2), Color(0.2, 0.4, 0.7), Color(0.95, 0.9, 0.8), Color(0.3, 0.55, 0.35), Color(0.95, 0.75, 0.2)]
		var k := 0
		x = rc.position.x + 4.2
		while x < min(rc.end.x - 3.0, 5.0):
			poster(Vector3(x, y + 1.65, rc.end.y - 0.09), Vector3(0, 0, -1), 1.6, 1.0, cols[k % 5], titles[k % 5], "Объявления · фото · грамоты", Color(0.95, 0.95, 0.95) if k % 5 != 2 else Color(0.1, 0.1, 0.1))
			x += 10.5; k += 1
		# огнетушители и «Выход»
		for fx in [rc.position.x + 1.0, rc.end.x - 1.2]:
			kit.box(Vector3(fx, y + 0.45, rc.end.y - 0.15), Vector3(0.16, 0.5, 0.16), Color(0.75, 0.08, 0.06, 0.3))
			kit.box(Vector3(fx, y + 0.75, rc.end.y - 0.15), Vector3(0.06, 0.1, 0.06), Color(0.1, 0.1, 0.1, 0.4))
	else:
		bench(Vector3((rc.position.x + rc.end.x) * 0.5 + 0.6, y, rc.position.y + 1.6), 1.4, false)
	_exit_sign(Vector3(rc.position.x + 0.5, y + 2.6, rc.get_center().y), Vector3(1, 0, 0))

func _exit_sign(c: Vector3, n: Vector3) -> void:
	var b := Basis(Vector3(n.z, 0, -n.x), Vector3.UP, n)
	kit.box(c, Vector3(0.42, 0.16, 0.05), WHITE, b)
	var l := label("ВЫХОД", c + n * 0.03, face_rot(n), 40, Color(0.2, 1.0, 0.4), 0.0028)
	l.shaded = false
	var m := StandardMaterial3D.new()
	l.modulate = Color(0.3, 1.0, 0.5)

func _canteen(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	# раздача вдоль северной стены
	kit.box(Vector3(rc.get_center().x, y + 0.45, rc.position.y + 0.55), Vector3(rc.size.x - 0.6, 0.9, 0.7), Color(0.7, 0.72, 0.72, 0.3))
	kit.box(Vector3(rc.get_center().x, y + 0.93, rc.position.y + 0.95), Vector3(rc.size.x - 0.6, 0.04, 0.35), Color(0.6, 0.6, 0.62, 0.2))
	solid(Vector3(rc.get_center().x, y + 0.45, rc.position.y + 0.55), Vector3(rc.size.x - 0.6, 0.9, 0.7))
	for i in 8:
		kit.box(Vector3(rc.position.x + 0.7 + i * 0.3, y + 0.97, rc.position.y + 0.95), Vector3(0.26, 0.02, 0.33), Color(0.85, 0.6, 0.25, 0.4))
	var z := rc.position.y + 2.3
	while z < rc.end.y - 0.8:
		for x in [rc.position.x + 1.6, rc.position.x + 4.4]:
			table(Vector3(x, y, z), 1.4, 0.8, 0.75, Color(0.85, 0.83, 0.75, 0.5))
			for sx in [-0.4, 0.4]:
				for sz in [-0.45, 0.45]:   # стулья придвинуты к столу: между рядами остаётся проход шире 0,7 м
					chair(Vector3(x + sx, y, z + sz), 0.0 if sz < 0 else PI)
		z += 2.1
	poster(Vector3(rc.end.x - 0.09, y + 1.8, rc.get_center().y), Vector3(-1, 0, 0), 1.0, 0.7, Color(0.95, 0.9, 0.75), "МЕНЮ", "Каша · Котлета с пюре · Компот · Булочка")

func _library(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	var z := rc.position.y + 0.8
	while z < rc.end.y - 1.8:
		_shelf(Vector3(rc.position.x + 2.2, y, z), 3.4)
		z += 1.4
	table(Vector3(rc.end.x - 1.3, y, rc.end.y - 1.4), 1.2, 0.7)
	chair(Vector3(rc.end.x - 1.3, y, rc.end.y - 0.85), PI)
	poster(Vector3(rc.end.x - 0.09, y + 1.8, rc.position.y + 1.6), Vector3(-1, 0, 0), 1.0, 0.7, Color(0.85, 0.75, 0.55), "ТИШИНА!\nИДЁТ ЧТЕНИЕ")

func _shelf(c: Vector3, length: float) -> void:
	kit.box(c + Vector3(0, 1.0, 0), Vector3(length, 0.02, 0.5), WOOD, Basis(), 0)
	for t in [-0.5, 0.0, 0.5]:
		kit.box(c + Vector3(t * length, 1.0, 0), Vector3(0.03, 2.0, 0.5), WOOD)
	for sh in 5:
		var yy := c.y + 0.08 + sh * 0.4
		kit.box(Vector3(c.x, yy, c.z), Vector3(length, 0.025, 0.5), WOOD)
		for side in [-0.12, 0.12]:
			var x := c.x - length * 0.5 + 0.05
			while x < c.x + length * 0.5 - 0.05:
				var bw := rng.randf_range(0.025, 0.06)
				var bh := rng.randf_range(0.2, 0.32)
				if rng.randf() < 0.92:
					kit.box(Vector3(x + bw * 0.5, yy + bh * 0.5 + 0.013, c.z + side), Vector3(bw, bh, 0.2), Color.from_hsv(rng.randf(), rng.randf_range(0.3, 0.7), rng.randf_range(0.25, 0.65), 0.7))
				x += bw + 0.004
	solid(c + Vector3(0, 1.0, 0), Vector3(length, 2.0, 0.5))

func _teachers(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	# комната шириной 2,8 м (внутри 2,6): стол со стульями занимает 1,25 м, по бокам остаётся по 0,65 м для прохода
	table(Vector3(rc.get_center().x, y, rc.get_center().y), 0.8, 3.0)
	for i in 4:
		chair(Vector3(rc.get_center().x - 0.42, y, rc.get_center().y - 1.1 + i * 0.75), -PI / 2 + PI)
		chair(Vector3(rc.get_center().x + 0.42, y, rc.get_center().y - 1.1 + i * 0.75), PI / 2 + PI)
	cabinet(Vector3(rc.position.x + 0.3, y, rc.position.y + 1.6), 1.2, 2.0, 0.45, Vector3(1, 0, 0))
	kit.box(Vector3(rc.get_center().x, y + 0.85, rc.get_center().y + 1.2), Vector3(0.16, 0.2, 0.16), Color(0.85, 0.85, 0.85, 0.2))
	_door_plate(r)

func _wc(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	var x := rc.end.x - 0.55
	for i in 4:
		var z := rc.end.y - 1.0 - i * 1.1
		kit.box(Vector3(x, y + 0.2, z), Vector3(0.4, 0.4, 0.55), WHITE)
		kit.box(Vector3(x - 0.55, y + 1.0, z - 0.55), Vector3(0.6 + 0.4, 1.8, 0.04), Color(0.35, 0.5, 0.55, 0.4))
		solid(Vector3(x - 0.55, y + 1.0, z - 0.55), Vector3(1.0, 1.8, 0.04))
	for i in 2:
		var z := rc.position.y + 1.0 + i * 0.8
		kit.box(Vector3(rc.position.x + 0.3, y + 0.8, z), Vector3(0.4, 0.15, 0.5), WHITE)
		kit.box(Vector3(rc.position.x + 0.1, y + 1.5, z), Vector3(0.02, 0.6, 0.45), Color(0.7, 0.8, 0.85, 0.05))

func _vestibule(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	# пост охраны у западной стены у входа
	var gx := rc.position.x + 1.2
	var gz := rc.end.y - 2.2
	kit.box(Vector3(gx, y + 0.55, gz), Vector3(1.6, 1.1, 0.6), WOOD_D)
	solid(Vector3(gx, y + 0.55, gz), Vector3(1.6, 1.1, 0.6))
	kit.box(Vector3(gx, y + 1.45, gz + 0.28), Vector3(1.6, 0.7, 0.02), Color(0.6, 0.7, 0.75, 0.05))
	kit.box(Vector3(gx - 0.3, y + 1.2, gz - 0.1), Vector3(0.35, 0.28, 0.05), Color(0.1, 0.1, 0.1, 0.4))
	chair(Vector3(gx, y, gz - 0.6), PI)
	label("ПОСТ ОХРАНЫ", Vector3(gx, y + 1.18, gz + 0.305), 0.0, 32, Color(0.9, 0.9, 0.85), 0.003)
	# турникеты
	for i in 2:
		var tx := 14.2 + i * 1.5
		kit.box(Vector3(tx, y + 0.5, 10.5), Vector3(0.25, 1.0, 0.8), Color(0.7, 0.72, 0.74, 0.2))
		kit.rod(Vector3(tx + 0.12, y + 0.9, 10.5), Vector3(tx + 0.7, y + 0.9, 10.5), 0.02, Color(0.7, 0.72, 0.74, 0.2))
		solid(Vector3(tx, y + 0.5, 10.5), Vector3(0.25, 1.0, 0.8))
	poster(Vector3(rc.position.x + 0.09, y + 1.8, 7.0), Vector3(1, 0, 0), 1.2, 0.9, Color(0.95, 0.95, 0.88), "РАСПИСАНИЕ ЗВОНКОВ", "1 урок 8:30–9:15\n2 урок 9:25–10:10\n3 урок 10:30–11:15\n4 урок 11:35–12:20")
	poster(Vector3(rc.position.x + 0.09, y + 1.8, 4.2), Vector3(1, 0, 0), 0.8, 0.9, Color(0.2, 0.35, 0.6), "ШКОЛА №1", "Добро пожаловать!", Color(0.95, 0.95, 0.9))
	_exit_sign(Vector3(15, y + 2.8, 13.4), Vector3(0, 0, -1))
	plant(Vector3(rc.end.x - 0.6, y, rc.end.y - 0.6), true)

func _foyer(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	# ряды вешалок с куртками и мешками для сменки
	var z := rc.position.y + 1.6
	while z < rc.end.y - 1.2:
		var x0 := rc.position.x + 0.8; var x1 := rc.end.x - 1.0
		kit.rod(Vector3(x0, y + 1.75, z), Vector3(x1, y + 1.75, z), 0.02, METAL)
		for x in [x0, x1]:
			kit.rod(Vector3(x, y, z), Vector3(x, y + 1.8, z), 0.025, METAL)
		solid(Vector3((x0 + x1) * 0.5, y + 0.9, z), Vector3(x1 - x0, 1.8, 0.1))
		var x := x0 + 0.2
		while x < x1 - 0.1:
			kit.box(Vector3(x, y + 1.7, z), Vector3(0.02, 0.08, 0.06), METAL)
			if rng.randf() < 0.35:
				var jc := Color.from_hsv(rng.randf(), rng.randf_range(0.3, 0.8), rng.randf_range(0.15, 0.55), 0.85)
				kit.box(Vector3(x, y + 1.3, z), Vector3(0.36, 0.75, 0.14), jc, Basis(Vector3.UP, rng.randf_range(-0.2, 0.2)))
			elif rng.randf() < 0.25:
				kit.box(Vector3(x, y + 1.45, z), Vector3(0.22, 0.3, 0.06), Color.from_hsv(rng.randf(), 0.6, 0.6, 0.85))
			x += 0.3
		bench(Vector3((x0 + x1) * 0.5, y, z + 0.6), x1 - x0 - 0.5, true)
		z += 2.4
	kit.box(Vector3(rc.end.x - 0.25, y + 1.2, rc.position.y + 1.0), Vector3(0.03, 1.6, 0.8), Color(0.75, 0.85, 0.9, 0.05))
	label("ГАРДЕРОБ", Vector3(rc.position.x + 0.1, y + 3.0, rc.get_center().y), PI / 2, 48, Color(0.2, 0.3, 0.5), 0.004)

func _changing(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	bench(Vector3(rc.position.x + 0.5, y, rc.get_center().y), rc.size.y - 0.6, false)
	for i in int((rc.size.y - 0.6) / 0.3):
		kit.box(Vector3(rc.position.x + 0.12, y + 1.65, rc.position.y + 0.4 + i * 0.3), Vector3(0.08, 0.03, 0.02), METAL)
	# скамья сдвинута к двери и короче: по обе стороны и с торцов от неё проход шире 0,8 м
	bench(Vector3(rc.get_center().x + 0.5, y, rc.get_center().y), rc.size.y - 1.8, false)

func _gym(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var y: float = r.y0
	var cx := rc.get_center().x
	# шведские стенки на западной стене
	var x := rc.position.x + 0.12
	var z := rc.position.y + 2.0
	while z < rc.end.y - 2.0:
		if z > -6.0 and z < 0.5: z += 1.0; continue
		for side in [0.0, 0.9]:
			kit.box(Vector3(x, y + 1.4, z + side), Vector3(0.08, 2.8, 0.06), WOOD)
		for k in 12:
			kit.rod(Vector3(x + 0.08, y + 0.2 + k * 0.22, z), Vector3(x + 0.08, y + 0.2 + k * 0.22, z + 0.9), 0.016, WOOD, 6)
		z += 1.0
	# баскетбольные щиты в торцах
	for e in [-1, 1]:
		var zz: float = rc.get_center().y + e * (rc.size.y * 0.5 - 0.3)
		var n := Vector3(0, 0, -e)
		kit.box(Vector3(cx, y + 3.5, zz), Vector3(1.8, 1.05, 0.04), WHITE, Basis())
		kit.box(Vector3(cx, y + 3.3, zz + n.z * 0.025), Vector3(0.59, 0.45, 0.01), Color(0.8, 0.2, 0.1, 0.5))
		kit.rod(Vector3(cx, y + 3.05, zz + n.z * 0.05), Vector3(cx, y + 3.05, zz + n.z * 0.3), 0.012, Color(0.85, 0.35, 0.1, 0.4))
		for k in 16:
			var a0 := TAU * k / 16.0; var a1 := TAU * (k + 1) / 16.0
			var c0 := Vector3(cx, y + 3.05, zz + n.z * 0.48)
			kit.rod(c0 + Vector3(cos(a0), 0, sin(a0)) * 0.23, c0 + Vector3(cos(a1), 0, sin(a1)) * 0.23, 0.01, Color(0.85, 0.35, 0.1, 0.4), 4)
			kit.rod(c0 + Vector3(cos(a0), 0, sin(a0)) * 0.23, c0 + Vector3(cos(a0) * 0.6, -1.8, sin(a0) * 0.6) * Vector3(0.23, 0.25, 0.23) + Vector3(0, 0, 0), 0.004, WHITE, 3)
	# скамейки вдоль восточной стены, маты, канаты
	z = rc.position.y + 3.0
	while z < rc.end.y - 3.0:
		bench(Vector3(rc.end.x - 0.4, y, z), 3.0, false)
		z += 4.0
	for i in 3:
		kit.box(Vector3(rc.position.x + 2.0, y + 0.05 + i * 0.1, -2.5), Vector3(1.0, 0.1, 2.0), Color(0.2, 0.35, 0.6, 0.8))
	for i in 2:
		var p := Vector3(cx - 1.0 + i * 2.0, 0, -12.5)
		kit.rod(Vector3(p.x, s.C2, p.z), Vector3(p.x, y + 0.6, p.z), 0.025, Color(0.75, 0.65, 0.45, 0.95), 6)
	kit.box(Vector3(cx, s.C2 - 0.05, -12.5), Vector3(3.0, 0.1, 0.1), METAL)
	# решётки на окнах изнутри
	for w in s.windows:
		if w.room != "Спортзал": continue
		var p: Vector3 = w.pos - (w.out as Vector3) * 0.26
		var b: Basis = w.basis
		var sz: Vector2 = w.size
		for k in 9:
			kit.box(p + b.x * ((k - 4) * sz.x / 9.0), Vector3(0.015, sz.y + 0.1, 0.015), METAL, b)
		for k in 9:
			kit.box(p + Vector3(0, (k - 4) * sz.y / 9.0, 0), Vector3(sz.x + 0.1, 0.015, 0.015), METAL, b)
	# лампы под сеткой
	for gx in [-2.5, 2.5]:
		var gz := rc.position.y + 2.0
		while gz < rc.end.y - 1.0:
			lamps.box(Vector3(cx + gx, s.C2 - 0.25, gz), Vector3(0.5, 0.12, 0.5), WHITE)
			gz += 3.5
	label("СПОРТИВНЫЙ ЗАЛ", Vector3(cx, y + 5.0, rc.end.y - 0.02), PI, 64, Color(0.75, 0.2, 0.15), 0.008)
	_exit_sign(Vector3(rc.position.x + 0.02, y + 2.7, -1.5), Vector3(1, 0, 0))

# ------------------------------------------------------------ свет и шторы
func _ceiling_lamps(r: Dictionary) -> void:
	var rc: Rect2 = r.rect
	var cy: float = s.C1 if r.y0 < 1.0 else s.C2
	if r.y1 < 5.5 and r.y1 > 4.5: cy = 5.4
	var n_: String = r.name
	var hall := n_.begins_with("Коридор") or n_.contains("лестница") or n_ == "Вестибюль" or n_.begins_with("Проход")
	var lk: SchoolMeshKit = hall_lamps if hall else lamps
	var long_x := rc.size.x >= rc.size.y
	var n := maxi(1, int((rc.size.x if long_x else rc.size.y) / 3.2))
	var rows := 1 if min(rc.size.x, rc.size.y) < 4.0 else 2
	for i in n:
		for j in rows:
			var t := (i + 0.5) / n
			var u := (j + 0.5) / rows
			var p := Vector3(rc.position.x + (t if long_x else u) * rc.size.x, cy - 0.06, rc.position.y + (u if long_x else t) * rc.size.y)
			var sz := Vector3(1.25, 0.08, 0.28) if long_x else Vector3(0.28, 0.08, 1.25)
			if n_ == "Коридор 2 этажа":
				_hanging_lamp(p, sz)    # отдельные светильники: качаются и падают в сцене забега
				continue
			kit.box(p + Vector3(0, 0.01, 0), sz + Vector3(0.04, 0, 0.04), Color(0.85, 0.85, 0.83, 0.5))
			lk.box(p - Vector3(0, 0.035, 0), sz * Vector3(0.9, 0.2, 0.7), WHITE)
	# один источник на помещение (без теней), включается set_lights(true)
	var l := OmniLight3D.new()
	l.light_color = Color(0.92, 0.96, 1.0); l.light_energy = 1.2
	l.omni_range = max(rc.size.x, rc.size.y) * 0.75 + 2.0
	l.omni_attenuation = 1.2
	l.shadow_enabled = false
	l.position = Vector3(rc.get_center().x, cy - 0.4, rc.get_center().y)
	l.visible = false
	l.set_meta("hall", hall)
	l.set_meta("energy", l.light_energy)
	s.add_child(l); s.lights.append(l)

func _hanging_lamp(p: Vector3, sz: Vector3) -> void:
	var holder := Node3D.new(); holder.position = p; holder.name = "CorridorLamp"
	var hm := MeshInstance3D.new(); var hb := BoxMesh.new(); hb.size = sz + Vector3(0.04, 0, 0.04); hm.mesh = hb
	hm.position = Vector3(0, 0.01, 0)
	var gm := StandardMaterial3D.new(); gm.albedo_color = Color(0.85, 0.85, 0.83); gm.roughness = 0.8
	hm.material_override = gm
	holder.add_child(hm)
	var dm := MeshInstance3D.new(); var db := BoxMesh.new(); db.size = sz * Vector3(0.9, 0.2, 0.7); dm.mesh = db
	dm.position = Vector3(0, -0.035, 0)
	dm.material_override = s.hall_lamp_mat
	dm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	holder.add_child(dm)
	holder.set_meta("size", sz)
	s.add_child(holder)
	s.corridor_lamps.append(holder)

func _curtains() -> void:
	for w in s.windows:
		var rn: String = w.room
		var style := ""
		for r in s.rooms:
			if r.name == rn: style = r.curtain
		if style == "": continue
		var b: Basis = w.basis
		var outv: Vector3 = w.out
		var sz: Vector2 = w.size
		w["curtains"] = []
		var top: Vector3 = w.pos - outv * (0.19 + 0.22) + Vector3(0, sz.y * 0.5 + 0.25, 0)
		# карниз
		kit.rod(top - b.x * (sz.x * 0.5 + 0.45), top + b.x * (sz.x * 0.5 + 0.45), 0.012, Color(0.75, 0.7, 0.6, 0.3), 6)
		var h: float = (sz.y + 0.25 + (w.pos.y - sz.y * 0.5 - w.floor_y) * 0.55) if style == "heavy" else sz.y + 0.35
		if style == "heavy":
			for side in [-1, 1]:
				var open := rng.randf_range(0.35, 0.6)
				var width := sz.x * 0.5 * (1.0 - open) + 0.35
				var c: Vector3 = top + b.x * side * (sz.x * 0.5 + 0.45 - width * 0.5) - Vector3(0, h * 0.5, 0)
				w.curtains.append(["heavy", curtain_xf["heavy"].size()])
				curtain_xf["heavy"].append([Transform3D(b.scaled(Vector3(width, h, 1)), c), rng.randf()])
		else:
			var c := top - Vector3(0, h * 0.5, 0) + outv * 0.05
			w.curtains.append(["tulle", curtain_xf["tulle"].size()])
			curtain_xf["tulle"].append([Transform3D(b.scaled(Vector3(sz.x + 0.5, h, 1)), c), rng.randf()])
			for side in [-1, 1]:
				var cc: Vector3 = top + b.x * side * (sz.x * 0.5 + 0.2) - Vector3(0, h * 0.5, 0) - outv * 0.04
				w.curtains.append(["drape", curtain_xf["drape"].size()])
				curtain_xf["drape"].append([Transform3D(b.scaled(Vector3(0.5, h, 1)), cc), rng.randf()])
	var tints := {"heavy": Color(0.55, 0.16, 0.12), "tulle": Color(0.93, 0.92, 0.86), "drape": Color(0.75, 0.55, 0.25)}
	for style in curtain_xf:
		var list: Array = curtain_xf[style]
		if list.is_empty(): continue
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true
		var pm := PlaneMesh.new(); pm.size = Vector2(1, 1); pm.orientation = PlaneMesh.FACE_Z
		pm.subdivide_width = 24; pm.subdivide_depth = 10
		mm.mesh = pm; mm.instance_count = list.size()
		for i in list.size():
			mm.set_instance_transform(i, list[i][0])
			mm.set_instance_custom_data(i, Color(list[i][1], 0.4 if style == "heavy" else 0.7, 0, 0))
		var mat := ShaderMaterial.new(); mat.shader = preload("res://scripts/school/curtain.gdshader")
		mat.set_shader_parameter("tint", tints[style])
		mat.set_shader_parameter("pleats", 30.0 if style != "tulle" else 60.0)
		mat.set_shader_parameter("depth", 0.04 if style != "tulle" else 0.015)
		mat.set_shader_parameter("sheer", 0.0 if style != "tulle" else 0.6)
		s.curtain_mm[style] = mm
		s.curtain_data[style] = list
		var mi := MultiMeshInstance3D.new(); mi.name = "Curtains_" + style; mi.multimesh = mm; mi.material_override = mat
		if style == "tulle": mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		s.add_child(mi)
