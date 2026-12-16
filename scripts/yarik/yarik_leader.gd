extends Node
## ИИ-ведущий Ярика (поток «Ярик»): бежит впереди игрока по маршруту (список точек),
## держит дистанцию «вожака»: убегает, если игрок рядом, ждёт и зовёт, если тот отстал.
## У окон иногда останавливается, пригибается и отстреливается наружу из пистолета.
## Подключение: YarikLeader.attach(yarik, player, path) → узел; leader.go(); сигналы waypoint/finished.

signal waypoint(i: int)
signal finished
signal stopped_at_window(win: Dictionary)
signal waiting_for_player

const SPEED := 5.2                 # обычный бег, м/с (у игрока Shift-бег ≈ 6.5, ходьба ≈ 4)
const SPEED_FAST := 6.4            # игрок слишком близко
const LEAD_MIN := 3.0              # ближе — ускоряется
const LEAD_MAX := 8.5              # дальше — ждёт игрока
const LEAD_RESUME := 6.5           # после ожидания снова бежит, когда игрок подтянулся
const WINDOW_MIN_GAP := 9.0        # минимум метров пути между двумя остановками у окон
const CALLS := ["Сюда, быстрее!", "За мной!", "Не стой, давай!", "Бегом, бегом!"]

var yarik: Node3D
var player: Node3D
var gun: Node3D
var path: Array[Vector3] = []
var cum: Array[float] = []
var s := 0.0                       # путь Ярика вдоль маршрута
var player_s := 0.0                # проекция игрока на маршрут
var state := "idle"                # idle | run | wait | window | done
var run_speed := SPEED
var window_chance := 0.55          # шанс остановиться у подходящего окна
var window_time := Vector2(2.4, 4.5)
var calls_enabled := true          # реплики-субтитры «За мной!» (черновые)
var stops: Array[Dictionary] = []  # {s, pos, out, glass, used}
var lateral := 0.0
var speed := 0.0
var _wait_t := 0.0
var _call_t := 3.0
var _window_left := 0.0
var _cur_stop := -1
var _duck_t := 0.0
var _blocked_t := 0.0
var _rng := RandomNumberGenerator.new()

static func attach(y: Node3D, p: Node3D, route: Array[Vector3]) -> Node:
	var l: Node = (load("res://scripts/yarik/yarik_leader.gd") as GDScript).new()
	l.name = "YarikLeader"
	y.add_child(l)
	l.yarik = y; l.player = p
	l.gun = y.get("gun")
	l.set_path(route)
	return l

func _ready() -> void:
	_rng.randomize()
	add_to_group("yarik_leader")

# ---------------------------------------------------------------- маршрут
func set_path(route: Array[Vector3]) -> void:
	path = route.duplicate()
	cum.clear()
	var acc := 0.0
	cum.append(0.0)
	for i in range(1, path.size()):
		acc += path[i].distance_to(path[i - 1])
		cum.append(acc)
	s = 0.0; player_s = 0.0
	stops.clear()

func length() -> float:
	return cum[cum.size() - 1] if cum.size() > 0 else 0.0

## Точка маршрута на длине d.
func sample(d: float) -> Vector3:
	d = clamp(d, 0.0, length())
	for i in range(1, path.size()):
		if d <= cum[i]:
			var seg := cum[i] - cum[i - 1]
			return path[i - 1].lerp(path[i], 0.0 if seg < 0.0001 else (d - cum[i - 1]) / seg)
	return path[path.size() - 1]

func tangent(d: float) -> Vector3:
	var a := sample(max(d - 0.3, 0.0)); var b := sample(min(d + 0.3, length()))
	var t := b - a; t.y = 0
	return t.normalized() if t.length() > 0.001 else Vector3.FORWARD

## Маршрут по коридору 2 этажа от люка: к концу коридора x = to_x.
## school — узел School; координаты мировые. Идёт от пола под люком по оси коридора.
static func corridor_path(school: Node3D, to_x := 20.0) -> Array[Vector3]:
	var f2: float = school.F2
	var hb: Vector3 = school.global_transform * (school.get_node("HatchBottom") as Node3D).position
	var out: Array[Vector3] = []
	out.append(Vector3(hb.x, f2, hb.z))
	out.append(Vector3(hb.x, f2, 2.0))
	out.append(Vector3(hb.x + 0.6, f2, 3.5))
	var step := 4.0 if to_x > hb.x else -4.0
	var x := hb.x + 0.6
	while abs(to_x - x) > 4.0:
		x += step
		out.append(Vector3(x, f2, 3.5))
	out.append(Vector3(to_x, f2, 3.5))
	return out

