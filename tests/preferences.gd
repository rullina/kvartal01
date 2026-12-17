extends Node
## Быстрая проверка без построения квартала и записи в основной слот игрока.
const FILE := "user://test-preferences.cfg"
var failures := 0

func check(ok: bool, label: String) -> void:
	if not ok:
		failures += 1
		print("[check] FAIL ", label)

func _ready() -> void:
	Settings.reset_keys()
	Settings.fov = 107
	Settings.sensitivity = 1.35
	Settings.invert_y = true
	Settings.subtitles = false
	Settings.quality = 1
	Settings.fps_floor = 55
	Settings.colorblind = true
	Settings.crosshair = 1
	Settings.set_volume("Voice", 35)
	check(Settings.bind_key(KEY_E, KEY_F), "use on F")
	check(Settings.bind_key(KEY_W, KEY_S), "swap W and S")
	check(not Settings.bind_key(KEY_D, KEY_ESCAPE), "Esc reserved")
	check(Settings.save(FILE) == OK, "write settings")
	Settings.reset_keys()
	Settings.fov = 94
	Settings.load_settings(FILE)
	check(Settings.keys[KEY_E] == KEY_F and Settings.keys[KEY_S] == KEY_W, "physical keys restored")
	var ev := InputEventKey.new()
	ev.physical_keycode = KEY_E
	check(Settings.code(ev) == 0, "old binding released")
	ev.physical_keycode = KEY_F
	check(Settings.code(ev) == KEY_E, "new binding delivered")
	check(Settings.invert_y and Settings.mouse_factor().is_equal_approx(Vector2(1.35, -1.35)), "mouse")
	check(Settings.quality == 1 and not Settings.subtitles and Settings.volumes.Voice == 35, "presentation")
	check(Settings.fps_floor == 55 and Settings.colorblind and Settings.crosshair == 1, "audit settings persisted")
	var cb_pal := Settings.feedback_palette()
	Settings.colorblind = false
	var def_pal := Settings.feedback_palette()
	check(cb_pal.hit != def_pal.hit and cb_pal.damage != def_pal.damage, "colorblind palette differs")
	for ratio in [4.0 / 3.0, 16.0 / 9.0, 21.0 / 9.0]:
		var v := Settings.vertical_fov(ratio)
		check(is_equal_approx(rad_to_deg(2.0 * atan(tan(deg_to_rad(v / 2.0)) * ratio)), 107.0), "horizontal FOV")
	var cfg := ConfigFile.new()
	cfg.set_value("view", "fov", 500)
	cfg.set_value("view", "fps_floor", 999)
	cfg.set_value("view", "crosshair", 9)
	cfg.set_value("view", "sensitivity", "bad")
	cfg.set_value("keys", str(KEY_E), KEY_ESCAPE)
	cfg.save(FILE)
	Settings.load_settings(FILE)
	check(Settings.fov == 110 and Settings.sensitivity == 1.0 and Settings.keys[KEY_E] == KEY_E, "invalid values")
	check(Settings.fps_floor == 60 and Settings.crosshair == 2, "clamped fps_floor and crosshair")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(FILE))
	print("[preferences] failures=", failures)
	get_tree().quit(failures)
