extends Node
## Цикл «день → вечер» + окружение, свет и дождь квартала.
## set_time(k) — k от 0 (день) до 1 (вечер). Стартует со start_time и плавно переходит в вечер
## за transition_minutes минут игрового времени (через delta, с учётом Engine.time_scale).
## freeze = true — остановить ход времени. Профиль света — scripts/light/day_evening_cycle.gd.

const DAWN_MINUTES := 6.0
const DAWN_RAIN_END := 0.35   # сила дождя днём (к вечеру усиливается до 0.75)

@export var cycle: DayEveningCycle = DayEveningCycle.new()
@export_range(0.0, 1.0, 0.01) var start_time := 0.0
@export_range(0.1, 60.0, 0.1) var transition_minutes := DAWN_MINUTES

var minutes := DAWN_MINUTES
var time := 0.0
var k := 0.0
var freeze := false
var district: Node3D
var brightness := 1.0         # общий множитель яркости

var env: Environment
var sky_mat: ShaderMaterial
var key_light: DirectionalLight3D
var rain: GPUParticles3D
var _lamps: Array = []
var _lamp_at := {}
var _last_dir := Vector3.ZERO
var _hdri_ok := false
var rain_k := 0.0       # текущая сила дождя (0..1), её читает и звук (game.gd)
var beams: LightBeams   # запечённые лучи (создаёт district.install_beams)
const HDRI_DAWN := "res://assets/env/tex/kloppenheim_01_puresky_2k.hdr"
const HDRI_DAY := "res://assets/env/tex/kloofendal_overcast_puresky_2k.hdr"

# Параметры вида (ключи сохранены для tests/look.tscn и --set=...). Значения при k = 0 (день);
# к вечеру смешиваются с ключевыми кадрами DayEveningCycle по коэффициенту evening.
var look := {
	"fog_mul": 1.0,         # множитель экспоненциального тумана
	"vfog": 0.0014,         # базовый объёмный туман днём (переопределяется из look_test)
	"vfog_albedo_lift": 0.2,# осветление альбедо объёмного тумана днём
	"fog_sky": 0.12,        # fog_sky_affect днём
	"contrast": 1.20,       # adjustment_contrast днём
	"saturation": 1.06,     # adjustment_saturation днём
	"ambient_mul": 1.0,     # множитель ambient
	"sun_mul": 1.0,         # множитель яркости солнца
	"exposure_day": 1.0,    # множитель tonemap_exposure днём
	"tonemap": 2,           # 0 лин., 1 Reinhard, 2 Filmic, 3 ACES, 4 AgX
	"white": 4.0,
	"sun_shadow": 1.0,
}
const MOON_AZ := Vector3(-0.43, 0.0, -1.0)
const SUN_AZ := Vector3(0.82, 0.0, -0.52)

static func smooth(a: float, b: float, x: float) -> float:
	var t := clampf((x - a) / maxf(b - a, 0.0001), 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)

static func dir_at(az: Vector3, elev: float) -> Vector3:
	var h := az.normalized()
	return Vector3(h.x * cos(elev), sin(elev), h.z * cos(elev)).normalized()

func _ready() -> void:
	if cycle == null:
		cycle = DayEveningCycle.new()
	if not is_equal_approx(transition_minutes, DAWN_MINUTES):
		cycle.transition_minutes = transition_minutes
	if not is_zero_approx(start_time):
		cycle.start_time = start_time
	minutes = maxf(cycle.transition_minutes, 0.1)
	_make_env()
	_make_rain()
	set_time(cycle.start_time)

