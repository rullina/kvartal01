extends Node
## Звуковой режиссёр «Квартала 01» (поток «Звук»). Замена scripts/sfx.gd с тем же API:
##   Sfx.play(name, db, loop), Sfx.play_at(name, pos, db), Sfx.voice(name), Sfx.get_stream(name), Sfx.streams
## плюс событийные вызовы по имени:
##   Sfx.shot(pos, kind)            выстрел с эхом по зоне ("rifle" | "mg" | "police" | "swat")
##   Sfx.explosion(pos, power)      взрыв: удар + саб + раскат по домам + осыпь; вблизи контузия
##   Sfx.impact(pos, surface)       попадание в поверхность ("metal" | "glass" | "stone" | "wood" | "flesh" | "water")
##   Sfx.whiz(pos)                  пуля пролетела у уха
##   Sfx.scream_at(pos)             крик (не больше MAX_SCREAMS сразу, без повторов подряд)
##   Sfx.crowd_panic(center, r, s)  паника толпы: фон + крики из разных точек на s секунд
##   Sfx.attach(name, node, db)     петля, прикреплённая к узлу (сирена, мотор), с Доплером и окклюзией
##   Sfx.vehicle(node, kind)        мотор машины, высота тона по скорости ("car" | "van")
##   Sfx.heli(node, kind)           винт + турбина вертолёта ("police" | "gunship"), см. heli_audio.gd
##   Sfx.set_rain(k), Sfx.set_wind(k)  сила дождя и ветра 0..1 (дождь звучит по поверхностям рядом с игроком)
##   Sfx.play_ui(name, db)          звук интерфейса без эффектов
## Шины собираются в коде при старте (см. buses.gd), default_bus_layout не нужен.

const Buses := preload("res://scripts/sound/buses.gd")
const Weather := preload("res://scripts/sound/weather.gd")
const HeliAudio := preload("res://scripts/sound/heli_audio.gd")
const Emitter := preload("res://scripts/sound/emitter.gd")
const HitCues := preload("res://scripts/sound/hit_cues.gd")

const DIRS := ["res://audio/sfx/", "res://audio/voice/", "res://audio/sound/"]
const SPEED_OF_SOUND := 343.0
const MAX_VOICES := 56
const MAX_SCREAMS := 4
const WORLD_MASK := 1
const RING_SECONDS := 2.5