## Окна школы рядом с маршрутом → точки остановок. Берёт только окна на высоте пола маршрута.
func find_windows(school: Node3D, max_dist := 5.0) -> int:
	stops.clear()
	if path.size() < 2: return 0
	var found: Array[Dictionary] = []
	for w in school.windows:
		var wp: Vector3 = w.pos
		if abs(float(w.get("floor_y", wp.y - 1.8)) - path[0].y) > 0.6: continue    # только окна этого этажа
		var best := 1e9; var best_s := 0.0
		var d := 0.0
		while d <= length():
			var q := sample(d)
			var dd := Vector2(q.x - wp.x, q.z - wp.z).length()
			if dd < best: best = dd; best_s = d
			d += 0.5
		if best <= max_dist:
			found.append({"s": best_s, "pos": wp, "out": w.out, "size": w.size, "glass": w.glass, "used": false})
	found.sort_custom(func(a, b): return a.s < b.s)
	var last := -999.0
	for f in found:
		if f.s - last >= WINDOW_MIN_GAP and f.s > 4.0:
			stops.append(f); last = f.s
	return stops.size()

# ---------------------------------------------------------------- управление
func go() -> void:
	if path.size() < 2: return
	state = "run"
	yarik.look_target = null
	yarik.global_position = sample(s)
	if gun: gun.body_turn = false

func halt() -> void:
	state = "idle"
	_set_speed(0.0)

## Пригнуться и замедлиться (вертолёт прошёл над головой, взрыв).
func duck(sec := 1.2) -> void:
	_duck_t = max(_duck_t, sec)

func _set_speed(v: float) -> void:
	speed = v
	yarik.ext_speed = v

# ---------------------------------------------------------------- цикл
func _physics_process(dt: float) -> void:
	if yarik == null or state in ["idle", "done"] or path.size() < 2: return
	_update_player_s()
	var lead := s - player_s
	_duck_t = max(0.0, _duck_t - dt)
	if state != "window": yarik.crouch = move_toward(yarik.crouch, 0.55 if _duck_t > 0.0 else 0.0, dt * 5.0)
	match state:
		"run": _run(dt, lead)
		"wait": _wait(dt, lead)
		"window": _window(dt)

func _run(dt: float, lead: float) -> void:
	# остановка у окна
	if _cur_stop < 0:
		for i in stops.size():
			var st: Dictionary = stops[i]
			if not st.used and s >= float(st.s) - 0.4:
				st.used = true
				if _rng.randf() < window_chance and _window_has_target(st):
					_begin_window(i)
					return
	if lead > LEAD_MAX:
		state = "wait"; _wait_t = 0.0; _call_t = 0.6
		waiting_for_player.emit()
		return
	var want := run_speed * (1.0 if _duck_t <= 0.0 else 0.65)
	if lead < LEAD_MIN: want = max(want, SPEED_FAST)
	speed = move_toward(speed, want, dt * 14.0)
	yarik.ext_speed = speed
	_advance(speed * dt)
	if s >= length() - 0.05:
		state = "done"; _set_speed(0.0)
		finished.emit()

func _wait(dt: float, lead: float) -> void:
	speed = move_toward(speed, 0.0, dt * 18.0)
	yarik.ext_speed = speed
	# оборачивается на игрока, зовёт
	var d := player.global_position - yarik.global_position
	yarik.target_yaw = atan2(d.x, d.z)
	_wait_t += dt
	_call_t -= dt
	if _call_t <= 0.0:
		_call_t = 3.2
		_call()
	if lead < LEAD_RESUME or _wait_t > 25.0:
		state = "run"

func _call() -> void:
	if not calls_enabled: return
	yarik.say("", CALLS[_rng.randi() % CALLS.size()], 1.4)

func _advance(ds: float) -> void:
	var ahead := tangent(s)
	var from := sample(s)
	# препятствие впереди (опрокинутая мебель, баррикада): пробуем обойти боком, иначе ждём
	var side := ahead.cross(Vector3.UP).normalized()
	var best := lateral
	var cands := [lateral, lateral + 0.7, lateral - 0.7, 0.0]
	var ok := false
	for c in cands:
		if abs(c) > 1.1: continue
		if not _blocked(from + side * c, ahead):
			best = c; ok = true; break
	if ok:
		lateral = move_toward(lateral, best, 3.0 * get_physics_process_delta_time())
		_blocked_t = 0.0
		s += ds
	else:
		_blocked_t += get_physics_process_delta_time()
		if _blocked_t > 1.5:
			s += 1.2     # застрял: перепрыгиваем препятствие по маршруту
			_blocked_t = 0.0
	var p := sample(s) + side * lateral
	p.y = _ground(p)
	var prev := yarik.global_position
	yarik.global_position = p
	var mv := p - prev; mv.y = 0
	if mv.length() > 0.001:
		yarik.target_yaw = atan2(mv.x, mv.z)
	yarik.yaw_lock = false
	_check_waypoint_events()

var _last_wp := 0
func _check_waypoint_events() -> void:
	while _last_wp + 1 < cum.size() and s >= cum[_last_wp + 1]:
		_last_wp += 1
		waypoint.emit(_last_wp)

func _blocked(p: Vector3, dir: Vector3) -> bool:
	var space := yarik.get_world_3d().direct_space_state
	var a := p + Vector3(0, 0.45, 0)
	var q := PhysicsRayQueryParameters3D.create(a, a + dir * 0.9, 1 | 16)
	var r := space.intersect_ray(q)
	if r.is_empty(): return false
	# стекло и мелкие обломки не считаем преградой
	var c = r.collider
	if c is RigidBody3D and (c as RigidBody3D).mass < 6.0: return false
	return true

