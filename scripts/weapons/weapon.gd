extends Node3D
## Общая основа оружия: модель у камеры, покачивание, отдача, вспышка выстрела.

var id := ""
var player: Node = null
var model: Node3D
var muzzle: Node3D
var flash_light: OmniLight3D
var flash_mesh: MeshInstance3D
var flash_t := 0.0
var kick := 0.0          # отдача модели (0..1.5)
var view_pitch_kick := 0.0
var sway := Vector2.ZERO
var draw_t := 0.0        # 0 → только достали, 1 → готово
var hip_pos := Vector3(0.2, -0.19, -0.22)
var aim_pos := Vector3(0.0, -0.095, -0.12)
var hide_when_scoped := false
var arms: Node3D
var bob_scale := 1.0     # доля покачивания при ходьбе (у анимированных рук ход уже в анимации)
var view_roll_kick := 0.0   # боковой «рывок» камеры при выстреле
var work_t := -1.0          # затвор/перезарядка: время от начала движения, −1 — нет
var work_len := 0.0
var work_pos := Vector3.ZERO  # смещение модели в разгар движения
var work_rot := Vector3.ZERO
var smoke: CPUParticles3D
var smoke_puff := 6
const SHELL_MAX := 36
static var shells: Array = []
static var _shell_mesh: CylinderMesh
static var _shell_mat: StandardMaterial3D

## Положение кистей и локтей в системе модели оружия (см. arms.gd); пусто — без рук.
func arms_config() -> Dictionary: return {}

func _ready() -> void:
	model = Node3D.new(); add_child(model)
	build_model()
	var ac := arms_config()
	if not ac.is_empty():
		var ar := preload("res://scripts/weapons/arms.gd").new(ac)
		model.add_child(ar)
		arms = ar
	flash_light = OmniLight3D.new()
	flash_light.light_color = Color(1.0, 0.7, 0.35)
	flash_light.omni_range = 14.0; flash_light.light_energy = 0.0
	muzzle.add_child(flash_light)
	flash_mesh = MeshInstance3D.new()
	var qm := QuadMesh.new(); qm.size = Vector2(0.22, 0.22)
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	m.albedo_texture = _flash_texture()
	m.albedo_color = Color(1.0, 0.75, 0.4)
	qm.material = m
	flash_mesh.mesh = qm; flash_mesh.visible = false
	flash_mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	muzzle.add_child(flash_mesh)
	_build_smoke()

func build_model() -> void:
	muzzle = Node3D.new(); model.add_child(muzzle)

# --- переопределяется ---
func trigger() -> void: pass
func hold() -> void: pass
func view_angle(z: float) -> float: return 62.0 - 14.0 * z
## Множитель чувствительности мыши в прицеле: отношение тангенсов половин углов обзора,
## чтобы градус на экране соответствовал одному и тому же сдвигу мыши при любом зуме (свод 4.6).
func view_scale(z: float) -> float:
	return tan(deg_to_rad(view_angle(z) * 0.5)) / tan(deg_to_rad(view_angle(0.0) * 0.5))
func scoped() -> bool: return false

func on_draw() -> void: draw_t = 0.0
func on_holster() -> void: pass

func add_sway(rel: Vector2) -> void:
	sway += rel * 0.0006

func view_kick() -> Vector2:
	return Vector2(view_pitch_kick, view_roll_kick)

## Отдача камеры: подброс вверх и случайный крен/увод в сторону. Значения небольшие, сумма быстро затухает.
func recoil_view(pitch: float, roll := 0.0) -> void:
	view_pitch_kick += pitch
	view_roll_kick += roll * (1.0 if randf() < 0.5 else -1.0) * randf_range(0.5, 1.0)

## Движение затвора или смены магазина: модель отклоняется на work_pos/work_rot и возвращается (колокол по времени).
func start_work(length: float, pos: Vector3, rot: Vector3) -> void:
	work_t = 0.0; work_len = length; work_pos = pos; work_rot = rot