## Профили звуков по имени: шина, размер «единицы» (громкость на расстоянии), макс. дальность,
## глушение верхов вдали, предел одновременных копий, разброс тона, хвост эха.
const PROFILES := {
	"report":  {"bus": "Guns", "unit": 34.0, "max": 1400.0, "filter": -18.0, "limit": 12, "pv": 0.04, "tail": true},
	"far":     {"bus": "FarShots", "unit": 60.0, "max": 1600.0, "filter": -12.0, "limit": 6, "pv": 0.06},
	"boom":    {"bus": "Booms", "unit": 70.0, "max": 2000.0, "filter": -14.0, "limit": 4, "pv": 0.05},
	"sub_boom":{"bus": "Booms", "unit": 90.0, "max": 2000.0, "filter": 0.0, "limit": 4, "pv": 0.03},
	"siren":   {"bus": "World", "unit": 26.0, "max": 900.0, "filter": -20.0, "limit": 6, "pv": 0.0},
	"car":     {"bus": "World", "unit": 9.0, "max": 300.0, "filter": -24.0, "limit": 8, "pv": 0.03},
	"van":     {"bus": "World", "unit": 11.0, "max": 350.0, "filter": -24.0, "limit": 8, "pv": 0.03},
	"brakes":  {"bus": "World", "unit": 14.0, "max": 300.0, "filter": -20.0, "limit": 4, "pv": 0.05},
	"glass":   {"bus": "World", "unit": 9.0, "max": 220.0, "filter": -26.0, "limit": 6, "pv": 0.08},
	"metal":   {"bus": "World", "unit": 8.0, "max": 200.0, "filter": -24.0, "limit": 6, "pv": 0.1},
	"fence":   {"bus": "World", "unit": 9.0, "max": 200.0, "filter": -24.0, "limit": 4, "pv": 0.06},
	"stone":   {"bus": "World", "unit": 4.0, "max": 120.0, "filter": -28.0, "limit": 6, "pv": 0.12},
	"hit":     {"bus": "World", "unit": 5.0, "max": 150.0, "filter": -26.0, "limit": 8, "pv": 0.08},
	"water":   {"bus": "World", "unit": 6.0, "max": 120.0, "filter": -24.0, "limit": 3, "pv": 0.05},
	"panic":   {"bus": "World", "unit": 22.0, "max": 500.0, "filter": -22.0, "limit": 2, "pv": 0.0},
	"scream":  {"bus": "World", "unit": 10.0, "max": 400.0, "filter": -22.0, "limit": MAX_SCREAMS, "pv": 0.07},
	"wings":   {"bus": "World", "unit": 4.0, "max": 80.0, "filter": -24.0, "limit": 2, "pv": 0.08},
	"door":    {"bus": "World", "unit": 4.0, "max": 90.0, "filter": -26.0, "limit": 6, "pv": 0.06},
	"boot":    {"bus": "World", "unit": 3.0, "max": 60.0, "filter": -24.0, "limit": 6, "pv": 0.06},
	"step":    {"bus": "World", "unit": 3.0, "max": 60.0, "filter": -24.0, "limit": 6, "pv": 0.05},
	"rung":    {"bus": "World", "unit": 3.0, "max": 60.0, "filter": -24.0, "limit": 6, "pv": 0.06},
	"land":    {"bus": "World", "unit": 4.0, "max": 80.0, "filter": -24.0, "limit": 4, "pv": 0.05},
	"whizz":   {"bus": "Guns", "unit": 2.5, "max": 8.0, "filter": 0.0, "limit": 3, "pv": 0.12},
	"ricochet":{"bus": "Guns", "unit": 8.0, "max": 65.0, "filter": -16.0, "limit": 4, "pv": 0.16},
	"crack":   {"bus": "Guns", "unit": 3.0, "max": 40.0, "filter": 0.0, "limit": 4, "pv": 0.1},
	"rotor":   {"bus": "Heli", "unit": 48.0, "max": 1600.0, "filter": -16.0, "limit": 4, "pv": 0.0},
	"turbine": {"bus": "Heli", "unit": 14.0, "max": 600.0, "filter": -36.0, "limit": 4, "pv": 0.0},
	"minigun": {"bus": "Guns", "unit": 40.0, "max": 1400.0, "filter": -16.0, "limit": 2, "pv": 0.0},
	"rain":    {"bus": "Ambience", "unit": 4.0, "max": 40.0, "filter": -12.0, "limit": 12, "pv": 0.0},
}
const DEFAULT_PROFILE := {"bus": "World", "unit": 8.0, "max": 300.0, "filter": -24.0, "limit": 8, "pv": 0.04}
## Звуки интерфейса и игрока «в голове» (2D, без мира).
const UI_SOUNDS := ["pickup", "slow"]
const LOOPS := ["rain", "wind", "water", "siren", "car", "van", "panic", "rotor_police", "rotor_gunship",
		"turbine_police", "turbine_gunship", "minigun", "tinnitus"]

const SHOT_KINDS := {
	"rifle":  {"db": 0.0, "pitch": 1.0, "tail_db": 0.0},
	"mg":     {"db": -5.0, "pitch": 1.42, "tail_db": -4.0},
	"police": {"db": -3.0, "pitch": 1.18, "tail_db": -3.0},
	"swat":   {"db": -2.0, "pitch": 1.1, "tail_db": -2.0},
	"pistol": {"db": -6.0, "pitch": 1.35, "tail_db": -6.0},
}

