class_name VehFx
extends RefCounted
## Общие ресурсы эффектов потока «Техника»: процедурные текстуры (клуб дыма,
## свечение, кольцо, гарь), материалы частиц, тряска камеры, высота земли.
## Всё создаётся один раз и кешируется в static-переменных.

static var _puff: Texture2D
static var _glow: Texture2D
static var _ring: Texture2D
static var _scorch: Texture2D
static var _mats := {}

const LAYER_WORLD := 1
const LAYER_VEHICLE := 4        # слой 3
const LAYER_DEBRIS := 16        # слой 5

static func puff_tex() -> Texture2D:
	if _puff: return _puff
	var n := FastNoiseLite.new(); n.seed = 11; n.frequency = 0.09; n.fractal_octaves = 4
	var s := 96
	var img := Image.create(s, s, false, Image.FORMAT_RGBA8)
	for y in s:
		for x in s:
			var d := Vector2(x - s / 2.0 + 0.5, y - s / 2.0 + 0.5).length() / (s / 2.0)
			var nv := n.get_noise_2d(x, y) * 0.5 + 0.5
			var a := clampf(1.0 - d, 0.0, 1.0)
			a = pow(a, 1.2) * (0.55 + 0.75 * nv)
			a = clampf(a * 1.25, 0.0, 1.0)
			var c := 0.75 + 0.25 * nv
			img.set_pixel(x, y, Color(c, c, c, a))
	img.generate_mipmaps()
	_puff = ImageTexture.create_from_image(img)
	return _puff

static func glow_tex() -> Texture2D:
	if _glow: return _glow
	var s := 64
	var img := Image.create(s, s, false, Image.FORMAT_RGBA8)
	for y in s:
		for x in s:
			var d := Vector2(x - s / 2.0 + 0.5, y - s / 2.0 + 0.5).length() / (s / 2.0)
			var a := clampf(1.0 - d, 0.0, 1.0)
			a = a * a * (0.4 + 0.6 * a)
			img.set_pixel(x, y, Color(1, 1, 1, a))
	img.generate_mipmaps()
	_glow = ImageTexture.create_from_image(img)
	return _glow

static func ring_tex() -> Texture2D:
	if _ring: return _ring
	var s := 128
	var img := Image.create(s, s, false, Image.FORMAT_RGBA8)
	for y in s:
		for x in s:
			var d := Vector2(x - s / 2.0 + 0.5, y - s / 2.0 + 0.5).length() / (s / 2.0)
			var a := exp(-pow((d - 0.82) / 0.09, 2.0)) + 0.25 * exp(-pow((d - 0.6) / 0.25, 2.0))
			if d > 1.0: a = 0.0
			img.set_pixel(x, y, Color(1, 1, 1, clampf(a, 0, 1)))
	_ring = ImageTexture.create_from_image(img)
	return _ring

static func scorch_tex() -> Texture2D:
	if _scorch: return _scorch
	var n := FastNoiseLite.new(); n.seed = 5; n.frequency = 0.05; n.fractal_octaves = 3
	var s := 128
	var img := Image.create(s, s, false, Image.FORMAT_RGBA8)
	for y in s:
		for x in s:
			var p := Vector2(x - s / 2.0 + 0.5, y - s / 2.0 + 0.5)
			var d := p.length() / (s / 2.0)
			var nv := n.get_noise_2d(x, y) * 0.5 + 0.5
			var a := clampf((1.0 - d) * 1.6 + (nv - 0.5) * 0.9, 0.0, 1.0) * 0.92
			var c := 0.02 + 0.05 * nv
			img.set_pixel(x, y, Color(c, c * 0.95, c * 0.9, a))
	img.generate_mipmaps()
	_scorch = ImageTexture.create_from_image(img)
	return _scorch

## Материал частиц: "fire" (аддитивный, без освещения), "smoke" (освещаемый, альфа),
## "spark" (аддитивная точка), "dust" (неосвещаемая пыль).
static func particle_mat(kind: String) -> StandardMaterial3D:
	if _mats.has(kind): return _mats[kind]
	var m := StandardMaterial3D.new()
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.vertex_color_use_as_albedo = true
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.shadow_to_opacity = false
	match kind:
		"fire":
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			m.albedo_texture = puff_tex()
			m.albedo_color = Color(1.1, 1.0, 0.95)
		"smoke":
			# без освещения: ночью освещённый дым не читается (как в kvartal-12 — светлее машинного)
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.albedo_texture = puff_tex()
		"dust":
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.albedo_texture = puff_tex()
		"spark":
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			m.albedo_texture = glow_tex()
			m.albedo_color = Color(3.0, 2.2, 1.2)
		"glow":
			m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
			m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
			m.albedo_texture = glow_tex()
			m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
			m.no_depth_test = false
	_mats[kind] = m
	return m

