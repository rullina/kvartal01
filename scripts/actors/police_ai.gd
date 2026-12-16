extends Node3D
## ИИ полиции: высадка -> бег к укрытию (узлы группы "cover") -> цикл
## «сидит за укрытием -> выглядывает -> очередь по игроку -> прячется», перебежки
## между укрытиями. Темп и разброс — как в kvartal-12 (POLICE_CFG).
## SWAT от попадания падает и встаёт (actor.gd), после подъёма сразу выглядывает и стреляет.
##
## var ai = PoliceAI.new(); add_child(ai); ai.setup(district)
## ai.deploy("police", unload_points, [stop1, stop2]); ai.deploy("swat", ...)

const ActorPool := preload("res://scripts/actors/actor_pool.gd")
const CADENCE := {"police": Vector2(1.45, 2.25), "swat": Vector2(0.82, 1.42)}
const PEEK := {"police": 0.95, "swat": 1.25}
const RELOCATE := Vector2(9.0, 17.0)

class Unit:
	var a: Node
	var state := "moving"   # moving | cover | peek
	var cover: Node3D
	var lost_cover := false
	var t := 0.0
	var reloc := 0.0
	var max_cover := INF   # укрытия дальше этого от точки не рассматриваются (школа: INF не подходит)

var units: Array[Unit] = []
var covers: Array[Node3D] = []
var target: Node3D
var _taken := {}

signal wave_spawned(n: int, actors: Array)

const WAVES := {1: {"police": 4, "swat": 0}, 2: {"police": 4, "swat": 8}}
var map: Node

func _ready() -> void:
	add_to_group("police_manager")

## Для сценария (группа police_manager). Волна 1: 4 ППС (2 УАЗа по 2) от PoliceEntry к PoliceStop1..4.
## Волна 2: ещё 4 ППС + 8 SWAT (2 броневика по 4) от SwatEntry к SwatStop1..4.
## Если техника появится сама — используйте deploy_from_vehicle() вместо этого.
func start_wave(n: int) -> Array:
	var cfg: Dictionary = WAVES.get(n, WAVES[2])
	var out := []
	for kind in ["police", "swat"]:
		var cnt: int = cfg[kind]
		if cnt == 0: continue
		var pre := "Police" if kind == "police" else "Swat"
		var entry := _m(pre + "Entry")
		var e := entry.global_position if entry else Vector3(40, 0, -30)
		var pts := []; var stops := []
		for i in cnt:
			pts.append(e + Vector3(randf_range(-1.5, 1.5), 0.05, (i - cnt * 0.5) * 1.1))
			var st := _m("%sStop%d" % [pre, i % 4 + 1])
			if st: stops.append(st.global_position)
		out += deploy(kind, pts, stops)
	wave_spawned.emit(n, out)
	return out

## Высадка из машины потока «Техника»: точки берутся из vehicle.unload_points().
func deploy_from_vehicle(vehicle: Node, kind: String, stops: Array = []) -> Array:
	var pts: Array = vehicle.unload_points() if vehicle.has_method("unload_points") else [(vehicle as Node3D).global_position]
	return deploy(kind, pts, stops)

func _m(n: String) -> Node3D:
	return map.find_child(n, true, false) as Node3D if map else null

func setup(map_root: Node = null) -> void:
	map = map_root
	covers.clear()
	for c in get_tree().get_nodes_in_group("cover"):
		if c is Node3D: covers.append(c)

## Заготовить n бойцов заранее (по одному за кадр), чтобы высадка отряда не давала хитч ~80 мс.
func prewarm(kind: String, n: int) -> void:
	ActorPool.warm(get_tree(), kind, n)

## Высадить отряд: kind "police"|"swat", points — где появляются (Array[Vector3]),
## stops — к каким точкам тянуться при выборе укрытий (можно пусто). Возвращает актёров.
func deploy(kind: String, points: Array, stops: Array = []) -> Array:
	var out := []
	for i in points.size():
		var a := ActorPool.take(get_tree(), kind, self)   # из пула, если заготовлены (prewarm), иначе собирает на месте
		a.global_position = points[i]
		var hint: Vector3 = stops[i % stops.size()] if not stops.is_empty() else points[i]
		add(a, hint)
		out.append(a)
	return out

func add(a: Node, hint := Vector3.INF, max_cover := INF) -> void:
	var u := Unit.new(); u.a = a
	u.max_cover = max_cover
	u.reloc = randf_range(RELOCATE.x, RELOCATE.y) if max_cover == INF else 1e9
	units.append(u)
	a.got_up.connect(func(_x): _on_got_up(u))
	_send_to_cover(u, a.global_position if hint == Vector3.INF else hint)

