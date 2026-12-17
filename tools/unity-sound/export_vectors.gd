extends Node
## Эталонные векторы звука для C#-порта (задачи U-71, U-72): прогон настоящих скриптов Godot с записью вызовов.
##   sh tools/unity-sound/export_vectors.sh [выходной.json]   (сцена нужна, чтобы автозагрузки вроде Sfx были известны скриптам)
## Числа пишутся с полной точностью; C#-тесты (unity/Kvartal.SoundDsp.Tests) повторяют входы и сверяют выходы.

const Rec := preload("res://tools/unity-sound/rec_audio.gd")
const HeliAudio := preload("res://scripts/sound/heli_audio.gd")
const Weather := preload("res://scripts/sound/weather.gd")
const Footsteps := preload("res://scripts/sound/footsteps.gd")
const HitCues := preload("res://scripts/sound/hit_cues.gd")

class Wheel:
	var touching := true
	var surface := 0
	var load_n := 3000.0
	var slip_angle := 0.0
	var slip := 0.0
	var slip_ratio := 0.0
	var hub := Vector3.ZERO
	var travel := 0.0

class Car:
	var wheels: Array = []
	var mass := 1200.0
	var linear_velocity := Vector3.ZERO
	var global_basis := Basis.IDENTITY
	var hand := false
	var brake := 0.0
	var contacts := true
	var gear := 0
	var rpm := 850.0
	var gas := 0.0
	var shift := 0.0

class FakeSfx extends Node:
	var listener_pos := Vector3.ZERO

func _v(v: Vector3) -> Array: return [v.x, v.y, v.z]

func _ready() -> void:
	var out_path := "res://tools/unity-sound/vectors.json"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--dest="): out_path = a.substr(7)
	var doc := {
		"schema": 1, "godot": Engine.get_version_info().string,
		"note": "Сгенерировано tools/unity-sound/export_vectors.gd; вручную не править.",
		"engine": _engine(), "brakes": _brakes(), "road": _road(), "route": _route(), "arrival": _arrival(),
		"contact": _contact(), "mechanics": _mechanics(), "drive": _drive(), "heli": _heli(),
		"weather": _weather(), "footsteps": _footsteps(), "hit_cues": _hit_cues(), "rng": _rng(),
	}
	var f := FileAccess.open(out_path, FileAccess.WRITE)
	if f == null:
		printerr("[sound_vectors] не открыть ", out_path)
		get_tree().quit(1)
		return
	f.store_string(JSON.stringify(doc, "", true, true))
	f.close()
	print("[sound_vectors] OK → ", out_path)
	get_tree().quit()

func _rec(kind: String) -> Node:
	var r = Rec.new()
	r.kind = kind
	r.contact.allow_local = false
	return r

# --- движок: развёртка оборотов, педаль, переключение, отсечка ---
func _engine() -> Array:
	var runs := []
	for kind in ["niva", "uaz", "swat"]:
		var r = _rec(kind)
		var steps := []
		var dt := 1.0 / 60.0
		for i in 360:
			var target := 850.0 + minf(i, 300) * 17.5    # к 5-й секунде 6100 об/мин
			if i > 300: target = 6100.0 - (i - 300) * 60.0
			var gas := 1.0 if (i / 60) % 2 == 0 else 0.0
			var shift := 0.2 if i % 97 < 6 else 0.0
			var gain := 1.0 if i > 12 else 0.5
			r.engine.mix(r, dt, target, gas, shift, gain)
			steps.append({"dt": dt, "target": target, "gas": gas, "shift": shift, "gain": gain,
				"rpm": r.engine.rpm, "load": r.engine.load_factor, "cut_time": r.engine.cut_time, "calls": r.take()})
		runs.append({"kind": kind, "steps": steps})
	return runs

func _brakes() -> Array:
	var r = _rec("niva")
	var steps := []
	for i in 240:
		var speed := 30.0 * (1.0 - i / 240.0)
		var pressure := 1.0 if i > 30 else 0.0
		var side := 0.8 if (i > 60 and i < 150) else 0.0
		var lock := 0.9 if (i > 100 and i < 180) else 0.0
		r.brakes.mix(r, 1.0 / 60.0, speed, pressure, side, lock)
		steps.append({"dt": 1.0 / 60.0, "speed": speed, "pressure": pressure, "side": side, "lock": lock,
			"pads": r.brakes.pads, "corner": r.brakes.corner, "skid": r.brakes.skid, "calls": r.take()})
	return steps