var streams := {}
var weather: Node
var listener_pos := Vector3.ZERO
var listener_basis := Basis()
var muffle := 0.0            # 0..1 контузия (только мир)
var _ring: AudioStreamPlayer
var _ring_left := 0.0
var _ring_strength := 0.0
var _active := {}            # профиль → Array[Node]
var _voices: Array[Node] = []
var _tracked: Array[AudioStreamPlayer3D] = []   # петли с окклюзией
var _occl_i := 0
var _tail_cache := {}        # ключ позиции → {t, hits: Array}
var _last_tail := -1.0
var _last_scream := -1
var _last_confirm := -1000
var _clock := 0.0
var _duck := 0.0             # приглушение мира под голос
var _talking: Array[AudioStreamPlayer] = []
var _panic: Dictionary = {}

func _ready() -> void:
	process_mode = Node.PROCESS_MODE_PAUSABLE
	Buses.build()
	for dir in DIRS:
		if not DirAccess.dir_exists_absolute(dir): continue
		for f in ResourceLoader.list_directory(dir):
			if f.ends_with(".mp3") or f.ends_with(".wav") or f.ends_with(".ogg"):
				streams[f.get_basename()] = load(dir + f)
	streams.merge(HitCues.build(), false)
	weather = Weather.new(); weather.name = "Weather"; add_child(weather)
	get_tree().node_added.connect(_on_node_added)
	print("[sfx] загружено звуков: ", streams.size(), ", шин: ", AudioServer.bus_count)
	_rec_hook()

## Отладка: запись мастера в WAV. godot ... -- --sfxrec=/tmp/a.wav --sfxsecs=20 (реальные секунды)
func _rec_hook() -> void:
	var path := ""; var secs := 20.0
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--sfxrec="): path = a.substr(9)
		elif a.begins_with("--sfxsecs="): secs = float(a.substr(10))
	if path == "": return
	var rec := AudioEffectRecord.new(); rec.format = AudioStreamWAV.FORMAT_16_BITS
	AudioServer.add_bus_effect(0, rec); rec.set_recording_active(true)
	await get_tree().create_timer(secs, true, false, true).timeout
	rec.set_recording_active(false)
	var w := rec.get_recording()
	if w: w.save_to_wav(path); print("[sfx] запись ", path, " ", w.get_length(), " с")
	get_tree().quit()

# ------------------------------------------------------------------ совместимый API
func get_stream(name: String) -> AudioStream:
	return streams.get(name)

## 2D-звук (у игрока в голове). Петли rain/wind включают погодную систему вместо плоской петли.
func play(name: String, volume_db := 0.0, loop := false) -> AudioStreamPlayer:
	if loop and name == "rain":
		set_rain(clamp(db_to_linear(volume_db + 6.0), 0.0, 1.0)); return weather.bed_rain
	if loop and name == "wind":
		set_wind(clamp(db_to_linear(volume_db + 14.0), 0.0, 1.0)); return weather.bed_wind
	var s := _stream(name, loop)
	if s == null: return null
	var prof := profile(name)
	if not loop and not _admit(name, prof): return null
	var p := AudioStreamPlayer.new()
	p.stream = s; p.volume_db = volume_db
	p.bus = "UI" if name in UI_SOUNDS else ("Near" if prof.bus == "World" else prof.bus)
	p.pitch_scale = _pitch(prof)
	add_child(p); p.play()
	_track(name, prof, p, loop)
	if prof.get("tail", false) and not loop:
		_shot_space(p, listener_pos, volume_db, p.pitch_scale)
	return p

func play_at(name: String, pos: Vector3, volume_db := 0.0) -> AudioStreamPlayer3D:
	var p := _spawn3d(name, pos, volume_db, false)
	if p and name == "report": _shot_space(p, pos, volume_db, p.pitch_scale)
	return p

func play_ui(name: String, volume_db := 0.0) -> AudioStreamPlayer:
	var s := _stream(name, false)
	if s == null: return null
	var p := AudioStreamPlayer.new(); p.stream = s; p.volume_db = volume_db; p.bus = "UI"
	add_child(p); p.play(); p.finished.connect(p.queue_free)
	return p