func _target() -> Node3D:
	if target == null or not is_instance_valid(target):
		target = get_tree().get_first_node_in_group("player") as Node3D
	return target

func _valid_cover(c) -> bool:
	return is_instance_valid(c) and not c.is_queued_for_deletion() and c.is_in_group("cover")

func _send_to_cover(u: Unit, near: Vector3, exclude: Node3D = null) -> void:
	var best: Node3D = null; var bd := 1e9
	for c in covers:
		if not _valid_cover(c) or c == exclude or (_taken.has(c) and _taken[c] != u): continue
		var d := c.global_position.distance_to(near) + randf() * 3.0
		if d > u.max_cover: continue
		if d < bd: bd = d; best = c
	if u.cover: _taken.erase(u.cover)
	u.cover = best
	u.lost_cover = false
	u.state = "moving"
	u.a.aim_at(null, false)
	if best == null:
		u.a.take_cover(near)
		return
	_taken[best] = u
	u.a.take_cover(_spot(best))

## Точка за укрытием: с противоположной от игрока стороны.
func _spot(c: Node3D) -> Vector3:
	var t := _target()
	var away := Vector3.BACK
	if t:
		away = c.global_position - t.global_position; away.y = 0
		away = away.normalized()
	var r: float = c.get_meta("cover_radius", 0.9)
	return c.global_position + away * (r + 0.55) + away.cross(Vector3.UP) * randf_range(-0.4, 0.4)

func _on_got_up(u: Unit) -> void:
	if not is_instance_valid(u.a) or not u.a.alive: return
	u.state = "peek"
	u.t = PEEK[u.a.kind]
	u.a.crouch_wanted = false
	_burst(u)

func _physics_process(dt: float) -> void:
	# WorldBreaker убирает объект из группы сразу, оставляя узел в дереве.
	for i in range(covers.size() - 1, -1, -1):
		var c = covers[i]
		if _valid_cover(c): continue
		covers.remove_at(i)
		if _taken.has(c):
			var owner_unit: Unit = _taken[c]
			owner_unit.cover = null
			owner_unit.lost_cover = true
			_taken.erase(c)
	var tgt := _target()
	for u in units.duplicate():
		if not is_instance_valid(u.a) or not u.a.alive:
			if u.cover: _taken.erase(u.cover)
			units.erase(u)
			continue
		var a: Node = u.a
		if a.is_down() or a.state == "rising": continue
		if u.lost_cover: _send_to_cover(u, a.global_position)
		match u.state:
			"moving":
				if not a.has_goal:
					u.state = "cover"
					u.t = randf_range(0.4, 1.2)
					a.crouch_wanted = true
					a.aim_at(tgt, false)
			"cover":
				u.t -= dt
				u.reloc -= dt
				if u.reloc <= 0.0 and covers.size() > 1:
					u.reloc = randf_range(RELOCATE.x, RELOCATE.y)
					# перебежка: к соседнему укрытию, чаще — ближе к игроку
					var toward: Vector3 = a.global_position
					if tgt and randf() < 0.6:
						toward = a.global_position.lerp(tgt.global_position, 0.25)
					toward += Vector3(randf_range(-10, 10), 0, randf_range(-10, 10))
					_send_to_cover(u, toward, u.cover)
				elif u.t <= 0.0 and tgt:
					u.state = "peek"
					u.t = PEEK[a.kind]
					a.crouch_wanted = false
					_burst(u)
			"peek":
				u.t -= dt
				if u.t <= 0.0:
					u.state = "cover"
					var cd: Vector2 = CADENCE[a.kind]
					u.t = randf_range(cd.x, cd.y)
					a.crouch_wanted = true
					a.aim_at(tgt, false)

func _burst(u: Unit) -> void:
	var tgt := _target()
	if tgt == null: return
	if _clear_shot(u.a, tgt): u.a.shoot_at(tgt)
	else: u.a.aim_at(tgt, true)   # выглянул, но цели не видно

func _clear_shot(a: Node, tgt: Node3D) -> bool:
	var from: Vector3 = a.global_position + Vector3(0, 1.45, 0)
	var to: Vector3 = a._aim_point(tgt)
	var q := PhysicsRayQueryParameters3D.create(from, to, 1)
	if tgt is CollisionObject3D: q.exclude = [(tgt as CollisionObject3D).get_rid()]
	var r := get_world_3d().direct_space_state.intersect_ray(q)
	return r.is_empty() or (r.position as Vector3).distance_to(to) < 1.0
