class_name DayEveningCycle
extends Resource
## Профиль плавного перехода времени суток от дня (k = 0) к вечеру (k = 1).
## Задаёт длительность, стартовое время и ключевые кадры для солнца, неба, тумана, ambient,
## экспозиции и включения фонарей/лучей.

@export_group("Время цикла")
@export_range(0.0, 1.0, 0.01) var start_time := 0.0           ## 0.0 — день, 0.65 — закат, 1.0 — вечер
@export_range(0.1, 60.0, 0.1) var transition_minutes := 6.0   ## длительность перехода от 0 до 1 (мин)

@export_group("Солнце и направление")
@export var sun_az_day := Vector3(0.72, 0.0, -0.68)
@export var sun_az_evening := Vector3(0.92, 0.0, -0.38)
@export_range(-0.2, 1.4, 0.01) var sun_elev_day := 0.62       ## ~35° днём
@export_range(-0.2, 1.4, 0.01) var sun_elev_evening := -0.03  ## у горизонта вечером
@export_range(0.1, 0.6, 0.01) var min_light_elev := 0.22      ## минимальный угол DirectionalLight для стабильных теней

@export_group("Фонари к вечеру")
@export_range(0.0, 1.0, 0.01) var lamp_on_min := 0.50         ## начало каскадного включения уличных фонарей
@export_range(0.0, 1.0, 0.01) var lamp_on_max := 0.72         ## все уличные фонари включены
@export_range(0.0, 1.0, 0.01) var flood_day_energy := 0.25    ## доля яркости прожекторов стадиона днём
@export_range(0.0, 1.0, 0.01) var street_min_energy := 0.0    ## стартовая яркость уличного фонаря при включении (0 — разгорается с нуля)
@export_range(0.05, 0.5, 0.01) var lamp_ramp := 0.18          ## за какую долю цикла фонарь набирает полную яркость

## Ключевые кадры: 0.0 — день, 0.35 — вторая половина дня,
## 0.68 — золотой час / предвечерье, 1.0 — вечерние сумерки.
const KEYS := [
	{
		"k": 0.0,
		"sun": "fff4e4", "sun_e": 1.75,
		"ambient": "dce6f0", "ambient_e": 0.68,
		"fog": "aeb7c0", "fog_d": 0.0022, "fog_sky": 0.12,
		"vfog": 0.0014, "vfog_lift": 0.20,
		"exposure": 1.00, "contrast": 1.20, "saturation": 1.06,
		"sky_day": 1.00, "sky_moon": 0.00, "sky_glow": 0.05, "sky_sun": 0.92,
		"sky_bright": 0.92, "hdri_mix": 0.85, "hdri_day_w": 1.00,
	},
	{
		"k": 0.35,
		"sun": "ffe2bc", "sun_e": 1.48,
		"ambient": "d2d6dc", "ambient_e": 0.60,
		"fog": "9fa4ab", "fog_d": 0.0036, "fog_sky": 0.16,
		"vfog": 0.0020, "vfog_lift": 0.24,
		"exposure": 1.04, "contrast": 1.18, "saturation": 1.04,
		"sky_day": 0.80, "sky_moon": 0.00, "sky_glow": 0.34, "sky_sun": 0.78,
		"sky_bright": 0.95, "hdri_mix": 0.82, "hdri_day_w": 0.55,
	},
	{
		"k": 0.68,
		"sun": "ff9f62", "sun_e": 1.02,
		"ambient": "b89e94", "ambient_e": 0.50,
		"fog": "776e78", "fog_d": 0.0062, "fog_sky": 0.24,
		"vfog": 0.0034, "vfog_lift": 0.30,
		"exposure": 1.12, "contrast": 1.15, "saturation": 1.00,
		"sky_day": 0.44, "sky_moon": 0.12, "sky_glow": 0.82, "sky_sun": 0.42,
		"sky_bright": 1.02, "hdri_mix": 0.55, "hdri_day_w": 0.08,
	},
	{
		"k": 1.0,
		"sun": "7f99c4", "sun_e": 0.52,
		"ambient": "667c9c", "ambient_e": 0.40,
		"fog": "3e4e62", "fog_d": 0.0088, "fog_sky": 0.32,
		"vfog": 0.0046, "vfog_lift": 0.36,
		"exposure": 1.20, "contrast": 1.12, "saturation": 0.92,
		"sky_day": 0.16, "sky_moon": 0.48, "sky_glow": 0.24, "sky_sun": 0.08,
		"sky_bright": 1.10, "hdri_mix": 0.12, "hdri_day_w": 0.00,
	},
]