## Подтверждение попадания игрока: "hit" (тело), "head" (голова), "kill" (убит). Не слабее 40 мс друг от друга.
func hit_confirm(kind := "hit") -> void:
	var t := Time.get_ticks_msec()
	if t - _last_confirm < 40: return
	_last_confirm = t
	play_ui("hit_" + {"head": "head", "kill": "kill"}.get(kind, "tick"), -4.0)

## Урон игроку: низкий удар и шум, не похожий на попадание по врагу.
func hurt(amount := 10.0) -> void:
	play_ui("hurt_player", clampf(-8.0 + amount * 0.25, -8.0, 0.0))

func voice(name: String) -> AudioStreamPlayer:
	var s := _stream("yarik_" + name, false)
	if s == null: return null
	var p := AudioStreamPlayer.new(); p.stream = s; p.volume_db = 2.0; p.bus = "Voice"
	add_child(p); p.play()
	_talking.append(p)
	p.finished.connect(func(): _talking.erase(p); p.queue_free())
	return p

# ------------------------------------------------------------------ события
func shot(pos: Vector3, kind := "rifle", volume_db := 0.0) -> void:
	var k: Dictionary = SHOT_KINDS.get(kind, SHOT_KINDS.rifle)
	var d := pos.distance_to(listener_pos)
	if d > 180.0:
		# далеко — только глухой хлопок, приходит с задержкой звука
		_later(d / SPEED_OF_SOUND, func(): _spawn3d("far", pos, k.db + volume_db + 4.0, false, k.pitch * 0.8))
		return
	_later(d / SPEED_OF_SOUND, func():
		var p := _spawn3d("report", pos, k.db + volume_db, false, k.pitch)
		if p: _shot_space(p, pos, k.db + k.tail_db + volume_db, k.pitch))

func _shot_space(p: Node, src: Vector3, db: float, pitch: float) -> void:
	if p.bus != &"Guns": return  # за стеной остаётся ФНЧ
	var school := get_tree().get_first_node_in_group("school")
	if school and school.room_at(src) != "":
		p.bus = "RoomShots"
		# В исходном report уже есть длинный спад. Оставляем атаку и первые отражения.
		var fade := p.create_tween().set_ignore_time_scale(true)
		fade.tween_interval(0.14)
		# В точке камеры усиление 3D упирается в max_db даже при малом volume_db.
		fade.tween_property(p, "max_db" if p is AudioStreamPlayer3D else "volume_db", -60.0, 0.32)
		fade.tween_callback(p.queue_free)
	else:
		p.bus = "YardShots"
		_echo_tail(src, db, pitch)

func explosion(pos: Vector3, power := 1.0) -> void:
	var d := pos.distance_to(listener_pos)
	var delay := d / SPEED_OF_SOUND
	var pw: float = clamp(power, 0.3, 3.0)
	_later(delay, func():
		_spawn3d("boom", pos, 8.0 + 6.0 * log(pw) / log(10.0), false, randf_range(0.92, 1.02) / sqrt(pw))
		_spawn3d("sub_boom", pos, 9.0, false, randf_range(0.95, 1.05))
		_echo_tail(pos, 6.0, 0.7, "boom")
		# осыпь: стекло из окон, железо, камни
		for i in 3 + int(pw * 3.0):
			var off := Vector3(randf_range(-6, 6), randf_range(0, 4), randf_range(-6, 6)) * pw
			var nm: String = ["glass", "metal", "stone", "glass", "metal"][i % 5]
			_later(randf_range(0.25, 1.6), func(): _spawn3d(nm, pos + off, randf_range(-10.0, -3.0), false)))
	if d < 28.0 * pw:
		get_tree().create_timer(delay + 0.12, true, false, true).timeout.connect(
			func(): concussion(1.0 - d / (28.0 * pw)))

