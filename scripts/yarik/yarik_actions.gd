extends Node
## Действия Ярика для кат-сцен (поток «Ярик»). Все методы с await: можно писать сцену подряд.
##   var A := YarikActions.attach(yarik, game.player)
##   await A.run_to(point)                       # бег по прямой, с привязкой к полу
##   await A.hand_over(prop, "rifle", grant)     # принёс предмет, протянул, игрок получил
##   await A.open_hatch(hatch)                   # подбежал к люку, открыл
##   await A.cover_behind_hatch(hatch, threat, 3.0)   # спрятался за поднятой крышкой, пока по ней бьют
##   await A.descend_hatch(hatch)                # спрыгнул вниз по пути descend_path()
##   await A.push_desk(desk, dir, 1.5)           # подтолкнул парту, потом пригнулся за ней
##   await A.cover_behind(node, threat, 3.0, true) # присел за предметом и постреливает
##   A.lead(route)                               # повёл игрока (YarikLeader)
## Кат-сцена: любой метод прерывается A.cancel(); каждый вызов отменяет предыдущее действие.

signal action_done(name: String)
signal handed(item_name: String)

var y: Node3D
var player: Node3D
var gun: Node3D
var leader: Node
var _token := 0
var _tweens: Array[Tween] = []
var busy := ""

static func attach(yarik: Node3D, p: Node3D) -> Node:
	var a: Node = (load("res://scripts/yarik/yarik_actions.gd") as GDScript).new()
	a.name = "YarikActions"
	yarik.add_child(a)
	a.y = yarik; a.player = p
	a.gun = yarik.get("gun")
	yarik.set_meta("actions", a)
	return a

func _animate() -> Tween:
	var tw := create_tween()
	_tweens.append(tw)
	return tw

func _interrupt() -> void:
	_token += 1
	for tw in _tweens:
		if tw.is_valid(): tw.kill()
	_tweens.clear()

func cancel() -> void:
	_interrupt()
	busy = ""
	y.ext_speed = 0.0
	y.pose_l_k = 0.0; y.pose_r_k = 0.0
	y.crouch = 0.0
	y.yaw_lock = false

func _begin(n: String) -> int:
	_interrupt()
	busy = n
	if leader and leader.get("state") in ["run", "wait", "window"]: leader.halt()
	return _token

func _alive(tok: int) -> bool:
	return tok == _token and is_instance_valid(y)

func _end(tok: int, n: String) -> void:
	if tok == _token:
		busy = ""
		y.ext_speed = 0.0
		action_done.emit(n)

func _frames(sec: float, tok: int) -> bool:
	var t := 0.0
	while t < sec:
		await get_tree().physics_frame
		while get_tree().paused: await get_tree().physics_frame
		if not _alive(tok): return false
		t += get_physics_process_delta_time()
	return true

# ---------------------------------------------------------------- движение
func _ground(p: Vector3) -> float:
	var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 0.8, 0), p + Vector3(0, -1.5, 0), 1)
	var r := y.get_world_3d().direct_space_state.intersect_ray(q)
	return (r.position as Vector3).y if not r.is_empty() else p.y

func _go(pos: Vector3, speed: float, tok: int, stop_dist := 0.12) -> bool:
	while _alive(tok):
		var to := pos - y.global_position; to.y = 0
		var d := to.length()
		if d <= stop_dist: break
		var dt := get_physics_process_delta_time()
		var step: float = min(d, speed * dt)
		var p: Vector3 = y.global_position + to.normalized() * step
		p.y = _ground(p)
		y.global_position = p
		y.target_yaw = atan2(to.x, to.z)
		y.ext_speed = speed
		await get_tree().physics_frame
		while get_tree().paused: await get_tree().physics_frame
	if not _alive(tok): return false
	y.ext_speed = 0.0
	return true

func _face(p: Vector3) -> void:
	var d := p - y.global_position
	y.target_yaw = atan2(d.x, d.z)

func run_to(pos: Vector3, speed := 5.6) -> void:
	var tok := _begin("run_to")
	y.yaw_lock = false
	if await _go(pos, speed, tok): _end(tok, "run_to")

# ---------------------------------------------------------------- передать оружие
## Как берётся предмет по умолчанию (винтовка/пулемёт из scripts/weapons: ствол вдоль −Z, хват около z=−0.3):
## ствол вперёд вдоль вытянутого крыла, верх вверх.
static func carry_transform(grip := Vector3(0, -0.03, -0.3)) -> Transform3D:
	var b := Basis.from_euler(Vector3(-PI * 0.5, 0, PI))
	return Transform3D(b, -(b * grip))

