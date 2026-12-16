extends Node3D
## Тестовая сцена потока «Звук»: мини-двор из коробок, камера в центре, сценарий событий.
## godot --path . res://scenes/sound/test_sound.tscn -- --rec=/tmp/sound.wav --secs=30 [--shot=/tmp/x.png]
## --battle: двор и класс, пролёт, два рикошета, голос Ярика на фоне вертолёта и взрыва.
## Клавиши (в окне): 1 выстрел рядом, 2 далёкий, 3 очередь MG, 4 взрыв, 5 полиция с сиреной, 6 вертолёт,
## 7 паника толпы, 8 крик, 9 дождь вкл/выкл, 0 под козырёк/обратно.

var cam: Camera3D
var rec: AudioEffectRecord
var car: Node3D
var heli: Node3D
var _heli_t := -1.0
var _car_t := -1.0
var _quit := -1.0
var _rec_path := ""
var _t := 0.0
var _rain_on := true
var _log_peaks := false
var _peak := -100.0

func _ready() -> void:
	_env()
	_yard()
	cam = Camera3D.new(); cam.position = Vector3(0, 1.7, 6); add_child(cam); cam.current = true
	cam.look_at(Vector3(0, 3, -10))
	Sfx.set_rain(0.8); Sfx.set_wind(0.6)
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--rec="): _rec_path = a.substr(6)
		elif a.begins_with("--secs="): _quit = float(a.substr(7))
		elif a == "--peaks": _log_peaks = true
		elif a == "--norain": Sfx.set_rain(0.0)
		elif a.begins_with("--one="): var ex := Expression.new(); ex.parse(a.substr(6), ["S"]); get_tree().create_timer(1.0).timeout.connect(func(): ex.execute([Sfx], self))
		elif a == "--nowind": Sfx.set_wind(0.0)
		elif a.begins_with("--off="): var bf := a.substr(6).split(":"); AudioServer.set_bus_effect_enabled(AudioServer.get_bus_index(bf[0]), int(bf[1]), false)
		elif a == "--demo": _demo()
		elif a == "--battle": _battle()
	if _rec_path != "":
		rec = AudioEffectRecord.new()
		AudioServer.add_bus_effect(0, rec)
		rec.format = AudioStreamWAV.FORMAT_16_BITS
		rec.set_recording_active(true)

func _env() -> void:
	var we := WorldEnvironment.new(); var e := Environment.new()
	e.background_mode = Environment.BG_COLOR; e.background_color = Color(0.18, 0.2, 0.26)
	e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.ambient_light_color = Color(0.6, 0.62, 0.7)
	we.environment = e; add_child(we)
	var sun := DirectionalLight3D.new(); sun.rotation_degrees = Vector3(-50, 30, 0); add_child(sun)

func _box(name: String, pos: Vector3, size: Vector3, col: Color, surface := "") -> StaticBody3D:
	var b := StaticBody3D.new(); b.name = name; b.position = pos
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = size; cs.shape = sh; b.add_child(cs)
	var mi := MeshInstance3D.new(); var m := BoxMesh.new(); m.size = size; mi.mesh = m
	var mat := StandardMaterial3D.new(); mat.albedo_color = col; mi.material_override = mat; b.add_child(mi)
	if surface != "": b.set_meta("surface", surface)
	add_child(b); return b

func _yard() -> void:
	# двор-колодец 40×30 из пятиэтажек (15 м), асфальт, гаражи с жестью, дерево, лужа, козырёк подъезда
	_box("Ground", Vector3(0, -0.5, 0), Vector3(200, 1, 200), Color(0.3, 0.3, 0.32), "asphalt")
	_box("HouseN", Vector3(0, 7.5, -20), Vector3(44, 15, 10), Color(0.62, 0.6, 0.55))
	_box("HouseS", Vector3(0, 7.5, 20), Vector3(44, 15, 10), Color(0.6, 0.58, 0.56))
	_box("HouseW", Vector3(-25, 7.5, 0), Vector3(10, 15, 30), Color(0.58, 0.6, 0.6))
	_box("GarageRoof", Vector3(3.5, 2.2, 6), Vector3(3, 0.2, 4), Color(0.45, 0.5, 0.55), "metal")
	_box("TreeCrown", Vector3(-3.5, 4, 6.6), Vector3(3, 3, 3), Color(0.2, 0.45, 0.2), "leaves")
	_box("Puddle", Vector3(0.4, -0.02, 9.8), Vector3(2.5, 0.04, 2.5), Color(0.2, 0.25, 0.35), "water")
	_box("Canopy", Vector3(0, 3.0, 14.8), Vector3(3, 0.15, 2), Color(0.5, 0.5, 0.5), "metal")

## Миниатюра зоны School.room_at для сравнения без загрузки карты.
func room_at(pos: Vector3) -> String:
	return "Класс" if pos.x < -2.0 else ""