## Сценарный и пространственный взрывы могут совпасть. Один звон без наложения.
func concussion(k: float) -> void:
	if k < 0.05: return
	_ring_strength = maxf(muffle, clampf(k, 0.0, 1.0))
	_ring_left = RING_SECONDS
	if not is_instance_valid(_ring):
		_ring = play("tinnitus", -60.0, true)
		if _ring:
			_ring.bus = "UI"
			_ring.pitch_scale = 1.0
	_update_ring(0.0)

func _update_ring(dt: float) -> void:
	if _ring_left <= 0.0: return
	_ring_left = maxf(0.0, _ring_left - dt)
	muffle = _ring_strength * smoothstep(0.0, 2.0, _ring_left)
	if is_instance_valid(_ring):
		_ring.volume_db = linear_to_db(maxf(0.0001, muffle)) - 16.0 - 8.0 * _duck
		if _ring_left == 0.0:
			_ring.queue_free()
			_ring = null

func impact(pos: Vector3, surface := "stone", volume_db := 0.0) -> void:
	var nm := {"metal": "metal", "glass": "glass", "stone": "stone", "concrete": "stone", "brick": "stone",
		"wood": "fence", "fence": "fence", "flesh": "hit", "water": "water", "car": "metal"}.get(surface, "stone") as String
	var db := volume_db + (-4.0 if nm == "stone" else -2.0)
	if nm == "water": db -= 8.0
	_spawn3d(nm, pos, db, false)
	if pos.distance_to(listener_pos) < 65.0 and surface in ["metal", "car", "stone", "concrete", "brick", "wall"]:
		var clip := "ricochet_metal" if nm == "metal" else "ricochet_wall"
		var r := _spawn3d(clip, pos, db - 6.0, false)
		if r: r.max_db = -4.0

func whiz(pos: Vector3) -> void:
	if pos.distance_to(listener_pos) < 6.0:
		var crack := _spawn3d("crack", pos, -4.0, false)
		if crack: crack.max_db = -3.0
		var whistle := _spawn3d("whizz", pos, -3.0, false)
		if whistle: whistle.max_db = -3.0

func scream_at(pos: Vector3, volume_db := 0.0) -> AudioStreamPlayer3D:
	var i := randi() % 8
	if i == _last_scream: i = (i + 1 + randi() % 7) % 8
	_last_scream = i
	return _spawn3d("scream%d" % i, pos, volume_db, false)

## Паника толпы у center: петля panic + крики из точек вокруг (или у узлов группы civilian) на seconds секунд.
func crowd_panic(center: Vector3, radius := 12.0, seconds := 20.0) -> void:
	if _panic.is_empty() or not is_instance_valid(_panic.get("bed")):
		var bed := _spawn3d("panic", center, -2.0, true)
		_panic = {"bed": bed, "center": center, "radius": radius, "left": seconds, "next": 0.0}
	else:
		_panic.left = max(float(_panic.left), seconds); _panic.center = center; _panic.radius = radius

## Не переносим отдельные звуки прошлой попытки в новую. Петли погоды остаются.
func reset_scene() -> void:
	calm()
	for p in _voices:
		if is_instance_valid(p):
			p.stop()
			p.queue_free()
	_voices.clear()
	_active.clear()

func calm() -> void:
	if not _panic.is_empty() and is_instance_valid(_panic.get("bed")):
		_fade_out(_panic.bed, 2.0)
	_panic = {}

## Петля, прикреплённая к узлу (едет вместе с ним). Возвращает плеер; удаляется вместе с узлом.
func attach(name: String, node: Node3D, volume_db := 0.0, offset := Vector3.ZERO) -> AudioStreamPlayer3D:
	var p := _make3d(name, volume_db, true)
	if p == null: return null
	node.add_child(p); p.position = offset
	p.doppler_tracking = AudioStreamPlayer3D.DOPPLER_TRACKING_PHYSICS_STEP
	if p.is_inside_tree(): p.play(randf() * 0.5)
	else: p.autoplay = true   # узел ещё не в сцене (вертолёт настраивается до add_child)
	_tracked.append(p)
	p.tree_exiting.connect(func(): _tracked.erase(p))
	return p

