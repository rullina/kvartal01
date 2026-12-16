class_name Warmup
extends Node
## Прогрев (сборка 23): после построения мира один раз показываем видеокарте всё, что в игре появляется позже:
## районы и комнаты школы, людей, технику, вертолёты, взрывы, выстрелы, обломки. Первое появление каждого
## материала, частиц и модели заставляет драйвер собирать конвейеры (pipeline), это и давало просадки.
## Работает под экраном загрузки (loading.gd). Каждый пункт отмечается в user://warmup.cfg до и после выполнения:
## если игра вылетела посреди пункта, при следующем запуске он пропускается («bad»), остальные идут как обычно.
## Сброс: удалить user://warmup.cfg.

const FLAG := "user://warmup.cfg"
const VOID := Vector3(800.0, 60.0, 800.0)   # пустое место за картой: сюда выставляются образцы

var game: Node
var cam: Camera3D
var void_root: Node3D
var bad: Array = []
var total := 1
var done := 0
var on_progress: Callable = Callable()
var status: Callable = Callable()
var _items_log: Array = []

static func _load_cfg() -> ConfigFile:
	var cfg := ConfigFile.new()
	cfg.load(FLAG)
	return cfg

var strikes: Dictionary = {}

func _mark(cur: String) -> void:
	var cfg := ConfigFile.new()
	cfg.set_value("w", "current", cur)
	cfg.set_value("w", "bad", bad)
	cfg.set_value("w", "strikes", strikes)
	cfg.save(FLAG)

func _frames(n: int) -> void:
	for i in n: await get_tree().process_frame

static func pretty(n: String) -> String:
	if n.begins_with("view_roof"): return "крыши"
	if n.begins_with("view_marker"): return "района"
	if n.begins_with("view_room_"): return "помещений школы"
	if n.begins_with("effects"): return "оружия и выстрелов"
	if n.begins_with("people"): return "персонажей"
	if n.begins_with("vehicle"): return "техники"
	if n.begins_with("heli"): return "вертолётов"
	if n == "explosion": return "взрывов"
	if n == "school_debris": return "разрушений"
	if n == "yarik_gun": return "оружия Ярика"
	return "шейдеров и эффектов"

func _step() -> void:
	done += 1
	if on_progress.is_valid(): on_progress.call(float(done) / float(total))

## Выполнить пункт под защитой флага вылета.
func _item(name: String, fn: Callable) -> void:
	if bad.has(name):
		print("[warmup] skip (crashed before): ", name)
		_step()
		return
	if status.is_valid(): status.call(pretty(name))
	_mark(name)
	await fn.call()
	strikes.erase(name)
	_mark("")
	_items_log.append(name)
	_step()

