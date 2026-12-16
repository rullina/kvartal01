extends RefCounted
## Жизненный цикл одного отряда. Решения принимаются десять раз в секунду.
## Движением, физикой, анимацией и реакциями на попадание занимается Actor.
const Plan := preload("res://scripts/school/assault/plan.gd")
const Dormers := preload("res://scripts/school/assault/dormers.gd")
const Insignia := preload("res://scripts/school/assault/insignia.gd")
const Role := Plan.Role

enum State { APPROACH, POST, ENTRY, FALL_BACK, REST, LEAVE }

class Member:
	var a: Node
	var role: int
	var state := State.APPROACH
	var age := 0.0
	var injured := false
	var lost := false
	var hp: float
	var post: Vector3
	var contact := -1.0
	var cooldown := 0.0
	var announced := false
	var excluded: Array[RID] = []

	func live() -> bool:
		return is_instance_valid(a) and not a.is_queued_for_deletion() and a.alive

	func order(next: State, where: Vector3) -> void:
		state = next
		age = 0.0
		lower()
		if next == State.POST or next == State.REST:
			a.stop()
			a.crouch_wanted = next == State.REST
		elif role == Plan.Role.SNIPER:
			a.move_to(where)
		else:
			a.run_to(where)

	func lower() -> void:
		contact = -1.0
		announced = false
		a.shoot_at(null)
		a.aim_at(null, false)

var director: Node
var side: String
var window: int
var index: int
var members: Array[Member] = []
var glint: MeshInstance3D
var time := 0.0
var paired := false
var entry_in := -1.0
var used_effect := false
var retiring := false
var retired_at := 0.0
var assist_called := false

func _init(host: Node, approach: String, post: int, number: int) -> void:
	director = host
	side = approach
	window = post
	index = number

func add(actor: Node, role: int, post: Vector3) -> void:
	var u := Member.new()
	u.a = actor
	u.role = role
	u.hp = actor.hp
	u.post = post
	u.excluded.append(director.game.player.get_rid())
	for body in actor.hitboxes: u.excluded.append(body.get_rid())
	members.append(u)
	if role == Role.SNIPER: glint = Insignia.glint(actor)

func _post(role: int) -> Vector3:
	var sign_x := 1.0 if side == "front" else -1.0
	match role:
		Role.SHIELD: return Plan.DOOR + Vector3(0.08 * sign_x, 0, -0.96)
		Role.ASSAULT: return Plan.DOOR + Vector3(-0.55 * sign_x, 0, -1.82)
		Role.GRENADIER: return Plan.DOOR + Vector3(1.38 * sign_x, 0, -2.2)
		_: return Dormers.POSTS[window]

func deploy(role: int, start: Vector3) -> void:
	var post := _post(role)
	var a: Node = director._spawn(side, role, start, post)
	add(a, role, post)
	if role == Role.SNIPER: members[-1].order(State.APPROACH, post)
	director.event.emit("spawn", a)

func tick(dt: float) -> bool:
	time += dt
	if not retiring and members.size() < 4 and time >= members.size() * 0.72:
		var start: Vector3 = Plan.spawn_point(director.game, side)
		if start.is_finite(): deploy(Role.ASSAULT if members.size() == 2 else Role.GRENADIER, start)
	var ground := 0
	var staged := 0
	var survivors := 0
	for u in members:
		if not u.live():
			if not u.lost:
				u.lost = true
				if is_instance_valid(u.a) and not u.a.alive: _loss(u)
			continue
		survivors += 1
		if u.role != Role.SNIPER: ground += 1
		if u.role in [Role.SHIELD, Role.ASSAULT] and u.state == State.POST: staged += 1
	if not retiring and members.size() == 4 and ground == 0: withdraw()
	if retiring and (survivors == 0 or time - retired_at > 5.0): return true
	if not retiring: _pair(dt, staged)
	for u in members:
		if u.live(): _advance(u, dt)
	return false

