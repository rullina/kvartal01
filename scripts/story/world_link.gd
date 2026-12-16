extends Node
## Связка сценария с потоками «Люди» и «Техника» по маркерам карты.
## crowd_manager.panic(), police_manager.start_wave(n), heli_manager.spawn(kind).
## Волна 1: два УАЗа ППС едут от PoliceEntry к PoliceStop1..4, высаживают по 2 человека.
## Волна 2: ещё УАЗ (2 ППС) и два броневика SWAT (по 2 SWAT) от SwatEntry к SwatStop1..4.

const Crowd := preload("res://scripts/actors/crowd.gd")
const PoliceAI := preload("res://scripts/actors/police_ai.gd")

var map: Node
var crowd: Node3D
var police: Node3D
var wave_actors := {1: [], 2: []}
var vehicles: Array = []

func setup(map_root: Node, crowd_count := 24, runners := 12) -> void:
	map = map_root
	add_to_group("crowd_manager"); add_to_group("police_manager"); add_to_group("heli_manager")
	crowd = Crowd.new(); crowd.name = "Crowd"; add_child(crowd)
	crowd.setup(map, crowd_count, runners)
	police = PoliceAI.new(); police.name = "Police"; add_child(police)
	police.setup(map)
	# менеджеры потока «Люди» сами встают в группы сценария; волны здесь ведёт эта связка (с машинами)
	crowd.remove_from_group("crowd_manager"); police.remove_from_group("police_manager")
	if map.has_signal("breach_opened"): map.breach_opened.connect(func(): crowd.open_breach())

func panic() -> void:
	var p := get_tree().get_first_node_in_group("player") as Node3D
	if crowd and p: crowd.start_panic(p.global_position)

func open_breach() -> void:
	if map.has_method("open_breach"): map.open_breach()
	elif crowd: crowd.open_breach()

func _pt(n: String) -> Vector3:
	var m := map.find_child(n, true, false) as Node3D
	return m.global_position if m else Vector3.ZERO

func _path(entry: String, stop: Vector3, approach_len := 60.0) -> PackedVector3Array:
	var e := _pt(entry)
	var dir := (e - stop); dir.y = 0; dir = dir.normalized()
	return PackedVector3Array([e + dir * approach_len, e, e.lerp(stop, 0.6), stop])

func _route(name: String) -> PackedVector3Array:
	var r := map.find_child(name, true, false)
	var out := PackedVector3Array()
	if r:
		for c in r.get_children():
			if c is Node3D: out.append((c as Node3D).global_position)
	return out

func _send(kind: String, actor_kind: String, entry: String, stop: Vector3, idx: int, wave: int, delay: float, route := "") -> void:
	await get_tree().create_timer(delay, false).timeout
	var v := Vehicle.new(); v.configure(kind, idx); add_child(v)
	vehicles.append(v)
	var path := _route(route) if route != "" else PackedVector3Array()
	if path.size() < 2: path = _path(entry, stop)
	else: stop = path[path.size() - 1]
	v.global_position = path[0]
	v.drive_path(path)
	if v.has_method("set_siren"): v.set_siren(true)
	await v.arrived
	if v.is_exploded: return
	var pts: Array = v.unload_points()
	var use := pts.slice(0, 2)
	var stops := []
	for p in use: stops.append(stop + (p - v.global_position) * 3.0)
	wave_actors[wave] += police.deploy(actor_kind, use, stops)

func start_wave(n: int) -> void:
	var has_routes := map.find_child("PoliceRoute1", true, false) != null
	if not has_routes: open_breach()   # на тестовом полигоне забора нет
	if n == 1:
		_send("uaz", "police", "PoliceEntry", _pt("PoliceStop1"), 0, 1, 0.0, "PoliceRoute1")
		_send("uaz", "police", "PoliceEntry", _pt("PoliceStop2"), 1, 1, 2.2, "PoliceRoute2")
	else:
		_send("uaz", "police", "PoliceEntry", _pt("PoliceStop3"), 2, 2, 0.0, "PoliceRoute3")
		_send("swat", "swat", "SwatEntry", _pt("SwatStop1"), 0, 2, 1.0, "SwatRoute1")
		_send("swat", "swat", "SwatEntry", _pt("SwatStop2"), 1, 2, 3.0, "SwatRoute2")

func wave_alive(n: int) -> int:
	var c := 0
	for a in wave_actors[n]:
		if is_instance_valid(a) and a.alive: c += 1
	return c

func spawn(kind: String) -> Node:
	var h := Heli.new(); h.configure(kind); add_child(h)
	h.approach(Vector3(-0.62, 0, -0.78) if kind == "police" else Vector3(0.55, 0, -0.84))
	return h
