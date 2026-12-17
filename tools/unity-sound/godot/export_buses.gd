extends SceneTree
## U-70: выгрузка архитектуры звука Godot в данные для Unity.
## Строит шины настоящим scripts/sound/buses.gd на настоящем AudioServer и пишет:
##   audio_buses.json  — шины по порядку: имя, посыл, громкость, эффекты (класс, включён ли, все параметры), карта окклюзии;
##   sfx_profiles.json — PROFILES, DEFAULT_PROFILE, SHOT_KINDS, UI_SOUNDS, LOOPS из scripts/sound/sound.gd;
##   sound_golden.json — эталоны для C#: apply_mix(duck, muffle) на сетке, профиль по имени (profile()).
##
##   godot --headless --path . -s res://tools/unity-sound/godot/export_buses.gd -- --out=/абсолютная/папка
##
## Слух и подгонка не входят: только числа и порядок.

const Buses := preload("res://scripts/sound/buses.gd")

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

func _r(v: float) -> float:
	return snappedf(v, 0.000001)

func _effect(e: AudioEffect, enabled: bool) -> Dictionary:
	var params := []
	for p in e.get_property_list():
		var usage: int = p["usage"]
		if not (usage & PROPERTY_USAGE_STORAGE) or not (usage & PROPERTY_USAGE_EDITOR): continue
		var n: String = p["name"]
		if n in ["resource_local_to_scene", "resource_name", "resource_path", "script"]: continue
		var v: Variant = e.get(n)
		var t := typeof(v)
		if t == TYPE_FLOAT: params.append({"name": n, "value": _r(v)})
		elif t == TYPE_INT: params.append({"name": n, "value": float(v)})
		elif t == TYPE_BOOL: params.append({"name": n, "value": 1.0 if v else 0.0})
	return {"type": e.get_class(), "enabled": enabled, "params": params}

func _buses() -> Array:
	var out := []
	for i in AudioServer.bus_count:
		var fx := []
		for j in AudioServer.get_bus_effect_count(i):
			fx.append(_effect(AudioServer.get_bus_effect(i, j), AudioServer.is_bus_effect_enabled(i, j)))
		out.append({"index": i, "name": String(AudioServer.get_bus_name(i)), "send": String(AudioServer.get_bus_send(i)),
			"volume_db": _r(AudioServer.get_bus_volume_db(i)), "effects": fx})
	return out

func _profile_json(d: Dictionary, name: String) -> Dictionary:
	var o := {"name": name}
	for k in d: o[k] = d[k] if not (d[k] is float) else _r(d[k])
	if not o.has("tail"): o["tail"] = false
	return o

func _write(path: String, data: Variant) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		push_error("не открыть для записи: " + path); quit(2); return
	f.store_string(JSON.stringify(data, "  ", true) + "\n")
	f.close()

func _run() -> void:
	var out := _arg("out", "")
	if out == "":
		push_error("нужен --out=<папка>"); quit(2); return
	DirAccess.make_dir_recursive_absolute(out)
	Buses.build()
	var occ := []
	for base in Buses.OCCLUDED: occ.append({"base": base, "bus": Buses.OCCLUDED[base]})
	_write(out.path_join("audio_buses.json"), {"bus_count": AudioServer.bus_count, "buses": _buses(), "occluded": occ})
	# профили звуков
	var snd = (load("res://scripts/sound/sound.gd") as GDScript).new()
	var c: Dictionary = snd.get_script().get_script_constant_map()
	var profiles := []
	for n in c["PROFILES"]: profiles.append(_profile_json(c["PROFILES"][n], n))
	var kinds := []
	for n in c["SHOT_KINDS"]: kinds.append({"name": n, "db": c["SHOT_KINDS"][n]["db"], "pitch": c["SHOT_KINDS"][n]["pitch"], "tail_db": c["SHOT_KINDS"][n]["tail_db"]})
	var consts := {}
	for n in ["SPEED_OF_SOUND", "MAX_VOICES", "MAX_SCREAMS", "WORLD_MASK", "RING_SECONDS"]: consts[n] = c[n]
	_write(out.path_join("sfx_profiles.json"), {"default": _profile_json(c["DEFAULT_PROFILE"], "default"), "profiles": profiles,
		"shot_kinds": kinds, "ui_sounds": c["UI_SOUNDS"], "loops": c["LOOPS"], "constants": consts})
	# эталоны: приглушение и контузия на сетке
	var mix := []
	var mi := Buses.idx("Mix")
	for duck in [0.0, 0.25, 0.5, 1.0]:
		for muffle in [0.0, 0.005, 0.01, 0.011, 0.2, 0.5, 1.0]:
			Buses.apply_mix(duck, muffle)
			var lp := AudioServer.get_bus_effect(mi, 0) as AudioEffectLowPassFilter
			mix.append({"duck": duck, "muffle": muffle, "volume_db": _r(AudioServer.get_bus_volume_db(mi)),
				"lowpass_enabled": AudioServer.is_bus_effect_enabled(mi, 0), "cutoff_hz": _r(lp.cutoff_hz)})
	# профиль по имени: настоящий Sound.profile() (обращается только к константам)
	var names := ["report", "report2", "report_far", "step", "step_3", "car", "car_idle", "metal7", "rotor_police", "turbine_gunship",
		"rain", "rain_loop", "scream3", "unknown", "x_report", "", "hit_head", "ricochet_wall", "whizz2", "boom_big"]
	var prof := []
	for n in names:
		var p: Dictionary = snd.profile(n)
		prof.append({"name": n, "bus": p["bus"], "unit": p["unit"], "max": p["max"], "filter": p["filter"], "limit": p["limit"], "pv": p["pv"], "tail": p.get("tail", false)})
	snd.free()
	_write(out.path_join("sound_golden.json"), {"mix": mix, "profile": prof})
	print("[sound_export] записано в ", out)