static func _smooth(a: float, b: float, x: float) -> float:
	var t := clampf((x - a) / maxf(b - a, 0.0001), 0.0, 1.0)
	return t * t * (3.0 - 2.0 * t)

static func dir_at(az: Vector3, elev: float) -> Vector3:
	var h := Vector3(az.x, 0.0, az.z).normalized()
	return Vector3(h.x * cos(elev), sin(elev), h.z * cos(elev)).normalized()

func _sample_field(field: String, kk: float) -> Variant:
	var i := 0
	while i < KEYS.size() - 2 and kk > (KEYS[i + 1]["k"] as float):
		i += 1
	var a: Dictionary = KEYS[i]
	var b: Dictionary = KEYS[i + 1]
	var t := _smooth(a["k"], b["k"], kk)
	var va: Variant = a[field]
	var vb: Variant = b[field]
	if va is String:
		return Color.html(va).lerp(Color.html(vb), t)
	return lerpf(va, vb, t)

## Возвращает интерполированное состояние света, неба, тумана и фонарей для k ∈ [0, 1].
func sample(kk: float) -> Dictionary:
	var k := clampf(kk, 0.0, 1.0)
	var sun_az := sun_az_day.lerp(sun_az_evening, _smooth(0.0, 1.0, k))
	var sun_elev := lerpf(sun_elev_day, sun_elev_evening, _smooth(0.0, 0.92, k))
	var sun_dir := dir_at(sun_az, sun_elev)
	var light_dir := dir_at(sun_az, maxf(sun_elev, min_light_elev))
	var evening := _smooth(0.35, 1.0, k)
	return {
		"k": k,
		"evening": evening,
		"sun_dir": sun_dir,
		"light_dir": light_dir,
		"sun_color": _sample_field("sun", k),
		"sun_energy": _sample_field("sun_e", k),
		"ambient_color": _sample_field("ambient", k),
		"ambient_energy": _sample_field("ambient_e", k),
		"fog_color": _sample_field("fog", k),
		"fog_density": _sample_field("fog_d", k),
		"fog_sky": _sample_field("fog_sky", k),
		"vfog_density": _sample_field("vfog", k),
		"vfog_lift": _sample_field("vfog_lift", k),
		"exposure": _sample_field("exposure", k),
		"contrast": _sample_field("contrast", k),
		"saturation": _sample_field("saturation", k),
		"sky_day": _sample_field("sky_day", k),
		"sky_moon": _sample_field("sky_moon", k),
		"sky_glow": _sample_field("sky_glow", k),
		"sky_sun": _sample_field("sky_sun", k),
		"sky_bright": _sample_field("sky_bright", k),
		"hdri_mix": _sample_field("hdri_mix", k),
		"hdri_day_w": _sample_field("hdri_day_w", k),
		"flood_gain": lerpf(flood_day_energy, 1.0, evening),
	}

## Коэффициент яркости уличного фонаря [0..1] (0 — выключен): с порога threshold разгорается за lamp_ramp.
func street_lamp_gain(kk: float, threshold: float) -> float:
	if kk < threshold:
		return 0.0
	var ramp := _smooth(threshold, minf(threshold + lamp_ramp, 1.0), kk)
	return maxf(lerpf(street_min_energy, 1.0, ramp), 0.001)