func _road() -> Array:
	var r = _rec("niva")
	var steps := []
	for i in 240:
		var speed := 0.5 + i * 0.12
		var w := Vector4(0.6, 0.2, 0.1, 0.1) if i < 120 else Vector4(0.25, 0.25, 0.25, 0.25)
		r.road.mix(r, 1.0 / 60.0, speed, w)
		steps.append({"dt": 1.0 / 60.0, "speed": speed, "weights": [w.x, w.y, w.z, w.w],
			"gain": [r.road.gain.x, r.road.gain.y, r.road.gain.z, r.road.gain.w], "calls": r.take()})
	return steps

func _route() -> Array:
	var runs := []
	for kind in ["niva", "swat"]:
		var r = _rec(kind)
		r.running = true
		var steps := []
		for i in 300:
			var speed := 22.0 * sin(i / 300.0 * PI) + 2.0 * sin(i * 0.31)
			speed = maxf(speed, 0.0)
			var level := -1.0 if i < 200 else 0.5
			var gain := 1.0 if i < 250 else 0.4
			r.route(speed, 1.0 / 60.0, level, gain)
			steps.append({"dt": 1.0 / 60.0, "speed": speed, "level": level, "gain": gain, "calls": r.take()})
		runs.append({"kind": kind, "steps": steps})
	return runs

func _arrival() -> Array:
	var r = _rec("niva")
	r.running = true
	var steps := []
	for i in 121:
		var u := i / 120.0
		var pressure := 0.7 * smoothstep(0.5, 0.9, u)
		r.arrival(u, 1.0 / 60.0, pressure)
		steps.append({"dt": 1.0 / 60.0, "u": u, "pressure": pressure, "calls": r.take()})
	return steps

# --- контакт: пороги громкости, выбор записи, стекло, скольжение ---
func _contact() -> Dictionary:
	var db := []
	for dv in [0.0, 0.12, 0.5, 1.09, 1.1, 2.0, 3.64, 3.65, 6.0, 10.0, 14.0]:
		var r = _rec("niva")
		db.append([dv, r.contact.impact_db(dv)])
	var hits := []
	var cases := [
		[Vector3(0.7, 0.8, -0.5), Vector3(1, 0, 0), 0.05, 0.0, false],
		[Vector3(0.7, 0.8, -0.5), Vector3(1, 0, 0), 0.4, 3.0, false],
		[Vector3(0.7, 0.8, -0.5), Vector3(1, 0, 0), 2.0, 0.0, false],
		[Vector3(0.0, 0.5, -1.2), Vector3(0, 0, -1), 4.5, 0.0, false],
		[Vector3(0.0, 0.5, -1.2), Vector3(0, 0, -1), 4.5, 0.0, true],
		[Vector3(0.7, 0.8, -0.5), Vector3(1, 0, 0), 6.0, 0.0, false],
		[Vector3(0.7, 0.8, -0.5), Vector3(1, 0, 0), 6.0, 0.0, false],
		[Vector3(-0.7, 0.8, 0.5), Vector3(-1, 0, 0), 7.0, 2.0, false],
		[Vector3(0.1, 0.6, 1.8), Vector3(0, 0, 1), 8.0, 0.0, false],
		[Vector3(0.1, 0.6, -1.8), Vector3(0, 0, -1), 8.0, 0.0, false],
		[Vector3(0.0, 1.2, 0.0), Vector3(0, 1, 0), 9.0, 0.0, false],
	]
	var r = _rec("niva")      # одна машина: стекло разбивается один раз на сторону
	for c in cases:
		r.contact.hit(r, c[0], c[1], c[2], c[3], c[4])
		hits.append({"at": _v(c[0]), "normal": _v(c[1]), "dv": c[2], "slide": c[3], "inside": c[4],
			"hold": r.contact.hold, "speed": r.contact.speed, "broken": r.contact.broken, "variant": r.contact.variant,
			"calls": r.take()})
	var upd := []
	var r2 = _rec("niva")
	r2.contact.hit(r2, Vector3(0.7, 0.8, 0.0), Vector3(1, 0, 0), 0.5, 8.0, false)
	r2.take()
	for i in 90:
		r2.contact.update(r2, 1.0 / 60.0)
		upd.append({"dt": 1.0 / 60.0, "gain": r2.contact.gain, "hold": r2.contact.hold, "calls": r2.take()})
	return {"impact_db": db, "hits": hits, "update": upd}