func run(g: Node, progress: Callable, status_cb: Callable) -> void:
	game = g
	on_progress = progress; status = status_cb
	var cfg := _load_cfg()
	bad = cfg.get_value("w", "bad", []) as Array
	strikes = cfg.get_value("w", "strikes", {}) as Dictionary
	var cur := String(cfg.get_value("w", "current", ""))
	if cur != "" and not bad.has(cur):
		# пункт «виноват» после двух вылетов подряд (одиночное закрытие окна на загрузке не в счёт)
		strikes[cur] = int(strikes.get(cur, 0)) + 1
		print("[warmup] previous run died during: ", cur, " (strike ", strikes[cur], ")")
		if int(strikes[cur]) >= 2: bad.append(cur)
	var rooms: Array = game.school.rooms if game.school else []
	var markers := _district_markers()
	total = 13 + markers.size() + rooms.size()
	var was_muted := AudioServer.is_bus_mute(0)
	AudioServer.set_bus_mute(0, true)
	cam = Camera3D.new(); cam.fov = 70.0; cam.far = 1500.0; cam.near = 0.03
	game.add_child(cam); cam.current = true
	var snapshot := game.get_children()
	# 1) вид из окружения игрока и района: каждый материал карты хотя бы раз в кадре
	await _item("view_roof", _view_roof)
	for i in markers.size():
		var m: Node3D = markers[i]
		await _item("view_marker_%d" % i, func(): await _view_at(m.global_position + Vector3(0, 1.6, 0), m.global_basis))
	# 2) школа: центр каждой комнаты, четыре стороны
	for r in rooms:
		var rr: Dictionary = r
		await _item("view_room_" + String(rr.name), func(): await _view_room(rr))
	# 3) образцы за картой
	void_root = Node3D.new(); void_root.name = "WarmupVoid"
	game.add_child(void_root)
	_make_floor()
	await _item("effects_weapons", _fx_weapons)
	await _item("effects_bullets", _fx_bullets)
	await _item("people_idle", _fx_people)
	await _item("people_shoot", _fx_shoot)
	await _item("people_ragdoll", _fx_ragdoll)
	await _item("vehicle_uaz", func(): await _fx_vehicle("uaz"))
	await _item("vehicle_swat", func(): await _fx_vehicle("swat"))
	await _item("heli_police", func(): await _fx_heli("police"))
	await _item("heli_gunship", func(): await _fx_heli("gunship"))
	await _item("yarik_gun", _fx_yarik)
	await _item("explosion", _fx_explosion)
	await _item("school_debris", _fx_debris)
	# уборка
	void_root.queue_free()
	for c in game.get_children():
		if not snapshot.has(c) and c != cam and is_instance_valid(c): c.queue_free()
	Ballistics.clear()
	if game.school:
		for d in game.school.debris.duplicate():
			if is_instance_valid(d) and (d as Node3D).global_position.distance_to(VOID) < 80.0:
				game.school.debris.erase(d); d.queue_free()
	game.player.cam.current = true
	cam.queue_free()
	AudioServer.set_bus_mute(0, was_muted)
	await _frames(3)
	print("[warmup] done: ", _items_log.size(), " items, skipped ", bad.size())

func _district_markers() -> Array:
	var out: Array = []
	var mk = game.district.get_node_or_null("Markers")
	if mk == null: return out
	var all: Array = mk.find_children("*", "Marker3D", true, false)
	var seen := {}
	for m in all:
		var key := String(m.name).rstrip("0123456789")
		if seen.get(key, 0) >= 2: continue
		seen[key] = seen.get(key, 0) + 1
		out.append(m)
		if out.size() >= 14: break
	return out

func _look(pos: Vector3, to: Vector3) -> void:
	cam.global_position = pos
	var d := to - pos
	if d.length() < 0.01: return
	var up := Vector3.UP if absf(d.normalized().y) < 0.98 else Vector3.RIGHT
	cam.look_at(to, up)

func _view_roof() -> void:
	var p: Vector3 = game.player.global_position + Vector3(0, 1.6, 0)
	for i in 8:
		var a := TAU * float(i) / 8.0
		_look(p, p + Vector3(sin(a), -0.1 if i % 2 == 0 else 0.25, cos(a)) * 10.0)
		await _frames(2)

func _view_at(pos: Vector3, basis: Basis) -> void:
	for i in 2:
		var d := (basis * Basis(Vector3.UP, PI * i)) * Vector3.FORWARD
		_look(pos, pos + d * 8.0)
		await _frames(1)

func _view_room(r: Dictionary) -> void:
	var rect: Rect2 = r.rect
	var c := rect.get_center()
	var p := Vector3(c.x, float(r.y0) + 1.6, c.y)
	for i in 4:
		var a := TAU * float(i) / 4.0
		_look(p, p + Vector3(sin(a), -0.05, cos(a)) * 6.0)
		await _frames(1)

func _make_floor() -> void:
	var b := StaticBody3D.new(); b.collision_layer = 1; b.collision_mask = 0
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(80, 1, 80); cs.shape = sh
	b.add_child(cs)
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = Vector3(80, 1, 80); mi.mesh = bm
	b.add_child(mi)
	void_root.add_child(b)
	b.global_position = VOID + Vector3(0, -0.5, 0)

func _void_view(dist := 9.0) -> void:
	_look(VOID + Vector3(0, 2.2, -dist), VOID + Vector3(0, 1.0, 0))

func _fx_weapons() -> void:
	_void_view()
	var R := preload("res://scripts/weapons/rifle.gd")
	var M := preload("res://scripts/weapons/mg.gd")
	for W in [R, M]:
		var w = W.new()
		w.player = game.player
		cam.add_child(w)
		await _frames(2)
		w.flash(); await _frames(2)
		w.flash(); await _frames(1)
		w.queue_free()

