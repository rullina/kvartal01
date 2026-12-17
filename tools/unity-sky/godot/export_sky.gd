extends SceneTree
## U-21: числовые эталоны неба и цикла суток из настоящих scripts/light/day_evening_cycle.gd и
## scripts/district/sky_cycle.gd (без правок): профиль sample(k), street_lamp_gain, а затем set_time(k)
## и чтение того, что скрипт выставил в Environment, DirectionalLight3D и параметры шейдера неба.
##
##   godot --headless --path . -s res://tools/unity-sky/godot/export_sky.gd -- --out=/абсолютный/путь/sky_golden.json
##
## Ту же таблицу воспроизводит Tests~/Sky (C#). Шейдеры, туман и свет в кадре в сверку не входят.

const KS := [0.0, 0.05, 0.11, 0.2, 0.35, 0.5, 0.55, 0.68, 0.8, 0.9, 0.95, 1.0]

var _ran := false

func _arg(name: String, def: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--" + name + "="): return a.substr(name.length() + 3)
	return def

func _process(_delta: float) -> bool:
	if _ran: return true
	_ran = true
	_run()
	return true

func _c(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]

func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]

func _plain(v: Variant) -> Variant:
	if v is Color: return _c(v)
	if v is Vector3: return _v(v)
	if v is Vector4: return [v.x, v.y, v.z, v.w]
	return v

func _sample_json(cycle: DayEveningCycle, k: float) -> Dictionary:
	var out := {}
	var st := cycle.sample(k)
	for key in st: out[key] = _plain(st[key])
	return out

func _lamp(flood: bool, energies: Array) -> Object:
	var s := GDScript.new()
	s.source_code = """extends Node
var flood := false
var powered := false
var lights: Array = []
var energies: Array = []
var bulbs: Array = []
func set_powered(p: bool) -> void: powered = p
func is_lit() -> bool: return powered
"""
	s.reload()
	var l = s.new()
	l.flood = flood
	l.energies = energies
	for e in energies:
		var o := OmniLight3D.new(); o.light_energy = e; l.lights.append(o)
	return l

func _state(sky: Node, lamps: Array) -> Dictionary:
	var env: Environment = sky.env
	var m: ShaderMaterial = sky.sky_mat
	var lamp_out := []
	for l in lamps:
		var en := []
		for o in l.lights: en.append(o.light_energy)
		lamp_out.append({"powered": l.powered, "energies": en})
	return {
		"k": sky.k, "time": sky.time, "rain_k": sky.rain_k,
		"light_color": _c(sky.key_light.light_color), "light_energy": sky.key_light.light_energy,
		"light_forward": _v(-sky.key_light.global_basis.z),
		"ambient_color": _c(env.ambient_light_color), "ambient_energy": env.ambient_light_energy,
		"fog_color": _c(env.fog_light_color), "fog_density": env.fog_density, "fog_sky_affect": env.fog_sky_affect,
		"vfog_density": env.volumetric_fog_density, "vfog_albedo": _c(env.volumetric_fog_albedo),
		"tonemap_mode": env.tonemap_mode, "tonemap_white": env.tonemap_white, "tonemap_exposure": env.tonemap_exposure,
		"contrast": env.adjustment_contrast, "saturation": env.adjustment_saturation,
		"dawn_s": _plain(m.get_shader_parameter("dawn_s")), "sun_dir": _plain(m.get_shader_parameter("sun_dir")),
		"moon_dir": _plain(m.get_shader_parameter("moon_dir")), "fog_tint": _plain(m.get_shader_parameter("fog_tint")),
		"sky_brightness": m.get_shader_parameter("brightness"), "hdri_mix": m.get_shader_parameter("hdri_mix"),
		"hdri_day_w": m.get_shader_parameter("hdri_day_w"), "hdri_energy": m.get_shader_parameter("hdri_energy"),
		"lamps": lamp_out,
	}

func _run_sky(look_edit: Dictionary, brightness: float) -> Dictionary:
	var sky = (load("res://scripts/district/sky_cycle.gd") as GDScript).new()
	root.add_child(sky)
	for key in look_edit: sky.look[key] = look_edit[key]
	sky.brightness = brightness
	var lamps := []
	for i in 12:
		lamps.append(_lamp(i >= 10, [4.0, 2.0] if i < 10 else [6.0]))
	sky.register_lamps(lamps)
	var thr := []
	for l in lamps: thr.append(sky._lamp_at[l])
	var rows := []
	for k in KS:
		sky.set_time(k)
		rows.append({"set_k": k, "state": _state(sky, lamps)})
	# ход времени: 6 минут по умолчанию; 100 шагов по 1 с
	sky.set_time(0.0)
	var stepping := []
	for i in 100:
		sky._process(1.0)
		if i in [0, 9, 49, 99]: stepping.append({"step": i + 1, "k": sky.k, "time": sky.time})
	sky.freeze = true
	sky._process(5.0)
	stepping.append({"frozen_k": sky.k})
	sky.freeze = false
	for i in 300: sky._process(1.0)
	stepping.append({"clamped_k": sky.k, "time": sky.time})
	var res := {"minutes": sky.minutes, "thresholds": thr, "rows": rows, "stepping": stepping, "hdri_ok": sky._hdri_ok}
	sky.queue_free()
	return res

func _run() -> void:
	var out := _arg("out", "")
	if out == "":
		push_error("нужен --out=<файл.json>"); quit(2); return
	var cycle := DayEveningCycle.new()
	var cyc_rows := []
	for k in KS + [-0.5, 1.5, 0.25, 0.4, 0.6]:
		cyc_rows.append({"k": k, "sample": _sample_json(cycle, k)})
	var gains := []
	for thr in [0.5, 0.6, 0.72, 0.9, 0.95]:
		for k in [0.0, 0.4, 0.5, 0.55, 0.6, 0.7, 0.72, 0.8, 0.95, 1.0]:
			gains.append({"thr": thr, "k": k, "gain": cycle.street_lamp_gain(k, thr)})
	var data := {
		"cycle": {"rows": cyc_rows, "gains": gains},
		"sky_default": _run_sky({}, 1.0),
		"sky_tweaked": _run_sky({"fog_mul": 1.5, "vfog": 0.002, "vfog_albedo_lift": 0.3, "fog_sky": 0.2, "contrast": 1.3, "saturation": 1.1,
			"ambient_mul": 0.8, "sun_mul": 1.3, "exposure_day": 1.1, "tonemap": 3, "white": 6.0}, 0.9),
	}
	var f := FileAccess.open(out, FileAccess.WRITE)
	if f == null:
		push_error("не открыть для записи: " + out); quit(2); return
	f.store_string(JSON.stringify(data, "", true) + "\n")
	f.close()
	print("[sky_golden] записано: ", out)