func vehicle(node: Node3D, kind := "car") -> Node:
	var e := Emitter.new(); e.name = "EngineAudio"
	node.add_child(e)
	e.setup(kind, -2.0)
	return e

func heli(node: Node3D, kind := "police") -> Node:
	var h := HeliAudio.new(); h.name = "HeliAudio"
	node.add_child(h)
	h.setup(kind)
	return h

func set_rain(k: float) -> void: weather.set_rain(k)
func set_wind(k: float) -> void: weather.set_wind(k)

## Сколько сейчас играет голосов (для отладки/теста).
func voice_count() -> int: return _voices.size()

# ------------------------------------------------------------------ внутреннее
func profile(name: String) -> Dictionary:
	if PROFILES.has(name): return PROFILES[name]
	var base := name.rstrip("0123456789")
	if PROFILES.has(base): return PROFILES[base]
	var pre := name.get_slice("_", 0)
	if PROFILES.has(pre): return PROFILES[pre]
	return DEFAULT_PROFILE

func _key(name: String) -> String:
	if PROFILES.has(name): return name
	var base := name.rstrip("0123456789")
	if PROFILES.has(base): return base
	return name.get_slice("_", 0)

func _stream(name: String, loop: bool) -> AudioStream:
	var s: AudioStream = streams.get(name)
	if s == null:
		push_warning("[sfx] нет звука " + name)
		return null
	if loop or name in LOOPS:
		if loop:
			s = s.duplicate()
			if s is AudioStreamMP3 or s is AudioStreamOggVorbis: s.set("loop", true)
			elif s is AudioStreamWAV:
				var w := s as AudioStreamWAV
				w.loop_mode = AudioStreamWAV.LOOP_FORWARD; w.loop_begin = 0
				w.loop_end = int(w.get_length() * w.mix_rate)
	return s

func _pitch(prof: Dictionary) -> float:
	var p := 1.0 + randf_range(-1.0, 1.0) * float(prof.get("pv", 0.0))
	if Engine.time_scale < 0.9: p *= lerp(0.72, 1.0, Engine.time_scale)
	return p

func _admit(name: String, prof: Dictionary) -> bool:
	var key := _key(name)
	var arr: Array = _active.get(key, [])
	arr = arr.filter(func(n): return is_instance_valid(n) and n.is_inside_tree())
	_active[key] = arr
	if arr.size() >= int(prof.get("limit", 8)):
		# вытесняем самый старый
		var old: Node = arr.pop_front()
		if is_instance_valid(old): old.queue_free()
	_voices = _voices.filter(func(n): return is_instance_valid(n) and n.is_inside_tree())
	if _voices.size() >= MAX_VOICES:
		var o: Node = _voices.pop_front()
		if is_instance_valid(o): o.queue_free()
	return true

func _track(name: String, prof: Dictionary, p: Node, loop: bool) -> void:
	if loop: return
	var key := _key(name)
	var arr: Array = _active.get(key, [])
	arr.append(p); _active[key] = arr
	_voices.append(p)
	if p.has_signal("finished"): p.finished.connect(p.queue_free)

func _make3d(name: String, volume_db: float, loop: bool, pitch := 1.0) -> AudioStreamPlayer3D:
	var s := _stream(name, loop)
	if s == null: return null
	var prof := profile(name)
	if not loop and not _admit(name, prof): return null
	var p := AudioStreamPlayer3D.new()
	p.stream = s
	p.volume_db = volume_db
	p.bus = prof.bus
	p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
	p.unit_size = prof.unit
	p.max_distance = prof.max
	p.max_db = 6.0
	p.panning_strength = 1.0
	p.attenuation_filter_cutoff_hz = 4200.0
	p.attenuation_filter_db = prof.filter
	p.pitch_scale = _pitch(prof) * pitch
	_track(name, prof, p, loop)
	return p