func _ground(p: Vector3) -> float:
	var space := yarik.get_world_3d().direct_space_state
	var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 0.8, 0), p + Vector3(0, -1.2, 0), 1)
	var r := space.intersect_ray(q)
	return (r.position as Vector3).y if not r.is_empty() else p.y

func _update_player_s() -> void:
	# ближайшая проекция игрока на маршрут, только вперёд от прежней (с запасом назад)
	var pp := player.global_position
	var best := 1e9; var best_s := player_s
	var lo: float = max(player_s - 6.0, 0.0)
	var hi: float = min(player_s + 14.0, length())
	var d: float = lo
	while d <= hi:
		var q := sample(d)
		var dd := Vector2(q.x - pp.x, q.z - pp.z).length()
		if dd < best: best = dd; best_s = d
		d += 0.4
	player_s = max(player_s - 0.5, best_s)
	if best > 12.0: player_s = best_s   # игрок ушёл далеко от маршрута

# ---------------------------------------------------------------- окна
func _window_has_target(st: Dictionary) -> bool:
	if gun == null: return false
	for g in ["swat", "police", "heli"]:
		for n in get_tree().get_nodes_in_group(g):
			if not (n is Node3D) or not is_instance_valid(n): continue
			var a = n.get("alive")
			if a != null and not a: continue
			var to: Vector3 = (n as Node3D).global_position - (st.pos as Vector3)
			if to.dot(st.out) > 0.0 and to.length() < 80.0: return true
	return false

func _begin_window(i: int) -> void:
	_cur_stop = i
	state = "window"
	_window_left = _rng.randf_range(window_time.x, window_time.y)
	var st: Dictionary = stops[i]
	# подоконник на 0.8 м выше пола, а Ярик ростом 1.1 м: подбегает сбоку, запрыгивает на подоконник,
	# выбивает стекло и стреляет. Точки считаются один раз.
	var out: Vector3 = st.out
	var along := out.cross(Vector3.UP).normalized()
	var size: Vector2 = st.get("size", Vector2(1.6, 1.9))
	var floor_pt: Vector3 = st.pos - out * 0.95
	var side := 1.0 if (floor_pt - yarik.global_position).dot(along) < 0.0 else -1.0
	floor_pt += along * 0.55 * (-side)
	floor_pt.y = yarik.global_position.y
	var sill: Vector3 = st.pos - out * 0.12 + along * 0.4 * (-side)
	sill.y = st.pos.y - size.y * 0.5 + 0.05
	st["floor_pt"] = floor_pt; st["sill_pt"] = sill
	st["phase"] = "approach"; st["t"] = 0.0
	stopped_at_window.emit(st)
	gun.target_groups.assign(["swat", "police", "heli"])
	gun.needs_los = false
	gun.pause_scale = 0.45
	gun.body_turn = true
	yarik.yaw_lock = true

func _window(dt: float) -> void:
	var st: Dictionary = stops[_cur_stop]
	speed = move_toward(speed, 0.0, dt * 20.0)
	yarik.ext_speed = speed
	match st.phase:
		"approach":
			var to: Vector3 = st.floor_pt - yarik.global_position; to.y = 0
			if to.length() > 0.06:
				yarik.global_position += to.normalized() * min(to.length(), 5.0 * dt)
				yarik.ext_speed = 4.0
				yarik.target_yaw = atan2(to.x, to.z)
			else:
				st.phase = "hop_up"; st.t = 0.0; st["from"] = yarik.global_position
				yarik.target_yaw = atan2((st.out as Vector3).x, (st.out as Vector3).z)      # лицом наружу
		"hop_up":
			st.t += dt
			var k: float = clamp(st.t / 0.38, 0.0, 1.0)
			var p: Vector3 = (st.from as Vector3).lerp(st.sill_pt, k)
			p.y += sin(k * PI) * 0.35
			yarik.global_position = p
			yarik.flying = false
			if k >= 1.0:
				st.phase = "fire"
				var glass = st.glass
				if is_instance_valid(glass) and not glass.broken: glass.shatter((st.out as Vector3) * 4.0)   # выбил стекло
		"fire":
			_window_left -= dt
			if gun.target == null and _window_left > 0.8: _window_left -= dt
			yarik.crouch = move_toward(yarik.crouch, 0.0, dt * 6.0)
			if _window_left <= 0.0:
				st.phase = "hop_down"; st.t = 0.0; st["from"] = yarik.global_position
				gun.lower()
		"hop_down":
			st.t += dt
			var k: float = clamp(st.t / 0.32, 0.0, 1.0)
			var p: Vector3 = (st.from as Vector3).lerp(st.floor_pt, k)
			p.y += sin(k * PI) * 0.25
			yarik.global_position = p
			if k >= 1.0:
				gun.target_groups.assign(["swat", "police"])
				gun.needs_los = true
				gun.pause_scale = 1.0
				gun.body_turn = false
				_cur_stop = -1
				state = "run"
				yarik.yaw_lock = false