## Ярик берёт prop (Node3D: винтовка, ящик), бежит к игроку, протягивает левое крыло, предмет
## «уходит» игроку. grant — Callable, выдающий оружие (например story.take_rifle). prop скрывается.
func hand_over(prop: Node3D, item_name := "item", grant := Callable(), carry_xf = null) -> void:
	var tok := _begin("hand_over")
	gun_down()
	if prop and prop.get_parent(): prop.get_parent().remove_child(prop)
	if prop:
		y.hand_l.add_child(prop); prop.visible = true
		prop.transform = carry_xf if carry_xf is Transform3D else carry_transform()
	# подбегает на 1.1 м к игроку и смотрит на него
	var to_p := player.global_position - y.global_position; to_p.y = 0
	var spot: Vector3 = player.global_position - to_p.normalized() * 1.1
	y.yaw_lock = false
	if not await _go(spot, 5.2, tok, 0.1): return
	_face(player.global_position)
	await _frames(0.25, tok)
	if not _alive(tok): return
	# протянутое крыло: вперёд и чуть вверх, предмет к камере игрока
	y.pose_l = Vector3(-(PI * 0.5 + 0.12), -0.25, -0.05)
	var tw := _animate()
	tw.tween_property(y, "pose_l_k", 1.0, 0.35)
	await tw.finished
	if not _alive(tok): return
	if y.talking <= 0.0: y.say("", "Держи!", 1.0)
	await _frames(0.55, tok)
	if not _alive(tok): return
	if prop:
		var tw2 := _animate()
		tw2.tween_property(prop, "global_position", player.cam.global_position + Vector3(0, -0.25, 0), 0.25)
		await tw2.finished
		if not _alive(tok): return
		prop.visible = false
	if grant.is_valid(): grant.call()
	handed.emit(item_name)
	var tw3 := _animate(); tw3.tween_property(y, "pose_l_k", 0.0, 0.3)
	await tw3.finished
	_end(tok, "hand_over")

# ---------------------------------------------------------------- люк
## Ярик подбегает к люку со стороны top_point, поднимает крышку (hatch.open), смотрит в проём.
func open_hatch(hatch: Node, sec := 0.9) -> void:
	var tok := _begin("open_hatch")
	gun_down()
	if not await _go(hatch.top_point(), 5.6, tok, 0.15): return
	y.target_yaw = atan2(hatch.center.x - y.global_position.x, hatch.center.z - y.global_position.z)
	# обе лапы тянут крышку вверх
	y.pose_l = Vector3(-1.9, 0, -0.2); y.pose_r = Vector3(-1.9, 0, 0.2)
	var tw := _animate().set_parallel(true)
	tw.tween_property(y, "pose_l_k", 1.0, 0.25); tw.tween_property(y, "pose_r_k", 1.0, 0.25)
	await tw.finished
	if not _alive(tok): return
	hatch.open(sec)
	await _frames(sec * 0.8, tok)
	if not _alive(tok): return
	y.pose_l_k = 0.0; y.pose_r_k = 0.0
	_end(tok, "open_hatch")

## Позиция укрытия за открытой крышкой: с западной стороны её плоскости (петля у x0−0.1), в 0.5 м.
func lid_cover_point(hatch: Node) -> Vector3:
	var pivot: Vector3 = hatch.lid_pivot.global_position
	var p := Vector3(pivot.x - 0.5, 0, pivot.z + 0.25)
	p.y = hatch.roof_height(p.x, p.z)
	if p.y < -1e5: p.y = pivot.y - 0.3
	return p

## Прячется за поднятой крышкой (она щит; YarikLid.install(hatch) делает её отзывчивой к пулям),
## пригибается на seconds; threat — откуда стреляют (поворот в ту сторону).
func cover_behind_hatch(hatch: Node, threat: Vector3, seconds := 3.0) -> void:
	var tok := _begin("cover_hatch")
	gun_down()
	load("res://scripts/yarik/yarik_lid.gd").install(hatch)
	if not hatch.is_open: hatch.open(0.6)
	var spot := lid_cover_point(hatch)
	if not await _go(spot, 6.0, tok, 0.1): return
	_face(threat)
	var tw := _animate(); tw.tween_property(y, "crouch", 0.9, 0.25)
	# голова втянута, глаза на игрока
	await _frames(seconds, tok)
	if not _alive(tok): return
	var tw2 := _animate(); tw2.tween_property(y, "crouch", 0.0, 0.3)
	await tw2.finished
	_end(tok, "cover_hatch")

## Спрыгнуть в люк вместе с игроком: путь hatch.descend_path(), взмахи крыльев, приземление в коридоре.
func descend_hatch(hatch: Node, dur := 2.1) -> void:
	var tok := _begin("descend")
	gun_down()
	var path: PackedVector3Array = hatch.descend_path()
	y.yaw_lock = false
	var total := 0.0
	for i in range(1, path.size()): total += path[i].distance_to(path[i - 1])
	var run_t := 0.0
	y.flying = false
	var seg := 0
	var seg_t := 0.0
	y.global_position = path[0]
	while _alive(tok) and seg < path.size() - 1:
		await get_tree().physics_frame
		while get_tree().paused: await get_tree().physics_frame
		if not _alive(tok): return
		var dt := get_physics_process_delta_time()
		seg_t += dt * total / dur
		var a: Vector3 = path[seg]; var b: Vector3 = path[seg + 1]
		var L := a.distance_to(b)
		if seg_t >= L:
			seg_t -= L; seg += 1
			if seg >= path.size() - 1: break
			a = path[seg]; b = path[seg + 1]; L = a.distance_to(b)
		y.global_position = a.lerp(b, clamp(seg_t / max(L, 0.001), 0.0, 1.0))
		var d := b - a; d.y = 0
		if d.length() > 0.01: y.target_yaw = atan2(d.x, d.z)
		y.ext_speed = 3.0
		y.crouch = 0.0
	if not _alive(tok): return
	y.global_position = path[path.size() - 1]
	_end(tok, "descend")

