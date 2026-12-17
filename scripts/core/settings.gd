extends Node
## Физические клавиши работают и в русской раскладке. Внутри игры сохраняем
## исходные коды действий, чтобы не менять контракты сценария и тестов.
signal changed
const FILE := "user://settings.cfg"
const ACTIONS := {
	KEY_W: "Вперёд", KEY_S: "Назад", KEY_A: "Влево", KEY_D: "Вправо",
	KEY_SHIFT: "Бег", KEY_SPACE: "Прыжок", KEY_CTRL: "Присесть", KEY_C: "Присесть / камера машины",
	KEY_Z: "Лечь", KEY_E: "Действие", KEY_R: "Перезарядка",
	KEY_1: "Слот 1", KEY_2: "Слот 2", KEY_3: "Слот 3", KEY_4: "Слот 4", KEY_5: "Слот 5",
	KEY_B: "С контрольной точки", KEY_Q: "Замедление",
}
const RESERVED := [KEY_ESCAPE, KEY_ENTER, KEY_KP_ENTER, KEY_TAB, KEY_META, KEY_ALT,
	KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_T, KEY_Y, KEY_U, KEY_H, KEY_G]
const CROSSHAIR_NAMES := ["Крест", "Точка", "Скрыть"]
const CHANNELS := {
	"Master": "Общая громкость", "Voice": "Голоса", "Music": "Музыка",
	"Effects": "Эффекты", "Guns": "Выстрелы", "Ambience": "Окружение", "UI": "Интерфейс",
}
var config_path := FILE
var fov := 94
var sensitivity := 1.0
var invert_y := false
var subtitles := true
var bob := true
var shake := true
var marker := true
var quality := -1
var auto_level := 3
var fps_floor := 50
var colorblind := false
var crosshair := 0
var volumes := {}
var keys := {}
var _codes := {}

func _ready() -> void:
	get_tree().root.size_changed.connect(_scale_ui)
	_scale_ui()
	if AudioServer.get_bus_index("Music") < 0:
		AudioServer.add_bus()
		AudioServer.set_bus_name(AudioServer.bus_count - 1, "Music")
	load_settings()

## Canvas Items + Expand сохраняют пропорции. На малых окнах шрифт и
## области нажатия занимают больше места, а прокрутка остаётся внутри панели.
func _scale_ui() -> void:
	var win := get_tree().root
	var size := win.size
	if size.x <= 0 or size.y <= 0: return
	var scale := clampf(minf(size.x / 1440.0, size.y / 810.0), 0.76, 1.0)
	var design := Vector2i(roundi(1600 * scale), maxi(800, roundi(900 * scale)))
	if win.content_scale_size != design: win.content_scale_size = design

func load_settings(path: String = config_path) -> void:
	var cfg := ConfigFile.new()
	if cfg.load(path) != OK:
		cfg.clear()
	fov = roundi(_number(cfg, "view", "fov", 94, 70, 110))
	sensitivity = _number(cfg, "view", "sensitivity", 1.0, 0.1, 4.0)
	invert_y = _flag(cfg, "invert_y", false)
	subtitles = _flag(cfg, "subtitles", true)
	bob = _flag(cfg, "bob", true)
	shake = _flag(cfg, "shake", true)
	marker = _flag(cfg, "marker", true)
	var old := ConfigFile.new()
	if not cfg.has_section_key("view", "quality") and old.load("user://quality.cfg") == OK:
		auto_level = int(_number(old, "q", "level", 3, 0, 3))
		quality = -1 if old.get_value("q", "auto", true) else auto_level
	else:
		quality = int(_number(cfg, "view", "quality", -1, -1, 3))
		auto_level = int(_number(cfg, "view", "auto_level", 3, 0, 3))
	fps_floor = roundi(_number(cfg, "view", "fps_floor", 50, 30, 60))
	colorblind = _flag(cfg, "colorblind", false)
	crosshair = roundi(_number(cfg, "view", "crosshair", 0, 0, 2))
	for bus in CHANNELS:
		set_volume(bus, _number(cfg, "audio", bus, 100, 0, 100))
	reset_keys()
	var loaded := {}
	for action in _active_actions():
		var value = cfg.get_value("keys", str(action), action)
		if not value is int or not allowed(value) or loaded.has(value):
			reset_keys()
			break
		loaded[value] = action
		keys[action] = value
	_rebuild_codes()
	changed.emit()

func _number(cfg: ConfigFile, section: String, key: String, fallback: float, low: float, high: float) -> float:
	var v = cfg.get_value(section, key, fallback)
	if (v is float or v is int) and is_finite(v):
		return clampf(v, low, high)
	return fallback

func _flag(cfg: ConfigFile, key: String, fallback: bool) -> bool:
	var v = cfg.get_value("view", key, fallback)
	return v if v is bool else fallback