func _loss(lost: Member) -> void:
	if lost.role == Role.SNIPER and is_instance_valid(glint): glint.hide()
	director.event.emit("loss", lost.a)
	for other in members:
		if not other.live() or other.a.is_down(): continue
		other.cooldown = maxf(other.cooldown, 1.15)
		if not retiring:
			director.cues.shout("down" if lost.role == Role.SHIELD else "lost", other.a.global_position, 2)
		if other.role == Role.ASSAULT and lost.role == Role.SHIELD and not paired:
			other.post = _post(Role.SHIELD)
			other.order(State.APPROACH, other.post)

func _pair(dt: float, staged: int) -> void:
	if not paired and staged == 2 and director.pair_available(self):
		paired = true
		entry_in = 0.92
		director.cues.shout("pair", members[0].a.global_position, 2)
		director.event.emit("pair", members[0].a)
		_enter(members[0])
	elif entry_in > 0.0:
		entry_in -= dt
		if entry_in <= 0.0:
			for u in members:
				if u.role == Role.ASSAULT and u.live() and u.state == State.POST: _enter(u)

func _enter(u: Member) -> void:
	var x := 0.67 if u.role == Role.SHIELD else -0.67
	var inside := Plan.DOOR + Vector3(x, 0, 0.59)
	u.order(State.ENTRY, inside)

func _advance(u: Member, dt: float) -> void:
	u.age += dt
	u.cooldown = maxf(0, u.cooldown - dt)
	var a := u.a
	if a.is_down() or a.state == "rising":
		u.lower()
		if u.role == Role.SNIPER: glint.hide()
		return
	if u.state == State.LEAVE:
		if not a.has_goal and Plan.concealed(director.game.player.cam, a.global_position):
			a.queue_free()
		return
	if not u.injured and a.hp <= u.hp * 0.6:
		u.injured = true
		director.cues.shout("wound", a.global_position, 2)
		director.event.emit("retreat", a)
		var cover := u.post + Dormers.HIDE if u.role == Role.SNIPER else _fallback()
		u.order(State.FALL_BACK, cover)
		if u.role == Role.SNIPER: glint.hide()
	match u.state:
		State.FALL_BACK:
			if not a.has_goal or u.age >= 4.0: u.order(State.REST, a.global_position)
		State.REST:
			if u.age >= 3.0: u.order(State.APPROACH, u.post)
		State.APPROACH, State.ENTRY:
			if not a.has_goal or (u.state == State.ENTRY and u.age >= 2.4):
				if u.state == State.ENTRY and a.global_position.z > Plan.DOOR.z + 0.1:
					director.event.emit("inside", a)
				u.order(State.POST, a.global_position)
			elif u.age >= 16.0:
				# Динамическая мебель могла перегородить путь. Идём к соседней
				# точке без телепорта и не засчитываем застрявшего как убитого.
				if a.global_position.distance_to(u.post) < 3.0: u.order(State.POST, a.global_position)
				else: u.order(State.APPROACH, Plan.DOOR - Vector3.BACK)
		State.POST:
			if u.role == Role.GRENADIER: _support(u)
			if u.role == Role.SHIELD:
				a.aim_at(director.game.player, false)
			else:
				director.pressure.engage(u, self, dt)

func _fallback() -> Vector3:
	return Vector3(5.85 if side == "front" else -4.9, Plan.F2, 3.25)

func _support(u: Member) -> void:
	if director.wave == 1 or used_effect or u.age < 0.7: return
	var kind := "smoke" if (director.wave + index) % 2 == 0 else "flash"
	var point := Plan.DOOR + Vector3(0.0, 0.92, -0.55)
	if director.effects.announce(u.a, kind, point):
		used_effect = true
		director.event.emit(kind, u.a)
		u.cooldown = 2.4

func withdraw() -> void:
	if retiring: return
	retiring = true
	retired_at = time
	if is_instance_valid(glint): glint.hide()
	for u in members:
		if not u.live(): continue
		var goal: Vector3 = u.post + Dormers.HIDE if u.role == Role.SNIPER else Plan.STARTS[side][0]
		u.order(State.LEAVE, goal)