func _make_env() -> void:
	sky_mat = ShaderMaterial.new(); sky_mat.shader = load("res://assets/env/sky.gdshader")
	_load_hdri()
	var sky := Sky.new(); sky.sky_material = sky_mat
	sky.radiance_size = Sky.RADIANCE_SIZE_64
	sky.process_mode = Sky.PROCESS_MODE_INCREMENTAL
	env = Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC   # режим и белая точка выставляются в _apply по look
	env.tonemap_exposure = 1.0
	env.ssao_enabled = true; env.ssao_radius = 1.5; env.ssao_intensity = 1.6
	env.ssr_enabled = true; env.ssr_max_steps = 48; env.ssr_fade_in = 0.15; env.ssr_fade_out = 2.0
	env.glow_enabled = true; env.glow_intensity = 0.5; env.glow_bloom = 0.05; env.glow_hdr_threshold = 1.2
	env.fog_enabled = true
	env.fog_mode = Environment.FOG_MODE_EXPONENTIAL
	env.fog_sky_affect = 0.12
	env.volumetric_fog_enabled = true
	env.volumetric_fog_density = 0.0014
	env.volumetric_fog_albedo = Color(0.75, 0.8, 0.88)
	env.volumetric_fog_length = 90.0
	env.volumetric_fog_sky_affect = 0.0
	env.adjustment_enabled = true; env.adjustment_saturation = 1.06; env.adjustment_contrast = 1.2
	var we := WorldEnvironment.new(); we.name = "WorldEnvironment"; we.environment = env
	add_child(we)
	key_light = DirectionalLight3D.new(); key_light.name = "KeyLight"
	key_light.shadow_enabled = true
	key_light.directional_shadow_max_distance = 140.0
	key_light.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
	key_light.shadow_blur = 1.5
	key_light.light_volumetric_fog_energy = 0.4
	key_light.light_specular = 0.2
	add_child(key_light)

## HDRI Poly Haven: яркость приводится к процедурному небу (среднее верхней полусферы ≈ 0.55)
func _load_hdri() -> void:
	if district and not district.use_assets: return
	if not (ResourceLoader.exists(HDRI_DAWN) and ResourceLoader.exists(HDRI_DAY)): return
	var a: Texture2D = load(HDRI_DAWN); var b: Texture2D = load(HDRI_DAY)
	sky_mat.set_shader_parameter("hdri_dawn", a)
	sky_mat.set_shader_parameter("hdri_day", b)
	var img := b.get_image()
	if img:
		if img.is_compressed(): img.decompress()
		img.convert(Image.FORMAT_RGBAF)
		img.resize(64, 32)
		var sum := 0.0
		for y in 14:
			for x in 64: sum += img.get_pixel(x, y).get_luminance()
		var mean := sum / (14.0 * 64.0)
		sky_mat.set_shader_parameter("hdri_energy", 0.55 / maxf(mean, 0.01))
		print("[sky] HDRI: средняя яркость %.3f" % mean)
	sky_mat.set_shader_parameter("hdri_yaw", 0.0)
	_hdri_ok = true

func _make_rain() -> void:
	rain = GPUParticles3D.new(); rain.name = "Rain"
	rain.amount = 9000; rain.lifetime = 1.4; rain.preprocess = 1.4
	rain.local_coords = false
	rain.visibility_aabb = AABB(Vector3(-40, -40, -40), Vector3(80, 60, 80))
	var pm := ParticleProcessMaterial.new()
	pm.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
	pm.emission_box_extents = Vector3(32, 1, 32)
	pm.direction = Vector3(0.06, -1, 0.03); pm.spread = 2.0
	pm.initial_velocity_min = 17.0; pm.initial_velocity_max = 21.0
	pm.gravity = Vector3(0, -2, 0)
	pm.collision_mode = ParticleProcessMaterial.COLLISION_DISABLED
	rain.process_material = pm
	var q := QuadMesh.new(); q.size = Vector2(0.014, 0.55)
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.billboard_mode = BaseMaterial3D.BILLBOARD_FIXED_Y
	m.billboard_keep_scale = true
	m.albedo_color = Color(0.72, 0.84, 1.0, 0.28)
	var grad := Gradient.new(); grad.set_color(0, Color(1, 1, 1, 0)); grad.set_color(1, Color(1, 1, 1, 1))
	var gt := GradientTexture2D.new(); gt.gradient = grad; gt.fill_from = Vector2(0, 0); gt.fill_to = Vector2(0, 1)
	gt.width = 4; gt.height = 64
	m.albedo_texture = gt
	m.disable_receive_shadows = true
	q.material = m
	rain.draw_pass_1 = q
	rain.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(rain)

func register_lamps(list: Array) -> void:
	_lamps = list
	var s := 7
	for l: Node in list:
		s = (s * 1664525 + 1013904223) & 0xffffffff
		var r := float(s) / 4294967296.0
		_lamp_at[l] = -1.0 if l.flood else lerpf(cycle.lamp_on_min, cycle.lamp_on_max, r)   # прожекторы стадиона не гаснут (сборка 20)
	_apply()