func save(path: String = config_path) -> Error:
	var cfg := ConfigFile.new()
	for key in ["fov", "sensitivity", "invert_y", "subtitles", "bob", "shake", "marker", "quality", "auto_level", "fps_floor", "colorblind", "crosshair"]:
		cfg.set_value("view", key, get(key))
	for bus in volumes:
		cfg.set_value("audio", bus, volumes[bus])
	for action in keys:
		cfg.set_value("keys", str(action), keys[action])
	var err := cfg.save(path)
	if err != OK:
		push_warning("Не удалось сохранить настройки: " + error_string(err))
	changed.emit()
	return err

func set_volume(channel: String, value: float) -> void:
	volumes[channel] = clampf(value, 0.0, 100.0)
	# Mix управляет контузией и приглушением под речь. Не перезаписываем его.
	var buses := ["Near", "World", "Distant"] if channel == "Effects" else [channel]
	for bus in buses:
		var index := AudioServer.get_bus_index(bus)
		if index < 0: continue
		AudioServer.set_bus_mute(index, volumes[channel] <= 0)
		var base := -1.0 if bus == "Ambience" else 0.0
		AudioServer.set_bus_volume_db(index, base + linear_to_db(maxf(0.0001, volumes[channel] / 100.0)))

func _active_actions() -> Array:
	var list := []
	for action in ACTIONS:
		if action == KEY_Q and not OS.is_debug_build(): continue
		list.append(action)
	return list

func reset_keys() -> void:
	keys.clear()
	for action in _active_actions():
		keys[action] = action
	_rebuild_codes()

func _rebuild_codes() -> void:
	_codes.clear()
	for action in keys:
		_codes[keys[action]] = action

func allowed(key: int) -> bool:
	return key > 0 and key < KEY_UNKNOWN and key not in RESERVED and not (key >= KEY_F1 and key <= KEY_F35) and not OS.get_keycode_string(key).is_empty()

func bind_key(action: int, key: int) -> bool:
	if not keys.has(action) or not allowed(key): return false
	# Если кнопка занята, меняем действия местами. Потерять привязку нельзя.
	if _codes.has(key): keys[_codes[key]] = keys[action]
	keys[action] = key
	_rebuild_codes()
	return true

func code(event: InputEventKey) -> int:
	var key := event.physical_keycode if event.physical_keycode else event.keycode
	return _codes.get(key, 0 if keys.has(key) else key)

func held(action: int) -> bool:
	return Input.is_physical_key_pressed(keys.get(action, action))

func key_name(action: int) -> String:
	var key: int = keys.get(action, action)
	return "Пробел" if key == KEY_SPACE else OS.get_keycode_string(key)

func mouse_factor() -> Vector2:
	return Vector2(sensitivity, -sensitivity if invert_y else sensitivity)

func vertical_fov(aspect: float, original := 62.0) -> float:
	# Горизонтальные 94° при 16:9 ≈ вертикальные 62° (KEEP_HEIGHT).
	# Сохраняем кратность обзора, которую задала текущая камера.
	var scale := tan(deg_to_rad(original * 0.5)) / tan(deg_to_rad(31.0))
	return rad_to_deg(2.0 * atan(tan(deg_to_rad(fov * 0.5)) * scale / maxf(aspect, 0.01)))

func feedback_palette() -> Dictionary:
	if colorblind:
		return {
			"hit": Color(0.0, 0.72, 1.0),
			"head": Color(1.0, 0.9, 0.25),
			"kill": Color(1.0, 1.0, 1.0),
			"damage": Color(1.0, 0.62, 0.0),
			"damage_dark": Vector3(0.28, 0.14, 0.0),
			"damage_bright": Vector3(0.95, 0.56, 0.0),
			"hp_low": Color(1.0, 0.62, 0.0),
			"hp_mid": Color(0.35, 0.78, 1.0),
			"ammo_low": Color(1.0, 0.68, 0.0),
			"heat_cool": Color(0.25, 0.78, 1.0),
			"heat_hot": Color(1.0, 0.62, 0.0),
			"scope_dot": Color(0.0, 0.78, 1.0),
		}
	return {
		"hit": Color(1.0, 0.3, 0.25),
		"head": Color(1.0, 0.85, 0.3),
		"kill": Color(1.0, 1.0, 1.0),
		"damage": Color(1.0, 0.16, 0.1),
		"damage_dark": Vector3(0.37, 0.018, 0.024),
		"damage_bright": Vector3(0.84, 0.063, 0.053),
		"hp_low": Color(1.0, 0.3, 0.25),
		"hp_mid": Color(1.0, 0.75, 0.3),
		"ammo_low": Color(1.0, 0.35, 0.3),
		"heat_cool": Color(1.0, 0.7, 0.3),
		"heat_hot": Color(1.0, 0.26, 0.26),
		"scope_dot": Color(0.9, 0.15, 0.1),
	}
