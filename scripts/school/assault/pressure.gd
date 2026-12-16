extends Node3D
## Общие для обеих сторон паузы. Реальные попадания проходят штатный
## путь Actor → Ballistics → Player. Урона по таймеру нет.
const Plan := preload("res://scripts/school/assault/plan.gd")
const Squad := preload("res://scripts/school/assault/squad.gd")
const Role := Plan.Role

var host: Node
var next_shot := 0.0
var next_cover := 0.0
var next_window := 0.0
var suppressor: Node

func aim_point() -> Vector3:
	return global_position

func reset() -> void:
	next_shot = 0.0
	next_cover = 0.0
	next_window = 0.0
	suppressor = null

func tick(dt: float) -> void:
	next_shot -= dt
	next_cover -= dt
	next_window -= dt
	if is_instance_valid(suppressor) and suppressor.burst_left == 0: suppressor = null

func _clear(u: Squad.Member, start: Vector3, point: Vector3, through_glass := false) -> bool:
	if host.effects.blocked(start, point): return false
	# Мир, живые персонажи и щиты. Исключаем свои кости и капсулу игрока.
	var q := PhysicsRayQueryParameters3D.create(start, point, 1 | 2 | 8, u.excluded)
	var space := get_world_3d().direct_space_state
	var r := space.intersect_ray(q)
	if through_glass and r and r.collider.has_method("shatter"):
		var exclude := u.excluded.duplicate()
		exclude.append(r.collider.get_rid())
		q.exclude = exclude
		r = space.intersect_ray(q)
	return r.is_empty()

## Короткая очередь по свободной части баррикады даёт время на движение
## пары. Если игрок или другой боец закрыл точку, очередь прерывается.
func _safe_cover(u: Squad.Member, start: Vector3, point: Vector3) -> bool:
	var p: Vector3 = host.game.player.cam.global_position
	var near := Geometry3D.get_closest_point_to_segment(p, start, point)
	if Vector2(near.x - p.x, near.z - p.z).length() < 1.2: return false
	return _clear(u, start, point.move_toward(start, 0.28))

func _cover(u: Squad.Member, start: Vector3) -> bool:
	if next_cover > 0.0 or next_shot > 0.0 or is_instance_valid(suppressor): return false
	for desk in host.desks:
		if not is_instance_valid(desk) or desk.broken: continue
		var point: Vector3 = desk.global_position + Vector3.UP * 0.72
		if not _safe_cover(u, start, point): continue
		global_position = point
		suppressor = u.a
		u.a.shoot_at(self)
		u.a.burst_left = 2
		next_shot = 1.4
		next_cover = 6.5
		u.cooldown = 2.5
		host.cues.shout("cover", start)
		host.event.emit("suppression", u.a)
		return true
	return false

func engage(u: Squad.Member, squad: Squad, dt: float) -> void:
	var a := u.a
	var p: Node = host.game.player
	var eye: Vector3 = a.global_position + Vector3.UP * 1.48
	var sniper := u.role == Role.SNIPER
	if sniper: squad.glint.hide()
	if host.effects.grace > 0.0 or p.is_downed:
		u.lower()
		return
	if a == suppressor:
		if not _safe_cover(u, eye, global_position):
			u.lower()
			suppressor = null
		return
	if u.cooldown > 0.0 and a.burst_left == 0:
		a.crouch_wanted = u.cooldown > 0.5
		a.aim_at(p, false)
		return
	a.crouch_wanted = false
	var camera: Camera3D = p.cam
	var seen := camera.is_position_in_frustum(eye)
	var clear := _clear(u, eye, camera.global_position, sniper)
	if not clear or not seen:
		u.lower()
		if sniper and clear and next_window <= 0.0 and host.cues.warning_left <= 0.0:
			host.cues.warn("Снайпер в окне напротив", eye, 2.5)
			host.cues.shout("window", eye)
			next_window = 16.0
		return
	# Между решением и анимацией ещё есть время уйти за укрытие.
	# Не повторяем предупреждение во время уже начатого действия.
	if a.burst_left > 0:
		if not _clear(u, a.weapon.muzzle.global_position, a._aim_point(p), sniper): u.lower()
		elif sniper: squad.glint.show()
		return
	if u.contact < 0.0:
		host.event.emit("alert", a)
		if not sniper and not squad.assist_called and _cover(u, eye):
			squad.assist_called = true
			return
		if not sniper: host.cues.shout("contact", eye)
		# Время до первого предупреждения в окно ответа не входит.
		u.contact = 0.0
	else:
		u.contact += dt
	a.aim_at(p)
	if sniper:
		squad.glint.show()
		if not u.announced and host.cues.warning_left <= 0.0:
			host.cues.warn("Блик в окне", eye, 2.3)
			u.announced = true
	var delay: float = 2.25 if sniper else Plan.WAVES[host.wave - 1].reaction
	if u.contact < delay or next_shot > 0.0: return
	if not _clear(u, a.weapon.muzzle.global_position, a._aim_point(p), sniper): return
	a.shoot_at(p)
	a.burst_left = 1
	u.cooldown = 7.0 if sniper else 3.2
	u.contact = -1.0
	u.announced = false
	next_shot = 2.65 - 0.25 * host.wave
	host.event.emit("attack", a)
