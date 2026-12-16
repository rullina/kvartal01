extends RefCounted
## Кровь: процедурные текстуры (без внешних ассетов), раны-декали на теле,
## брызги частицами, лужа под телом. Всё статическое и общее на всех людей.

const WOUND_LAYER := 2   # слой видимости мешей людей: декали ран красят только людей
const WORLD_LAYER := 1

## Лимиты декалей: в Forward+ кластер вмещает ограниченное число элементов (по умолчанию 512,
## декали конкурируют со светом), а гора тел даёт сотни ран и луж. Старейшие убираются первыми.
const WOUND_MAX := 160
const POOL_MAX := 40
static var _wounds: Array = []
static var _pools: Array = []

static var _wound_tex: Texture2D
static var _pool_tex: Texture2D
static var _drop_mat: StandardMaterial3D

static func wound_texture() -> Texture2D:
	if _wound_tex == null:
		_wound_tex = _splat(96, 7, 0.32, 0.9, 11)
	return _wound_tex

static func pool_texture() -> Texture2D:
	if _pool_tex == null:
		_pool_tex = _pool_img(192, 29)
	return _pool_tex

## Пятно: тёмное ядро, неровный край из нескольких «капель».
static func _splat(size: int, lobes: int, core: float, edge_alpha: float, seed_v: int) -> Texture2D:
	var rng := RandomNumberGenerator.new(); rng.seed = seed_v
	var img := Image.create(size, size, false, Image.FORMAT_RGBA8)
	var blobs: Array[Vector3] = []
	for i in lobes:
		var a := rng.randf() * TAU
		var r := rng.randf_range(0.25, 0.7)
		blobs.append(Vector3(cos(a) * r, sin(a) * r, rng.randf_range(0.12, 0.3)))
	for y in size:
		for x in size:
			var p := Vector2(x + 0.5, y + 0.5) / size * 2.0 - Vector2.ONE
			var f := 1.0 - smoothstep(core * 0.7, core, p.length())
			for b in blobs:
				var d := p.distance_to(Vector2(b.x, b.y))
				f = max(f, 1.0 - smoothstep(b.z * 0.6, b.z, d))
			if f <= 0.0:
				img.set_pixel(x, y, Color(0, 0, 0, 0)); continue
			var dark := 1.0 - smoothstep(0.0, core * 0.5, p.length())
			var c := Color(0.42, 0.02, 0.025).lerp(Color(0.2, 0.0, 0.01), dark)
			img.set_pixel(x, y, Color(c.r, c.g, c.b, clamp(f * 1.4, 0.0, 1.0) * lerp(edge_alpha, 1.0, dark)))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

## Лужа: неровный край по шуму, тёмная середина.
static func _pool_img(size: int, seed_v: int) -> Texture2D:
	var n := FastNoiseLite.new(); n.seed = seed_v; n.frequency = 0.035; n.fractal_octaves = 3
	var img := Image.create(size, size, false, Image.FORMAT_RGBA8)
	for y in size:
		for x in size:
			var p := Vector2(x + 0.5, y + 0.5) / size * 2.0 - Vector2.ONE
			var r0 := 0.62 + 0.3 * n.get_noise_2d(x, y)
			var l := p.length()
			var f := 1.0 - smoothstep(r0 - 0.06, r0, l)
			if f <= 0.0:
				img.set_pixel(x, y, Color(0, 0, 0, 0)); continue
			var inner := 1.0 - smoothstep(0.0, r0, l)
			var c := Color(0.3, 0.012, 0.018).lerp(Color(0.13, 0.0, 0.006), inner)
			img.set_pixel(x, y, Color(c.r, c.g, c.b, f * (0.88 + 0.12 * inner)))
	img.generate_mipmaps()
	return ImageTexture.create_from_image(img)

## Рана на теле: декаль, приклеенная к кости (едет вместе с ней и в рэгдолле).
static func wound(host: Node3D, pos: Vector3, normal: Vector3, size := 0.11) -> Decal:
	var d := Decal.new()
	d.texture_albedo = wound_texture()
	d.size = Vector3(size, 0.16, size)
	d.cull_mask = WOUND_LAYER
	d.upper_fade = 0.3; d.lower_fade = 0.3
	d.albedo_mix = 1.0
	host.add_child(d)
	d.global_transform = Transform3D(_basis_up(normal).rotated(normal, randf() * TAU), pos)
	_track(_wounds, d, WOUND_MAX)
	return d

## Лужа под телом, растёт несколько секунд.
static func pool(parent: Node, pos: Vector3, max_size := 1.1) -> Decal:
	var d := Decal.new()
	d.texture_albedo = pool_texture()
	d.size = Vector3(0.1, 0.6, 0.1)
	d.cull_mask = WORLD_LAYER
	d.albedo_mix = 1.0
	parent.add_child(d)
	d.global_position = pos
	d.rotate_y(randf() * TAU)
	_track(_pools, d, POOL_MAX)
	var tw := d.create_tween()
	tw.tween_property(d, "size", Vector3(max_size, 0.6, max_size * randf_range(0.75, 1.0)), 7.0) \
		.set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	return d

static func _track(list: Array, d: Decal, cap: int) -> void:
	list.append(d)
	if list.size() <= cap: return
	var keep: Array = []
	for x in list:
		if is_instance_valid(x): keep.append(x)
	while keep.size() > cap:
		var old: Decal = keep.pop_front()
		old.queue_free()
	list.clear()
	list.append_array(keep)

## Брызги из раны и выходного отверстия.
static func spray(parent: Node, pos: Vector3, dir: Vector3, amount := 14) -> void:
	if _drop_mat == null:
		_drop_mat = StandardMaterial3D.new()
		_drop_mat.albedo_color = Color(0.35, 0.01, 0.015)
		_drop_mat.roughness = 0.35
		_drop_mat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
		_drop_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	var ps := CPUParticles3D.new()
	ps.one_shot = true; ps.amount = amount; ps.lifetime = 0.55; ps.explosiveness = 0.95
	ps.direction = dir; ps.spread = 22
	ps.initial_velocity_min = 1.5; ps.initial_velocity_max = 4.5
	ps.gravity = Vector3(0, -9.8, 0)
	ps.scale_amount_min = 0.5; ps.scale_amount_max = 1.4
	var qm := QuadMesh.new(); qm.size = Vector2(0.03, 0.03); qm.material = _drop_mat
	ps.mesh = qm
	ps.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(ps)
	ps.global_position = pos
	ps.emitting = true
	ps.get_tree().create_timer(1.0, false).timeout.connect(ps.queue_free)

static func _basis_up(n: Vector3) -> Basis:
	var up := n.normalized()
	var side := Vector3.RIGHT if abs(up.dot(Vector3.RIGHT)) < 0.9 else Vector3.FORWARD
	var bx := side.cross(up).normalized()
	var bz := bx.cross(up).normalized()
	return Basis(bx, up, bz)