func _battle() -> void:
	add_to_group("school")
	var seq := [
		[1.0, func(): Sfx.shot(cam.position)],
		[3.0, func(): cam.position.x = -4.0],
		[3.2, func(): Sfx.shot(cam.position)],
		[4.4, func(): Sfx.whiz(cam.position + Vector3.RIGHT)],
		[5.0, func(): Sfx.impact(cam.position + Vector3(-4, 0, -3), "concrete")],
		[5.7, func(): Sfx.impact(cam.position + Vector3(4, 0, -3), "metal")],
		[6.3, func(): cam.position.x = 0.0; _start_heli()],
		[8.4, func(): _mg(34)],
		[9.0, func(): Sfx.voice("intro")],
		[10.0, func(): Sfx.explosion(cam.position + Vector3(0, 0, -4))],
		[13.2, func(): Sfx.shot(cam.position)],
	]
	_schedule(seq)

func _demo() -> void:
	# сценарий для записи: всё по очереди
	var seq := [
		[1.0, func(): Sfx.play("report", 0.0)],                      # своя винтовка (2D + хвост)
		[2.6, func(): Sfx.shot(Vector3(12, 1.5, -10), "police")],
		[3.4, func(): Sfx.shot(Vector3(12, 1.5, -10), "police")],
		[4.5, func(): Sfx.shot(Vector3(250, 2, -300), "swat")],     # далёкий
		[5.5, func(): _mg(14)],
		[8.0, func(): Sfx.explosion(Vector3(15, 1, -8), 1.0)],
		[12.0, func(): _start_car()],
		[13.0, func(): Sfx.crowd_panic(Vector3(-5, 0, -5), 10.0, 8.0)],
		[19.0, func(): _start_heli()],
		[25.0, func(): cam.position = Vector3(0, 1.7, 14.6)],         # под козырёк
		[28.0, func(): Sfx.whiz(cam.position + Vector3(1, 0, 0))],
	]
	_schedule(seq)

func _schedule(seq: Array) -> void:
	for e in seq:
		var at: float = e[0]
		get_tree().create_timer(at).timeout.connect(func(): print("[event] %.2f" % _t); e[1].call())

func _mg(n: int) -> void:
	for i in n:
		get_tree().create_timer(i * 0.1).timeout.connect(func():
			var s := Sfx.play("report", -7.0)
			if s: s.pitch_scale = randf_range(1.35, 1.5))

func _start_car() -> void:
	car = Node3D.new(); car.name = "UAZ"; add_child(car); car.position = Vector3(-60, 1, -4)
	Sfx.attach("siren", car, -2.0, Vector3(0, 1.8, 0))
	Sfx.vehicle(car, "van")
	_car_t = 0.0

func _start_heli() -> void:
	heli = Node3D.new(); heli.name = "Heli"; add_child(heli); heli.position = Vector3(-250, 45, -60)
	var h := Sfx.heli(heli, "gunship")
	get_tree().create_timer(2.5).timeout.connect(func(): h.set_fire(true))
	get_tree().create_timer(4.0).timeout.connect(func(): h.set_fire(false))
	_heli_t = 0.0

func _process(dt: float) -> void:
	_t += dt
	if _car_t >= 0.0 and is_instance_valid(car):
		_car_t += dt; car.position.x = -60 + 18.0 * _car_t
	if _heli_t >= 0.0 and is_instance_valid(heli):
		_heli_t += dt; heli.position.x = -250 + 70.0 * _heli_t
	if _log_peaks:
		var l := maxf(AudioServer.get_bus_peak_volume_left_db(0, 0), AudioServer.get_bus_peak_volume_right_db(0, 0))
		_peak = max(_peak, l)
		if int(_t * 2) != int((_t - dt) * 2): print("[peak] t=%.1f master=%.1f dB voices=%d" % [_t, l, Sfx.voice_count()])
	if _quit > 0.0 and _t >= _quit:
		_quit = -1.0
		if rec:
			rec.set_recording_active(false)
			var w := rec.get_recording()
			if w: w.save_to_wav(_rec_path); print("[rec] ", _rec_path, " ", w.get_length(), " s")
		print("[peak] max master ", _peak)
		# Дать аудиопотоку освободить петли погоды и вертолёта до выхода.
		for type in ["AudioStreamPlayer", "AudioStreamPlayer3D"]:
			for player in get_tree().root.find_children("*", type, true, false):
				player.stop()
		await get_tree().create_timer(0.15).timeout
		get_tree().quit()

func _unhandled_input(e: InputEvent) -> void:
	if not (e is InputEventKey and e.pressed): return
	match (e as InputEventKey).keycode:
		KEY_1: Sfx.shot(Vector3(8, 1.5, -6), "rifle")
		KEY_2: Sfx.shot(Vector3(200, 2, -260), "police")
		KEY_3: _mg(12)
		KEY_4: Sfx.explosion(Vector3(14, 1, -8), 1.0)
		KEY_5: _start_car()
		KEY_6: _start_heli()
		KEY_7: Sfx.crowd_panic(Vector3(-5, 0, -5), 10.0, 10.0)
		KEY_8: Sfx.scream_at(Vector3(randf_range(-10, 10), 1.6, -8))
		KEY_9: _rain_on = not _rain_on; Sfx.set_rain(0.8 if _rain_on else 0.0)
		KEY_0: cam.position = Vector3(0, 1.7, 14.6) if cam.position.z < 10 else Vector3(0, 1.7, 6)