func _mechanics() -> Array:
	var r = _rec("niva")
	var steps := []
	var gears := [0, 1, 1, 2, 2, 3, 2, 1, -1, -1, 0, 1]
	for i in gears.size():
		var gain: float = r.mechanics.drive(r, gears[i], 0.1)
		steps.append({"gear": gears[i], "dt": 0.1, "gain": gain, "state_gear": r.mechanics.gear, "calls": r.take()})
	# запуск стартёра: crank = 1.68, затухает за dt
	r.mechanics.crank = 1.68
	var cr := []
	for i in 40:
		var g: float = r.mechanics.drive(r, 1, 1.0 / 20.0)
		cr.append({"dt": 1.0 / 20.0, "gain": g, "crank": r.mechanics.crank})
	return [steps, cr]

func _drive() -> Array:
	var r = _rec("niva")
	r.running = true
	var car := Car.new()
	for i in 4:
		var w := Wheel.new()
		w.hub = Vector3(0.65 if i % 2 == 0 else -0.65, 0.0, -1.1 if i < 2 else 1.1)
		car.wheels.append(w)
	var steps := []
	for i in 300:
		var t := i / 300.0
		car.gear = 1 + int(t * 3)
		car.rpm = 900.0 + 4200.0 * t
		car.gas = 1.0 if t < 0.6 else 0.0
		car.shift = 0.25 if i % 80 < 4 else 0.0
		car.hand = i > 250
		car.brake = 0.8 if t > 0.6 else 0.0
		car.linear_velocity = Vector3(0, 0, -24.0 * t)
		for j in 4:
			var w: Wheel = car.wheels[j]
			w.surface = 2 if (j % 2 == 1 and i > 100 and i < 180) else 0
			w.touching = not (i > 200 and i < 210 and j == 0)
			w.load_n = 3000.0 + 800.0 * sin(i * 0.1 + j)
			w.slip_angle = 0.35 * sin(i * 0.05) if t > 0.4 else 0.0
			w.slip = 0.6 * absf(sin(i * 0.04)) if t > 0.4 else 0.0
			w.slip_ratio = 0.8 if (t > 0.65 and t < 0.8) else 0.0
			w.travel = 0.03 * (1.0 + sin(i * 0.9 + j * 1.7)) if i % 3 == 0 else w.travel
		var inside := i > 150
		r.drive(car, inside, 1.0 / 60.0)
		steps.append({"dt": 1.0 / 60.0, "inside": inside, "gear": car.gear, "rpm": car.rpm, "gas": car.gas, "shift": car.shift,
			"hand": car.hand, "brake": car.brake, "speed": car.linear_velocity.slide(car.global_basis.y).length(),
			"wheels": car.wheels.map(func(w): return [w.touching, w.surface, w.load_n, w.slip_angle, w.slip, w.slip_ratio, w.hub.x, w.hub.y, w.hub.z, w.travel]),
			"mass": car.mass, "cabin": r._cabin, "calls": r.take()})
	return steps

# --- вертолёт ---
func _heli() -> Array:
	var runs := []
	for kind in ["police", "gunship"]:
		var h = HeliAudio.new()
		h.kind = kind
		h.rotor = AudioStreamPlayer3D.new()
		h.turbine = AudioStreamPlayer3D.new()
		var steps := []
		for i in 600:
			h.rpm = 1.0 if i < 200 else (0.0 if i < 400 else 1.15)
			h.damage = 0.0 if i < 100 else clampf((i - 100) / 400.0, 0.0, 1.0)
			h._process(1.0 / 60.0)
			steps.append({"dt": 1.0 / 60.0, "rpm": h.rpm, "damage": h.damage, "rotor_pitch": h.rotor.pitch_scale,
				"rotor_db": h.rotor.volume_db, "turbine_pitch": h.turbine.pitch_scale, "turbine_db": h.turbine.volume_db})
		runs.append({"kind": kind, "steps": steps})
		h.rotor.free()
		h.turbine.free()
		h.free()
	return runs