func _spawn3d(name: String, pos: Vector3, volume_db: float, loop: bool, pitch := 1.0) -> AudioStreamPlayer3D:
	var p := _make3d(name, volume_db, loop, pitch)
	if p == null: return null
	var root := get_tree().current_scene if get_tree().current_scene else self
	root.add_child(p)
	p.global_position = pos
	# далёкий звук → шина Distant, за стеной → Occluded
	var d := pos.distance_to(listener_pos)
	if p.bus == "World" and d > 140.0: p.bus = "Distant"
	elif Buses.OCCLUDED.has(p.bus) and _occluded(pos):
		p.bus = Buses.OCCLUDED[p.bus]
	p.play()
	if loop:
		_tracked.append(p); p.tree_exiting.connect(func(): _tracked.erase(p))
	return p

func _occluded(pos: Vector3) -> bool:
	var w := _world()
	if w == null: return false
	var q := PhysicsRayQueryParameters3D.create(listener_pos, pos, WORLD_MASK)
	var r := w.direct_space_state.intersect_ray(q)
	return not r.is_empty() and (r.position as Vector3).distance_to(pos) > 1.5

func _world() -> World3D:
	var vp := get_viewport()
	return vp.find_world_3d() if vp else null

## Хвост эха: лучи от источника к стенам; каждое отражение — тихая копия с задержкой по длине пути.
func _echo_tail(src: Vector3, volume_db: float, pitch: float, tail_name := "far") -> void:
	if _clock - _last_tail < 0.09 and tail_name == "far": return
	_last_tail = _clock
	var hits := _reflections(src)
	var direct := src.distance_to(listener_pos)
	var n := 0
	for h in hits:
		var refl: Vector3 = h
		var path := src.distance_to(refl) + refl.distance_to(listener_pos)
		var delay: float = max(0.03, (path - direct) / SPEED_OF_SOUND)
		var db := volume_db - 21.0 - 20.0 * log(max(path, 8.0) / 8.0) / log(10.0) * 0.5
		_later(delay, func():
			var p := _spawn3d(tail_name, refl, db, false, pitch * randf_range(0.82, 0.95))
			if p:
				p.unit_size = 16.0
				if tail_name == "far": p.bus = "Tails")
		n += 1
		if n >= 2: break
	# общий раскат над кварталом
	_later(0.18 + randf() * 0.1, func():
		var p := _spawn3d("far", src + Vector3(0, 25, 0), volume_db - 24.0, false, pitch * 0.75)
		if p:
			p.unit_size = 30.0
			if tail_name == "boom": p.bus = "Booms")

func _reflections(src: Vector3) -> Array:
	var key := Vector3i((src / 2.0).round())
	var c: Dictionary = _tail_cache.get(key, {})
	if not c.is_empty() and _clock - float(c.t) < 2.0: return c.hits
	var hits: Array = []
	var w := _world()
	if w:
		var ss := w.direct_space_state
		for i in 10:
			var a := TAU * (i + randf() * 0.3) / 10.0
			var dir := Vector3(cos(a), randf_range(-0.05, 0.35), sin(a)).normalized()
			var q := PhysicsRayQueryParameters3D.create(src, src + dir * 160.0, WORLD_MASK)
			var r := ss.intersect_ray(q)
			if not r.is_empty() and (r.position as Vector3).distance_to(src) > 4.0:
				hits.append((r.position as Vector3) + (r.normal as Vector3) * 0.5)
	hits.sort_custom(func(a, b): return src.distance_to(a) < src.distance_to(b))
	_tail_cache[key] = {"t": _clock, "hits": hits}
	return hits

func _later(sec: float, f: Callable) -> void:
	if sec <= 0.005: f.call(); return
	get_tree().create_timer(sec, true, false, false).timeout.connect(f)