func set_time(kk: float) -> void:
	time = clampf(kk, 0.0, 1.0) * minutes * 60.0
	_apply()

func _process(dt: float) -> void:
	if not freeze:
		time = minf(time + dt, maxf(minutes * 60.0, 0.1))
		_apply()
	var cam := get_viewport().get_camera_3d()
	if cam and rain:
		var f := -cam.global_basis.z; f.y = 0.0
		rain.global_position = cam.global_position + Vector3(0, 14, 0) + f.normalized() * 10.0

func _apply() -> void:
	k = clampf(time / maxf(minutes * 60.0, 0.1), 0.0, 1.0)
	var st := cycle.sample(k)
	var evening: float = st.evening
	var lv: Vector3 = st.light_dir
	if lv.distance_to(_last_dir) > 0.005:
		_last_dir = lv
		key_light.look_at_from_position(Vector3.ZERO, -lv, Vector3.UP if absf(lv.y) < 0.99 else Vector3.FORWARD)
	key_light.light_color = st.sun_color
	key_light.light_energy = (st.sun_energy as float) * (look.sun_mul as float) * brightness
	env.ambient_light_color = st.ambient_color
	env.ambient_light_energy = (st.ambient_energy as float) * (look.ambient_mul as float) * brightness
	var fog: Color = st.fog_color
	env.fog_light_color = fog
	env.fog_density = (st.fog_density as float) * (look.fog_mul as float)
	env.fog_sky_affect = lerpf(look.fog_sky as float, st.fog_sky as float, evening)
	env.volumetric_fog_density = lerpf(look.vfog as float, st.vfog_density as float, evening)
	env.volumetric_fog_albedo = fog.lightened(lerpf(look.vfog_albedo_lift as float, st.vfog_lift as float, evening))
	env.tonemap_mode = look.tonemap
	env.tonemap_white = look.white
	env.tonemap_exposure = (st.exposure as float) * (look.exposure_day as float) * brightness
	env.adjustment_contrast = lerpf(look.contrast as float, st.contrast as float, evening)
	env.adjustment_saturation = lerpf(look.saturation as float, st.saturation as float, evening)
	var moon_dir := dir_at(MOON_AZ, lerpf(-0.08, 0.34, smooth(0.55, 1.0, k)))
	sky_mat.set_shader_parameter("dawn_s", Vector4(st.sky_day, st.sky_moon, st.sky_glow, st.sky_sun))
	sky_mat.set_shader_parameter("sun_dir", st.sun_dir)
	sky_mat.set_shader_parameter("moon_dir", moon_dir)
	sky_mat.set_shader_parameter("fog_tint", fog)
	sky_mat.set_shader_parameter("brightness", st.sky_bright)
	sky_mat.set_shader_parameter("hdri_mix", (st.hdri_mix as float) if _hdri_ok else 0.0)
	sky_mat.set_shader_parameter("hdri_day_w", st.hdri_day_w)
	if beams: beams.set_k(k)
	rain_k = lerpf(DAWN_RAIN_END, 0.75, evening)
	if rain: rain.amount_ratio = rain_k
	var night := smooth(0.45, 0.95, k)
	if district:
		for m: ShaderMaterial in district.all_mats():
			m.set_shader_parameter("wet", lerpf(0.70, 0.95, evening))
			m.set_shader_parameter("rain", rain_k)
			m.set_shader_parameter("night", night)
			m.set_shader_parameter("lit_windows", 0.34 * night)
		var trk := district.get_node_or_null("Ground/Track") as MeshInstance3D
		if trk:
			var sm := trk.material_override as ShaderMaterial
			sm.set_shader_parameter("rain", rain_k)
	for l: Node in _lamps:
		if not is_instance_valid(l): continue
		var thr: float = _lamp_at.get(l, cycle.lamp_on_min)
		var gain := (st.flood_gain as float) if l.flood else cycle.street_lamp_gain(k, thr)
		l.set_powered(gain > 0.0)
		if l.is_lit():
			for i in l.lights.size():
				if i < l.energies.size():
					l.lights[i].light_energy = (l.energies[i] as float) * gain
			for b in l.bulbs:
				var bm := b.material_override as StandardMaterial3D
				if bm:
					bm.emission_energy_multiplier = (bm.get_meta("e", 4.0) as float) * gain