# ---------------------------------------------------------------- парта и укрытия
## Ярик встаёт с противоположной от dir стороны парты и толкает её на dist метров (крылья вперёд).
func push_desk(desk: RigidBody3D, dir: Vector3, dist := 1.5, speed := 1.6) -> void:
	var tok := _begin("push_desk")
	gun_down()
	dir.y = 0; dir = dir.normalized()
	var behind := desk.global_position - dir * 0.85
	behind.y = _ground(behind)
	if not await _go(behind, 5.4, tok, 0.08): return
	_face(desk.global_position)
	y.pose_l = Vector3(-1.35, 0.1, -0.2); y.pose_r = Vector3(-1.35, -0.1, 0.2)
	var tw := _animate().set_parallel(true)
	tw.tween_property(y, "pose_l_k", 1.0, 0.2); tw.tween_property(y, "pose_r_k", 1.0, 0.2)
	await tw.finished
	if not _alive(tok) or not is_instance_valid(desk): return
	if desk.freeze: desk.freeze = false
	var start := desk.global_position
	var sound_t := 0.0
	var elapsed := 0.0
	var last_moved := 0.0
	var stall := 0.0
	while _alive(tok) and is_instance_valid(desk):
		var moved := (desk.global_position - start).dot(dir)
		if moved >= dist: break
		elapsed += get_physics_process_delta_time()
		if moved - last_moved < 0.02 * get_physics_process_delta_time() * 60.0 * 0.2: stall += get_physics_process_delta_time()
		else: stall = 0.0
		last_moved = max(last_moved, moved)
		if stall > 1.5 or elapsed > 10.0: break     # упёрлась в стену/другую парту
		desk.linear_velocity = desk.linear_velocity.lerp(dir * speed, 0.25)
		var p: Vector3 = desk.global_position - dir * 0.85
		p.y = _ground(p)
		y.global_position = p
		y.target_yaw = atan2(dir.x, dir.z)
		y.ext_speed = speed * 1.8
		sound_t -= get_physics_process_delta_time()
		if sound_t <= 0.0:
			sound_t = 0.55; Sfx.play_at("fence", desk.global_position, -16.0)
		await get_tree().physics_frame
		while get_tree().paused: await get_tree().physics_frame
	y.ext_speed = 0.0
	if not _alive(tok) or not is_instance_valid(desk): return
	desk.linear_velocity = Vector3.ZERO
	y.pose_l_k = 0.0; y.pose_r_k = 0.0
	_end(tok, "push_desk")

## Присесть за предметом (парта, ящик, стена): в 0.6 м от центра, на стороне от угрозы.
## shoot=true — иногда выглядывает и стреляет, пока длится seconds.
func cover_behind(obj: Node3D, threat: Vector3, seconds := 4.0, shoot := true, radius := 0.7) -> void:
	var tok := _begin("cover")
	var away := obj.global_position - threat; away.y = 0
	away = away.normalized()
	var spot := obj.global_position + away * radius
	spot.y = _ground(spot)
	y.yaw_lock = false
	if not await _go(spot, 5.8, tok, 0.1): return
	_face(threat)
	var t := 0.0
	var peek := 0.0
	if gun and shoot:
		gun.enabled = true; gun.body_turn = true
	while _alive(tok) and t < seconds:
		await get_tree().physics_frame
		while get_tree().paused: await get_tree().physics_frame
		if not _alive(tok): return
		var dt := get_physics_process_delta_time()
		t += dt; peek -= dt
		# пригнулся; когда есть цель, вскакивает на 1.1 с и стреляет
		var up := gun != null and shoot and gun.target != null and fmod(t, 3.2) < 1.1
		y.crouch = move_toward(y.crouch, 0.25 if up else 0.85, dt * 5.0)
	if gun: gun.lower()
	y.crouch = 0.0
	if not _alive(tok): return
	_end(tok, "cover")

# ---------------------------------------------------------------- прочее
func gun_down() -> void:
	if gun:
		gun.enabled = false
		gun.lower()

## Повести игрока: route — точки (бежит впереди). Нужен YarikLeader (YarikCombat.setup).
func lead(route: Array[Vector3]) -> void:
	_interrupt()
	busy = "lead"
	if leader == null:
		leader = load("res://scripts/yarik/yarik_leader.gd").attach(y, player, route)
	else:
		leader.set_path(route)
	if gun: gun.enabled = true
	leader.go()

## Ярик вздрагивает и приседает (очередь вертолёта над головой).
func flinch(sec := 0.8) -> void:
	if leader and leader.has_method("duck"): leader.duck(sec)
	var tw := _animate()
	tw.tween_property(y, "crouch", 0.7, 0.1)
	tw.tween_interval(sec)
	tw.tween_property(y, "crouch", 0.0, 0.3)