# --- погода: таблицы, имя поверхности, громкости ---
func _weather() -> Dictionary:
	var names := ["Roof_01", "крыша_гаража", "garage", "Niva", "uaz_1", "metal_fence", "Tree_3", "дерево", "bush", "leaf_a",
		"Grass_patch", "газон", "поле", "puddle", "Water", "лужа", "Road", "Wall", "building"]
	var surf := []
	for n in names:
		var node := Node.new()
		node.name = n
		surf.append([n, Weather.surface_of(node)])
		node.free()
	# метка и группа
	var meta_node := Node.new(); meta_node.name = "x"; meta_node.set_meta("surface", "water")
	surf.append(["meta:water", Weather.surface_of(meta_node)])
	meta_node.free()
	# родитель: имя берётся с узла выше (до 3 уровней)
	var p := Node.new(); p.name = "Roof"
	var c := Node.new(); c.name = "child"; p.add_child(c)
	surf.append(["parent:Roof/child", Weather.surface_of(c)])
	p.free()
	# громкости: прогон _process без лучей
	var sfx := FakeSfx.new()
	var w = Weather.new()
	sfx.add_child(w)
	w.bed_rain = AudioStreamPlayer.new(); w.bed_wind = AudioStreamPlayer.new()
	w._puddle = AudioStreamPlayer3D.new()
	for i in 4:
		w.spots.append(AudioStreamPlayer3D.new())
		w._spot_surf.append(["asphalt", "metal", "water", "leaves"][i])
	for pl in [w.bed_rain, w.bed_wind, w._puddle] + w.spots: pl.volume_db = -80.0
	w.rain = 0.8
	w.wind = 0.6
	w._scan = 1.0e9            # лучи не нужны
	seed(1724)
	var steps := []
	for i in 300:
		w._covered = i > 150
		sfx.listener_pos = Vector3(0, 2.0 + 0.04 * i, 0)
		w._process(1.0 / 60.0)
		steps.append({"dt": 1.0 / 60.0, "covered": w._covered, "listener_y": sfx.listener_pos.y,
			"rain_db": w.bed_rain.volume_db, "rain_pitch": w.bed_rain.pitch_scale, "rain_bus": String(w.bed_rain.bus),
			"spots_db": w.spots.map(func(s): return s.volume_db), "spots_pitch": w.spots.map(func(s): return s.pitch_scale),
			"puddle_db": w._puddle.volume_db, "wind_db": w.bed_wind.volume_db, "wind_pitch": w.bed_wind.pitch_scale,
			"gust": w._gust, "gust_target": w._gust_target})
	w.free(); sfx.free()
	return {"surf_db": Weather.SURF_DB, "surf_pitch": Weather.SURF_PITCH, "surface_of": surf, "steps": steps}

func _footsteps() -> Dictionary:
	var kinds := {}
	for s in ["asphalt", "metal", "leaves", "grass", "water", "roof", "concrete", "x"]:
		kinds[s] = Footsteps.kind_of(s)
	var vols := []
	for run in [false, true]:
		for crouch in [0.0, 0.5, 1.0, 2.0]:
			for prone in [0.0, 0.5, 1.0]:
				vols.append([run, crouch, prone, Footsteps.volume_db(run, crouch, prone)])
	seed(4242)
	var clips := []
	for k in ["tile", "grass", "metal", "water", "grass", "grass", "tile"]:
		for i in 6: clips.append([k, Footsteps.clip(k)])
	return {"kind_of": kinds, "volume_db": vols, "clips_seed": 4242, "clips": clips}

func _hit_cues() -> Dictionary:
	var res := {}
	var all := HitCues.build()
	for k in all:
		var w: AudioStreamWAV = all[k]
		res[k] = {"mix_rate": w.mix_rate, "stereo": w.stereo, "format": w.format, "data_b64": Marshalls.raw_to_base64(w.data)}
	return res

func _rng() -> Dictionary:
	var r := RandomNumberGenerator.new()
	r.seed = 7
	var a := []
	for i in 16: a.append(r.randf_range(-1.0, 1.0))
	var b := []
	var r2 := RandomNumberGenerator.new(); r2.seed = 1724
	for i in 8: b.append(r2.randf())
	var c := []
	var r3 := RandomNumberGenerator.new(); r3.seed = 4242
	for i in 8: c.append(r3.randi())
	seed(99)
	var g := []
	for i in 6: g.append(randf_range(0.08, 0.3))
	return {"seed7_range": a, "seed1724_randf": b, "seed4242_randi": c, "global_seed99_range": g}