func _fx_bullets() -> void:
	_void_view(14.0)
	for i in 6:
		Ballistics.fire(VOID + Vector3(randf_range(-2, 2), 1.5, -12.0), Vector3(randf_range(-6, 6), -9.0, 240.0), 0.0, 0.0, 0.0, "rifle", true)
	await _frames(14)

func _spawn_actor(kind: String, pos: Vector3) -> Node3D:
	var a := preload("res://scenes/actors/actor.tscn").instantiate()
	a.configure(kind)
	void_root.add_child(a)
	a.global_position = pos
	return a

func _fx_people() -> void:
	_void_view(8.0)
	var kinds := ["police", "swat", "civilian"]
	var list: Array = []
	for i in kinds.size():
		list.append(_spawn_actor(kinds[i], VOID + Vector3(-3.0 + i * 3.0, 0.05, 0)))
	await _frames(8)
	for a in list: a.queue_free()
	await _frames(1)

func _fx_shoot() -> void:
	_void_view(9.0)
	var dummy := Node3D.new(); void_root.add_child(dummy); dummy.global_position = VOID + Vector3(0, 1.3, 25)
	var list: Array = []
	for k in ["police", "swat"]:
		var a := _spawn_actor(k, VOID + Vector3(-1.5 if k == "police" else 1.5, 0.05, 0))
		list.append(a)
	await _frames(6)
	for a in list: a.shoot_at(dummy)
	await _frames(22)
	for a in list: a.queue_free()
	Ballistics.clear()

func _fx_ragdoll() -> void:
	_void_view(7.0)
	var a := _spawn_actor("civilian", VOID + Vector3(0, 0.05, 0))
	await _frames(6)
	a.apply_blast(a.global_position + Vector3(0.4, -0.3, -1.2), 0.45)
	await _frames(40)
	a.queue_free()

func _fx_vehicle(kind: String) -> void:
	_look(VOID + Vector3(6, 2.5, -10), VOID + Vector3(0, 1.0, 0))
	var v := Vehicle.new(); v.configure(kind)
	void_root.add_child(v)
	v.park(VOID + Vector3(0, 0.1, 0), 0.0)
	if v.has_method("set_siren"): v.set_siren(true)
	await _frames(10)
	v.queue_free()
	await _frames(1)

func _fx_heli(kind: String) -> void:
	_look(VOID + Vector3(10, 6, -16), VOID + Vector3(0, 6.0, 0))
	var h := Heli.new(); h.configure(kind)
	void_root.add_child(h)
	h.global_position = VOID + Vector3(0, 6.0, 0)
	h.manual_fire = true
	await _frames(8)
	for i in 4:
		h.fire_manual(VOID + Vector3(randf_range(-2, 2), 0.2, 20.0), 0.0)
		await _frames(1)
	await _frames(8)
	h.queue_free()
	Ballistics.clear()
	await _frames(1)

func _fx_yarik() -> void:
	var y: Node3D = game.yarik
	var c: Dictionary = game.yarik_combat
	if y == null or c.is_empty() or c.get("gun") == null: return
	_look(y.global_position + Vector3(1.6, 1.2, 2.4), y.global_position + Vector3(0, 0.6, 0))
	await _frames(3)
	var gun = c.gun
	for i in 3:
		gun.fire_at(y.global_position + Vector3(0, 40.0, 6.0), null)
		await _frames(4)
	if gun.has_method("lower"): gun.lower()
	await _frames(2)

func _fx_explosion() -> void:
	_look(VOID + Vector3(0, 3.5, -16), VOID + Vector3(0, 2.0, 0))
	Explosion.spawn(void_root, VOID + Vector3(0, 0.3, 0), 0.5)
	await _frames(40)

func _fx_debris() -> void:
	if game.school == null: return
	_void_view(8.0)
	for i in 6:
		game.school.spawn_debris(VOID + Vector3(randf_range(-1, 1), 2.0, randf_range(-1, 1)), Vector3(0.3, 0.2, 0.3), VOID, 6.0, false)
	if game.school.has_method("_dust"): game.school._dust(VOID + Vector3(0, 1.2, 0), 1.2)
	await _frames(25)
