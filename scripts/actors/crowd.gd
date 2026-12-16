extends Node3D
## Толпа во дворе/на пустыре. Как в kvartal-12:
## стоят у CrowdCenter; при стрельбе — паника и разбегаются от стрелка по площадке;
## когда открыт пролом (open_breach) — бегут к Breach и дальше за забор, там исчезают;
## после начала паники из BackDoor выбегают «беглецы» каждые 1.1–2.6 с.
## Крики и фоновый гул паники громче, чем больше людей бежит.
##
## Использование: var c = Crowd.new(); add_child(c); c.setup(district, 24, 12)

signal panic_started
signal escaped(actor: Node)

const ActorScene := preload("res://scenes/actors/actor.tscn")

var people: Array = []
var center := Vector3.ZERO
var breach := Vector3.ZERO
var back_door := Vector3.ZERO
var has_breach := false
var has_door := false
var panicking := false
var breach_open := false
var runners_left := 0
var next_runner := 0.0
var scatter_radius := 30.0
var bed: AudioStreamPlayer
var bed_db := -60.0
var _shooter := Vector3.ZERO
var _passed := {}

func _ready() -> void:
	add_to_group("crowd_manager")

## Для сценария (группа crowd_manager): паника от выстрела игрока.
func panic() -> void:
	var pl := get_tree().get_first_node_in_group("player") as Node3D
	start_panic(pl.global_position if pl else center + Vector3(0, 0, 30))

func setup(map_root: Node, count := 24, runners := 12) -> void:
	var m := _marker(map_root, "CrowdCenter")
	center = m.global_position if m else Vector3.ZERO
	var b := _marker(map_root, "Breach")
	if b: breach = b.global_position; has_breach = true
	var d := _marker(map_root, "BackDoor")
	if d: back_door = d.global_position; has_door = true
	runners_left = runners
	for i in count:
		var a := ActorScene.instantiate()
		a.configure("civilian")
		add_child(a)
		var ang := randf() * TAU
		var r := randf_range(1.5, 8.0)
		a.global_position = center + Vector3(cos(ang) * r, 0.05, sin(ang) * r * 0.7)
		var to_c: Vector3 = center - a.global_position
		a.yaw = atan2(-to_c.x, -to_c.z) + randf_range(-0.9, 0.9)
		a.rotation.y = a.yaw
		_track(a)
	if not Ballistics.hit_landed.is_connected(_on_shot):
		Ballistics.hit_landed.connect(_on_shot)

func _marker(root: Node, n: String) -> Node3D:
	if root == null: return null
	return root.find_child(n, true, false) as Node3D

func _track(a: Node) -> void:
	people.append(a)
	a.tree_exiting.connect(func(): people.erase(a))

func _on_shot(info: Dictionary) -> void:
	var src: String = info.get("source", "")
	if src != "rifle" and src != "mg": return
	var p: Vector3 = info.get("position", Vector3.ZERO)
	if p.distance_to(center) < 55.0:
		var pl := get_tree().get_first_node_in_group("player") as Node3D
		start_panic(pl.global_position if pl else p - (info.get("velocity", Vector3.ZERO) as Vector3).normalized() * 40.0)

func start_panic(from: Vector3) -> void:
	_shooter = from
	if panicking: return
	panicking = true
	next_runner = 0.8
	for a in people:
		if a.alive:
			a.fleeing = true
			_scatter(a, randf_range(0.15, 1.2))
	panic_started.emit()

## Пролом в заборе открыт: все бегущие — туда.
func open_breach() -> void:
	breach_open = true
	for a in people:
		if a.alive and a.fleeing: _to_breach(a)

func _scatter(a: Node, delay := 0.0) -> void:
	# Куда бежать: подальше от стрелка, но в пределах площадки (как pickScatter в kvartal-12)
	var best := center; var score := -1e9
	for k in 6:
		var ang := randf() * TAU
		var r := sqrt(randf()) * scatter_radius
		var p := center + Vector3(cos(ang) * r, 0, sin(ang) * r)
		var away := Vector2(p.x - _shooter.x, p.z - _shooter.z).length() - Vector2(a.global_position.x - _shooter.x, a.global_position.z - _shooter.z).length()
		var travel := Vector2(p.x - a.global_position.x, p.z - a.global_position.z).length()
		var sc: float = away * 0.3 - abs(travel - 18.0) * 0.3 + randf() * 12.0
		if sc > score: score = sc; best = p
	if delay > 0.0:
		get_tree().create_timer(delay, false).timeout.connect(func():
			if is_instance_valid(a) and a.alive: a.panic(_shooter); a.run_to(best))
	else:
		a.panic(_shooter); a.run_to(best)

func _to_breach(a: Node) -> void:
	var lane: float = a.get_meta("lane", randf_range(-1.6, 1.6))
	a.set_meta("lane", lane)
	var side := _out_dir().cross(Vector3.UP)
	if _passed.has(a):
		a.run_to(breach + _out_dir() * 30.0 + side * lane * 3.0)
	else:
		a.run_to(breach - _out_dir() * 1.0 + side * lane * 0.5)

func _out_dir() -> Vector3:
	var d := breach - center; d.y = 0
	return d.normalized() if d.length() > 0.1 else Vector3.FORWARD

func _spawn_runner(scripted := true) -> void:
	if scripted: runners_left -= 1
	var a := ActorScene.instantiate()
	a.configure("civilian")
	add_child(a)
	a.global_position = back_door + Vector3(randf_range(-0.3, 0.3), 0.05, 0)
	a.fleeing = true
	_track(a)
	if breach_open: _to_breach(a)
	else: _scatter(a)

func _physics_process(dt: float) -> void:
	if not panicking: return
	if has_door and runners_left > 0:
		next_runner -= dt
		if next_runner <= 0.0:
			next_runner = randf_range(1.1, 2.6)
			_spawn_runner()
	var fleeing := 0
	for a in people.duplicate():
		if not a.alive or a.is_down(): continue
		fleeing += 1
		if breach_open and has_breach:
			var flat := Vector2(a.global_position.x - breach.x, a.global_position.z - breach.z)
			if not _passed.has(a) and flat.length() < 2.2:
				_passed[a] = true
				_to_breach(a)
			elif _passed.has(a) and flat.length() > 24.0:
				escaped.emit(a)
				_passed.erase(a)
				a.queue_free()
				continue
			elif not a.has_goal:
				_to_breach(a)
		elif not a.has_goal and a.state == "idle":
			if randf() < dt * 0.8: _scatter(a)
	_panic_bed(fleeing, dt)

func _panic_bed(fleeing: int, dt: float) -> void:
	if bed == null:
		bed = Sfx.play("panic", -60.0, true)
		if bed == null: return
	var target: float = -60.0 if fleeing == 0 else lerp(-22.0, -6.0, min(1.0, fleeing / 10.0))
	bed_db = move_toward(bed_db, target, dt * 20.0)
	bed.volume_db = bed_db

func _exit_tree() -> void:
	if bed: bed.queue_free()
