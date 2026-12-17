extends Node
## Качество графики: Максимум (как раньше) → Высокое → Среднее → Низкое, F11 переключает по кругу
## (Авто → Максимум → Высокое → Среднее → Низкое). Авто стартует с Максимума и снижает уровень,
## если средний FPS за 4 с ниже порога. Повышать само не будет. Выбор хранится в user://settings.cfg.
## Ключи после --: --quality=0..3 (фиксировать уровень), --fps-floor=30..60 (порог авто-понижения), --noauto.
## Основные затраты: SSR и SSAO, 4 каскада теней на весь район, объёмный туман, дождь на 9000 частиц,
## разрешение. LOD моделей — Viewport.mesh_lod_threshold (LOD у импортированных GLB уже сгенерированы).

signal level_changed(level: int)

const NAMES := ["Низкое", "Среднее", "Высокое", "Максимум"]
const FPS_FLOOR := 50.0
const WINDOW := 4.0
const WARMUP := 8.0
const COOLDOWN := 6.0
const SETTINGS := [
	# Низкое
	{"ssr": false, "ssao": false, "glow": false, "vfog": false, "splits": 0, "dist": 50.0, "blur": 0.0,
	 "scale": 0.7, "lod": 5.0, "rain": 2500, "taa": false, "atlas": 2048, "fog_vol": 32},
	# Среднее
	{"ssr": false, "ssao": false, "glow": true, "vfog": true, "splits": 2, "dist": 80.0, "blur": 1.0,
	 "scale": 0.85, "lod": 3.0, "rain": 4500, "taa": false, "atlas": 4096, "fog_vol": 48},
	# Высокое
	{"ssr": false, "ssao": true, "glow": true, "vfog": true, "splits": 4, "dist": 110.0, "blur": 1.5,
	 "scale": 1.0, "lod": 2.0, "rain": 6500, "taa": true, "atlas": 4096, "fog_vol": 64},
	# Максимум
	{"ssr": true, "ssao": true, "glow": true, "vfog": true, "splits": 4, "dist": 140.0, "blur": 1.5,
	 "scale": 1.0, "lod": 1.0, "rain": 9000, "taa": true, "atlas": 4096, "fog_vol": 64},
]

var game: Node
var level := 3
var auto := true
var fps_floor := FPS_FLOOR
var hud_message := true
var _t := 0.0
var _acc := 0.0
var _frames := 0
var _cool := 0.0
var _enabled_auto := true

func setup(parent: Node) -> void:
	game = parent
	var args := OS.get_cmdline_user_args()
	auto = Settings.quality == -1
	level = Settings.auto_level if auto else Settings.quality
	fps_floor = clampf(float(Settings.fps_floor), 30.0, 60.0)
	if auto and get_tree().get_meta("free_arrival",false):
		level = mini(level, 2)
	for a in args:
		if a.begins_with("--quality="):
			level = clampi(int(a.substr(10)), 0, 3)
			auto = false
		elif a.begins_with("--fps-floor="):
			fps_floor = clampf(float(a.substr(12)), 30.0, 60.0)
	_enabled_auto = DisplayServer.get_name() != "headless" and not args.has("--noauto")
	for a in args:
		if a.begins_with("--shot"): _enabled_auto = false
	apply(level)

func _save() -> void:
	Settings.quality = -1 if auto else level
	if auto: Settings.auto_level = level
	Settings.save()

func apply_preferences() -> void:
	auto = Settings.quality == -1
	fps_floor = clampf(float(Settings.fps_floor), 30.0, 60.0)
	apply(Settings.auto_level if auto else Settings.quality)
	_acc = 0.0
	_frames = 0
	_t = 0.0

func label() -> String:
	return ("Авто · " if auto else "") + NAMES[level]

func apply(l: int) -> void:
	level = clampi(l, 0, 3)
	var s: Dictionary = SETTINGS[level]
	VehModelSwap.set_low_detail(get_tree(), level <= 1)
	var vp := get_viewport()
	vp.use_taa = s.taa
	vp.screen_space_aa = Viewport.SCREEN_SPACE_AA_DISABLED if s.taa else Viewport.SCREEN_SPACE_AA_FXAA
	vp.mesh_lod_threshold = s.lod
	vp.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR if s.scale >= 0.999 else Viewport.SCALING_3D_MODE_FSR
	vp.scaling_3d_scale = s.scale
	RenderingServer.directional_shadow_atlas_set_size(s.atlas, true)
	RenderingServer.environment_set_volumetric_fog_volume_size(s.fog_vol, s.fog_vol)
	var d = game.get("district") if game else null
	var sky = d.get("sky") if d else null
	if sky:
		var env: Environment = sky.env
		env.ssr_enabled = s.ssr
		env.ssao_enabled = s.ssao
		env.glow_enabled = s.glow
		env.volumetric_fog_enabled = s.vfog
		var kl: DirectionalLight3D = sky.key_light
		kl.shadow_enabled = true
		kl.directional_shadow_max_distance = s.dist
		kl.shadow_blur = s.blur
		match s.splits:
			0: kl.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
			2: kl.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS
			_: kl.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
		var rain = sky.get("rain")
		if rain and rain.amount != s.rain: rain.amount = s.rain
	level_changed.emit(level)

func cycle() -> void:
	# Авто → Максимум → Высокое → Среднее → Низкое → Авто
	if auto:
		auto = false; apply(3)
	elif level > 0:
		apply(level - 1)
	else:
		auto = true; apply(3)
	_acc = 0.0; _frames = 0; _t = 0.0
	_save()
	_say()

func _say() -> void:
	if hud_message and game and game.get("hud"):
		game.hud.message("Графика: %s   (F11 — сменить)" % label(), 2.5)
	print("[quality] ", label())

func _process(dt: float) -> void:
	if not (auto and _enabled_auto): return
	if get_tree().get_meta("warming", false): return
	var opening := game.get_node_or_null("Arrival")
	if opening and opening.get("walking") == false: return
	_t += dt
	_cool = maxf(0.0, _cool - dt)
	if _t < WARMUP or _cool > 0.0: return
	_acc += dt; _frames += 1
	if _acc >= WINDOW:
		var fps := _frames / _acc
		_acc = 0.0; _frames = 0
		if fps < fps_floor and level > 0 and Engine.time_scale >= 0.99:
			apply(level - 1)
			_cool = COOLDOWN
			_save()
			_say()

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed and not e.echo and e.physical_keycode == KEY_F11:
		cycle()
		get_viewport().set_input_as_handled()