## Аддитивный «ореол» (огни, мигалки, вспышки). Свой материал на экземпляр — чтобы мигать.
static func glow_sprite(parent: Node3D, color: Color, size: float, pos := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var q := QuadMesh.new(); q.size = Vector2(size, size)
	mi.mesh = q
	var m: StandardMaterial3D = particle_mat("glow").duplicate()
	m.albedo_color = color
	m.vertex_color_use_as_albedo = false
	mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.position = pos
	parent.add_child(mi)
	return mi

static func gradient(stops: Array) -> Gradient:
	# stops: [[offset, Color], ...]
	var g := Gradient.new()
	g.offsets = PackedFloat32Array(stops.map(func(s): return s[0]))
	g.colors = PackedColorArray(stops.map(func(s): return s[1]))
	return g

static func curve(points: Array) -> Curve:
	var c := Curve.new()
	c.max_value = 1.0
	for p in points: c.add_point(Vector2(p[0], p[1]))
	return c

## Одноразовый выброс частиц. cfg: amount, life, rand, mat, size, grow:[a,b], vel:[min,max],
## dir, spread, gravity, damp:[min,max], ramp (Gradient), box (радиус эмиссии), sphere (bool),
## scale_min, delay, local (bool).
static func burst(parent: Node, pos: Vector3, cfg: Dictionary) -> CPUParticles3D:
	var p := CPUParticles3D.new()
	p.one_shot = true
	p.amount = maxi(1, int(cfg.get("amount", 10)))
	p.lifetime = cfg.get("life", 1.0)
	p.lifetime_randomness = cfg.get("rand", 0.4)
	p.explosiveness = cfg.get("explode", 0.95)
	p.randomness = 0.5
	var q := QuadMesh.new(); var sz: float = cfg.get("size", 1.0); q.size = Vector2(sz, sz)
	q.material = particle_mat(cfg.get("mat", "smoke"))
	p.mesh = q
	p.direction = cfg.get("dir", Vector3.UP)
	p.spread = cfg.get("spread", 180.0)
	var v: Array = cfg.get("vel", [1.0, 3.0])
	p.initial_velocity_min = v[0]; p.initial_velocity_max = v[1]
	p.gravity = cfg.get("gravity", Vector3.ZERO)
	var dmp: Array = cfg.get("damp", [0.0, 0.0])
	p.damping_min = dmp[0]; p.damping_max = dmp[1]
	var gr: Array = cfg.get("grow", [1.0, 1.0])
	p.scale_amount_min = cfg.get("scale_min", 0.7); p.scale_amount_max = 1.0
	var top: float = maxf(gr[0], gr[1])
	q.size = Vector2(sz * top, sz * top)
	p.scale_amount_curve = curve([[0.0, gr[0] / top], [0.35, lerpf(gr[0], gr[1], 0.7) / top], [1.0, gr[1] / top]])
	if cfg.has("ramp"): p.color_ramp = cfg.ramp
	p.angle_min = -180; p.angle_max = 180
	p.angular_velocity_min = -cfg.get("spin", 30.0); p.angular_velocity_max = cfg.get("spin", 30.0)
	if cfg.has("box"):
		p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
		p.emission_sphere_radius = cfg.box
	if cfg.has("ring"):
		p.emission_shape = CPUParticles3D.EMISSION_SHAPE_RING
		p.emission_ring_axis = Vector3.UP
		p.emission_ring_radius = cfg.ring; p.emission_ring_inner_radius = cfg.ring * 0.6
		p.emission_ring_height = 0.2
	if cfg.get("flatness", 0.0) > 0.0: p.flatness = cfg.flatness
	p.local_coords = cfg.get("local", false)
	p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	p.visibility_aabb = AABB(Vector3(-40, -10, -40), Vector3(80, 60, 80))
	parent.add_child(p)
	p.global_position = pos
	var delay: float = cfg.get("delay", 0.0)
	if delay > 0.0:
		p.emitting = false
		parent.get_tree().create_timer(delay, false).timeout.connect(p.restart)
	else:
		p.restart()
	var total: float = delay + p.lifetime * (1.0 + p.lifetime_randomness) + 0.5
	parent.get_tree().create_timer(total, false).timeout.connect(p.queue_free)
	return p

## Высота земли под точкой (слой 1), иначе fallback.
static func ground_y(world: World3D, p: Vector3, fallback := 0.0, exclude: Array[RID] = []) -> float:
	if world == null: return fallback
	var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 2.0, 0), p + Vector3(0, -60, 0), LAYER_WORLD)
	q.exclude = exclude
	var r := world.direct_space_state.intersect_ray(q)
	return r.position.y if r else fallback

## Тряска камеры: сдвиг h_offset/v_offset текущей Camera3D (игрок их не трогает).
static func shake(tree: SceneTree, amount: float) -> void:
	if tree == null or amount <= 0.0: return
	var s: Node = tree.get_first_node_in_group("veh_cam_shake")
	if s == null:
		s = preload("res://scripts/fx/cam_shake.gd").new()
		s.add_to_group("veh_cam_shake")
		tree.root.add_child(s)
	s.add(amount)