func _build_smoke() -> void:
	smoke = CPUParticles3D.new()
	smoke.one_shot = true; smoke.emitting = false; smoke.explosiveness = 0.9
	smoke.amount = 10; smoke.lifetime = 1.6; smoke.local_coords = false
	smoke.direction = Vector3(0, 0.25, -1.0); smoke.spread = 28.0
	smoke.initial_velocity_min = 0.35; smoke.initial_velocity_max = 1.1
	smoke.damping_min = 0.6; smoke.damping_max = 1.0
	smoke.gravity = Vector3(0, 0.12, 0)
	smoke.scale_amount_min = 0.5; smoke.scale_amount_max = 1.2
	var sm := StandardMaterial3D.new(); sm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	sm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; sm.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	sm.vertex_color_use_as_albedo = true; sm.albedo_color = Color(0.82, 0.82, 0.82, 0.5)
	sm.albedo_texture = _soft_texture()
	var q := QuadMesh.new(); q.size = Vector2(0.14, 0.14); q.material = sm; smoke.mesh = q
	var gr := Gradient.new(); gr.set_color(0, Color(0.9, 0.88, 0.85, 0.5)); gr.set_color(1, Color(0.6, 0.6, 0.6, 0.0))
	smoke.color_ramp = gr
	var cv := Curve.new(); cv.add_point(Vector2(0, 0.4)); cv.add_point(Vector2(1, 2.2)); smoke.scale_amount_curve = cv
	smoke.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	muzzle.add_child(smoke)

## Дымок из дула (после выстрела).
func puff() -> void:
	if smoke == null: return
	smoke.amount = smoke_puff
	smoke.restart(); smoke.emitting = true

## Гильза: маленький цилиндр вылетает вправо-вверх-назад от окна выброса (точка в системе модели оружия).
func eject_shell(local_pos: Vector3, length := 0.054, radius := 0.0063) -> void:
	if player == null or not is_inside_tree(): return
	if _shell_mat == null:
		_shell_mat = StandardMaterial3D.new()
		_shell_mat.albedo_color = Color(0.78, 0.55, 0.2); _shell_mat.metallic = 0.9; _shell_mat.roughness = 0.35
	var rb := RigidBody3D.new()
	rb.collision_layer = 0; rb.collision_mask = 1
	rb.mass = 0.02; rb.continuous_cd = true
	rb.contact_monitor = true; rb.max_contacts_reported = 1
	var cs := CollisionShape3D.new(); var sh := CylinderShape3D.new(); sh.radius = radius; sh.height = length; cs.shape = sh
	rb.add_child(cs)
	var mi := MeshInstance3D.new(); var cm := CylinderMesh.new()
	cm.top_radius = radius * 0.85; cm.bottom_radius = radius; cm.height = length; cm.radial_segments = 8
	mi.mesh = cm; mi.material_override = _shell_mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	rb.add_child(mi)
	var host: Node = player.get_tree().current_scene
	if host == null: host = player.get_tree().root
	host.add_child(rb)
	var xf: Transform3D = model.global_transform
	rb.global_position = xf * local_pos
	rb.global_basis = xf.basis * Basis(Vector3.RIGHT, PI / 2.0)
	var right := xf.basis.x.normalized()
	rb.linear_velocity = right * randf_range(1.8, 3.0) + Vector3(0, randf_range(1.4, 2.4), 0) + xf.basis.z.normalized() * randf_range(0.2, 0.8)
	if "velocity" in player: rb.linear_velocity += player.velocity * 0.8
	rb.angular_velocity = Vector3(randf_range(-30, 30), randf_range(-30, 30), randf_range(-30, 30))
	var once := [false]
	rb.body_entered.connect(func(_b: Node):
		if once[0]: return
		once[0] = true
		Sfx.play_at("metal", rb.global_position, -26.0))
	shells.append(rb)
	while shells.size() > SHELL_MAX:
		var old = shells.pop_front()
		if is_instance_valid(old): old.queue_free()
	player.get_tree().create_timer(6.0).timeout.connect(func():
		if is_instance_valid(rb): rb.queue_free())

func muzzle_world() -> Vector3:
	return muzzle.global_position

func aim_dir() -> Vector3:
	return -player.cam.global_transform.basis.z

func flash() -> void:
	flash_t = 0.06
	flash_mesh.rotation.z = randf() * TAU
	flash_mesh.scale = Vector3.ONE * randf_range(0.8, 1.3)
	puff()