func _fade_out(p: Node, sec: float) -> void:
	if not is_instance_valid(p): return
	var tw := create_tween()
	tw.tween_property(p, "volume_db", -60.0, sec)
	tw.tween_callback(p.queue_free)

## Чужие плееры, созданные на Master, уводим в мир (3D) или Near (2D), чтобы у них было эхо двора.
func _on_node_added(n: Node) -> void:
	if n is AudioStreamPlayer3D and (n as AudioStreamPlayer3D).bus == &"Master":
		(n as AudioStreamPlayer3D).bus = "World"
	elif n is AudioStreamPlayer and (n as AudioStreamPlayer).bus == &"Master" and n.get_parent() != self:
		(n as AudioStreamPlayer).bus = "Near"

func _process(dt: float) -> void:
	_clock += dt
	var cam := get_viewport().get_camera_3d()
	if cam:
		listener_pos = cam.global_position; listener_basis = cam.global_basis
		if cam.doppler_tracking == Camera3D.DOPPLER_TRACKING_DISABLED:
			cam.doppler_tracking = Camera3D.DOPPLER_TRACKING_PHYSICS_STEP
	_update_occlusion()
	_update_panic(dt)
	# голос Ярика приглушает мир
	_talking = _talking.filter(func(p): return is_instance_valid(p) and p.playing)
	var talking := not _talking.is_empty()
	for y in get_tree().get_nodes_in_group("yarik_voice"):
		if y is AudioStreamPlayer3D and (y as AudioStreamPlayer3D).playing: talking = true
	# Пролог тоже использует Voice, но запускает собственный плеер.
	var voice := Buses.idx("Voice")
	talking = talking or maxf(AudioServer.get_bus_peak_volume_left_db(voice, 0),
		AudioServer.get_bus_peak_volume_right_db(voice, 0)) > -50.0
	var seconds := dt / maxf(Engine.time_scale, 0.001)
	_duck = move_toward(_duck, 1.0 if talking else 0.0, seconds * (32.0 if talking else 2.5))
	_update_ring(seconds)
	Buses.apply_mix(_duck, muffle)

func _update_occlusion() -> void:
	# по 3 петли за кадр: луч от слушателя; за стеной — шина Occluded (−7 дБ, ФНЧ 900 Гц)
	if _tracked.is_empty(): return
	for i in min(3, _tracked.size()):
		_occl_i = (_occl_i + 1) % _tracked.size()
		var p := _tracked[_occl_i]
		if not is_instance_valid(p) or not p.is_inside_tree(): continue
		var base: String = p.get_meta("base_bus", String(p.bus))
		if not p.has_meta("base_bus"): p.set_meta("base_bus", base)
		var occ := _occluded(p.global_position)
		var want: String = Buses.OCCLUDED.get(base, base) if occ else base
		if String(p.bus) != want: p.bus = want

func _update_panic(dt: float) -> void:
	if _panic.is_empty(): return
	_panic.left = float(_panic.left) - dt
	_panic.next = float(_panic.next) - dt
	var bed = _panic.get("bed")
	if float(_panic.left) <= 0.0:
		calm(); return
	if float(_panic.next) <= 0.0:
		var k: float = clamp(float(_panic.left) / 8.0, 0.25, 1.0)
		_panic.next = randf_range(0.35, 1.3) / k
		var pos: Vector3 = _panic.center
		var civ := get_tree().get_nodes_in_group("civilian").filter(func(c):
			return c is Node3D and (c as Node3D).global_position.distance_to(_panic.center) < float(_panic.radius) * 2.5 and c.get("alive") != false)
		if not civ.is_empty(): pos = (civ.pick_random() as Node3D).global_position + Vector3(0, 1.6, 0)
		else:
			var a := randf() * TAU; var r := randf() * float(_panic.radius)
			pos += Vector3(cos(a) * r, 1.6, sin(a) * r)
		scream_at(pos, randf_range(-6.0, 0.0))