func _process(dt: float) -> void:
	dt /= Engine.time_scale  # оружие двигается в реальном времени
	draw_t = min(1.0, draw_t + dt * 2.6)
	kick = lerp(kick, 0.0, 1.0 - exp(-dt * 14.0))
	view_pitch_kick = lerp(view_pitch_kick, 0.0, 1.0 - exp(-dt * 10.0))
	view_roll_kick = lerp(view_roll_kick, 0.0, 1.0 - exp(-dt * 9.0))
	var wk := 0.0
	if work_t >= 0.0:
		work_t += dt
		var u := work_t / maxf(work_len, 0.01)
		if u >= 1.0: work_t = -1.0
		else: wk = sin(u * PI)       # туда и обратно
	sway = sway.lerp(Vector2.ZERO, 1.0 - exp(-dt * 8.0))
	sway = sway.limit_length(0.08)
	flash_t -= dt
	var f := flash_t > 0.0
	flash_mesh.visible = f and not scoped()
	flash_light.light_energy = (8.0 if f else 0.0) * (0.3 if scoped() else 1.0)
	if player == null: return
	var z: float = player.zoom
	var ease := smoothstep(0.0, 1.0, clamp(z / 0.48, 0.0, 1.0))
	var out := 1.0 - ease
	var lift := pow(1.0 - draw_t, 3.0)
	var breath: float = sin(Time.get_ticks_msec() * 0.00235) * 0.003 + cos(player.steps * 2.0) * 0.009 * player.bob * bob_scale
	var drift: float = sin(player.steps) * 0.012 * player.bob * bob_scale
	var p := hip_pos.lerp(aim_pos, ease)
	p += Vector3(drift - sway.x * out, breath - sway.y * out - 0.245 * lift, 0.054 * kick + 0.039 * lift)
	model.position = p + work_pos * wk
	model.rotation = Vector3(0.13 * kick - 0.22 * lift + sway.y * out, sway.x * out + 0.06 * out, -0.05 * out + 0.36 * lift * out) + work_rot * wk
	model.visible = not (hide_when_scoped and scoped())

static var _soft_tex: GradientTexture2D
## Мягкое круглое пятно для дыма: без него частицы видны квадратами.
static func _soft_texture() -> Texture2D:
	if _soft_tex == null:
		var g := Gradient.new()
		g.set_color(0, Color(1, 1, 1, 1)); g.set_color(1, Color(1, 1, 1, 0))
		_soft_tex = GradientTexture2D.new()
		_soft_tex.gradient = g; _soft_tex.fill = GradientTexture2D.FILL_RADIAL
		_soft_tex.fill_from = Vector2(0.5, 0.5); _soft_tex.fill_to = Vector2(1.0, 0.5)
		_soft_tex.width = 64; _soft_tex.height = 64
	return _soft_tex

func _flash_texture() -> Texture2D:
	var s := 64
	var img := Image.create(s, s, false, Image.FORMAT_RGBA8)
	for y in s:
		for x in s:
			var v := Vector2(x - s / 2.0, y - s / 2.0) / (s / 2.0)
			var r := v.length()
			var star: float = max(0.0, 1.0 - abs(v.x) * 6.0) * max(0.0, 1.0 - abs(v.y)) + max(0.0, 1.0 - abs(v.y) * 6.0) * max(0.0, 1.0 - abs(v.x))
			var a: float = clamp(pow(max(0.0, 1.0 - r), 2.0) + star * 0.6, 0.0, 1.0)
			img.set_pixel(x, y, Color(1, 1, 1, a))
	return ImageTexture.create_from_image(img)

# --- помощники для моделей из примитивов ---
static func mat(c: Color, rough := 0.6, metal := 0.0) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c; m.roughness = rough; m.metallic = metal
	return m

func box(parent: Node3D, size: Vector3, pos: Vector3, m: Material, rot := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size
	mi.mesh = bm; mi.material_override = m; mi.position = pos; mi.rotation = rot
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi); return mi

func cyl(parent: Node3D, r: float, length: float, pos: Vector3, m: Material, r2 := -1.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var cm := CylinderMesh.new()
	cm.top_radius = r; cm.bottom_radius = r if r2 < 0 else r2; cm.height = length
	cm.radial_segments = 16
	mi.mesh = cm; mi.material_override = m; mi.position = pos
	mi.rotation = Vector3(PI / 2, 0, 0)  # ось вдоль -Z
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	parent.add_child(mi); return mi
