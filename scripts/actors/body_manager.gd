extends Node
## Менеджер тел: держит физику трупов дешёвой и при этом честной (куча тел «как есть»).
##
## Проблема: рэгдолл — 14 тел и 13 суставов на человека. Если трупы сталкиваются друг с другом
## (иначе куча превращается в пересвеченный «блин»), они долго ползут и дрожат, физика и скелеты
## считаются, пока тело лежит. Решение:
##   1. тела сталкиваются между собой (слой CORPSE), внутри одного человека — исключения;
##   2. тело, которое успокоилось (все кости спят или почти неподвижны), ЗАМОРАЖИВАЕТСЯ в позе:
##      поза рэгдолла снимается ragdoll_freezer.gd, рэгдолл выключается, скелет и аним больше не
##      обновляются, кости остаются кинематическими хитбоксами (в тело можно стрелять и класть на
##      него новые трупы — они ложатся на замороженные как на статику);
##   3. лимит активных рэгдоллов MAX_ACTIVE: самые старые сверх лимита получают повышенное
##      демпфирование и замораживаются раньше (нужна опора под тазом — в воздухе не замораживаем);
##   4. замороженное тело пробуждается (wake) от попадания, взрыва или падения сверху тела либо обломка,
##      потом снова засыпает; будить можно не больше WAKE_MAX за раз (лимит активных);
##   5. больше MAX_CORPSES трупов: самые старые вне поля зрения удаляются (за камерой).
## Подключение: actor.gd зовёт BodyManager.track(actor) в _die(), wake() при попаданиях/взрывах.

const LAYER := 16                     # слой «труп» (тот же, что был у рэгдолла: слой 5)
const WORLD_MASK := 1 | 4
const Freezer := preload("res://scripts/actors/ragdoll_freezer.gd")
const Hitbox := preload("res://scripts/actors/hitbox.gd")

## Настройки (можно менять из теста/игры)
static var enabled := true            # false — старое поведение (рэгдолл вечно, тела не сталкиваются)
static var max_active := 12           # одновременно симулируемых мёртвых рэгдоллов
static var max_corpses := 140         # всего трупов (замороженных + активных)
static var calm_speed := 0.10         # м/с: ниже — тело «спокойно»
static var calm_ang := 0.8            # рад/с
static var calm_time := 0.35          # сколько секунд спокойствия до заморозки
static var min_age := 0.9             # раньше этого не замораживаем
static var max_age := 8.0             # после — замораживаем, если скорость < 1 м/с
static var hard_age := 16.0           # замораживаем при любой скорости (если не в воздухе)
static var pressure_age := 1.0        # под давлением лимита: минимальный возраст
static var pressure_hard := 3.0       # под давлением лимита: жёсткая заморозка (с)
## Ограничение скоростей молодых тел: рэгдолл, начавшийся внутри других трупов (смерть по анимации стоя на куче),
## иначе выталкивается физикой на сотни м/с.
static var vmax_limit := 45.0         # м/с (по замечанию владельца не режем разлёт: только защита от выброса из кучи)
static var wmax_limit := 80.0         # рад/с
static var limit_time := 4.0          # сколько секунд после смерти/пробуждения держим ограничение
static var wake_max := 6              # не больше стольких одновременно пробуждённых

class Entry:
	var actor
	var t0 := 0.0
	var calm := 0.0
	var frozen := false
	var freezing := false
	var pressure_t := -1.0
	var freezer
	var rids: Array[RID] = []
	var mid_air := 0.0

static var _inst: Node = null

var entries: Dictionary = {}          # actor -> Entry
var order: Array = []                 # актёры по времени смерти
var active_n := 0
var frozen_n := 0
var removed_n := 0
var woke_n := 0
var made_room_n := 0
var peak_active := 0
var freeze_dev_max := 0.0   # макс. смещение кости при заморозке (м), контроль точности позы
var _acc := 0.0
var _now := 0.0
var _cam_check := 0.0

## Общий менеджер на сцену, создаётся при первом обращении.
static func of(tree: SceneTree) -> Node:
	if _inst and is_instance_valid(_inst) and _inst.is_inside_tree() and _inst.get_tree() == tree:
		return _inst
	var m = tree.get_first_node_in_group("body_manager")
	if m == null:
		m = (load("res://scripts/actors/body_manager.gd") as GDScript).new()
		m.name = "BodyManager"
		m.add_to_group("body_manager")
		tree.current_scene.add_child(m)
	_inst = m
	return m

## Рэгдолл начинается внутри уже лежащих тел (смерть стоя на куче, или клип смерти доиграл поверх трупов):
## физика выталкивала бы такое тело на сотни м/с. Поднимаем все кости над самым высоким трупом под ними.
## Вызывать сразу после physical_bones_start_simulation(), до первого шага физики.
func make_room(a) -> void:
	var space = a.get_world_3d().direct_space_state
	var lift := 0.0
	for hb in a.hitboxes:
		var p: Vector3 = (hb as Node3D).global_position
		var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 2.2, 0), p + Vector3(0, -0.6, 0), LAYER)
		var ex: Array[RID] = []   # собираем целиком: q.exclude.append() правит копию свойства и теряет исключения
		for other in a.hitboxes: ex.append(other.get_rid())
		q.exclude = ex
		var r: Dictionary = space.intersect_ray(q)
		if r.is_empty(): continue
		lift = maxf(lift, (r.position as Vector3).y + 0.14 - p.y)
	if lift > 0.02:
		lift = minf(lift, 2.5)
		for hb in a.hitboxes:
			(hb as Node3D).global_position += Vector3(0, lift, 0)
		made_room_n += 1

## Новый труп: включаем столкновения тело–тело и ставим на учёт.
func track(a) -> void:
	if entries.has(a): return
	var e := Entry.new()
	e.actor = a
	e.t0 = _now
	for hb in a.hitboxes: e.rids.append(hb.get_rid())
	if enabled:
		_setup_collisions(a)
	e.freezer = Freezer.new()
	e.freezer.name = "RagdollFreezer"
	# поза снимается в обновлении скелета (кадр process), применяем сразу после него, до следующего шага физики
	e.freezer.captured.connect(_apply_freeze.bind(e), CONNECT_DEFERRED)
	a.skel.add_child(e.freezer)
	entries[a] = e
	order.append(a)
	active_n += 1
	peak_active = maxi(peak_active, active_n)
	a.tree_exiting.connect(_on_actor_gone.bind(a), CONNECT_ONE_SHOT)

func _setup_collisions(a) -> void:
	var hbs: Array = a.hitboxes
	for i in hbs.size():
		var hb: PhysicalBone3D = hbs[i]
		hb.collision_layer = LAYER
		hb.collision_mask = WORLD_MASK | LAYER
		for j in range(i + 1, hbs.size()):
			hb.add_collision_exception_with(hbs[j])

func _on_actor_gone(a) -> void:
	var e: Entry = entries.get(a)
	if e == null: return
	if e.frozen: frozen_n -= 1
	else: active_n -= 1
	entries.erase(a)
	order.erase(a)

func is_frozen(a) -> bool:
	var e: Entry = entries.get(a)
	return e != null and e.frozen

func _physics_process(dt: float) -> void:
	_now += dt
	_clamp_young()
	_acc += dt
	if _acc < 0.1: return
	var step := _acc
	_acc = 0.0
	# оценить активные
	var over := maxi(0, active_n - max_active)
	var active_idx := 0
	for a in order:
		var e: Entry = entries[a]
		if e.frozen: continue
		var tier := 0                          # давление лимита: 1 — самые старые сверх лимита, 2 — сверх двойного
		if active_idx < over: tier = 2 if over > max_active else 1
		active_idx += 1
		if e.freezing: continue
		_judge(e, step, tier)
	# лимит числа трупов
	if order.size() > max_corpses:
		_cam_check += step
		if _cam_check > 0.5:
			_cam_check = 0.0
			_cull()

func _clamp_young() -> void:
	var v2 := vmax_limit * vmax_limit
	var w2 := wmax_limit * wmax_limit
	for a in order:
		var e: Entry = entries[a]
		if e.frozen or _now - e.t0 > limit_time or not is_instance_valid(a): continue
		for hb in a.hitboxes:
			var lv: Vector3 = hb.linear_velocity
			if lv.length_squared() > v2: hb.linear_velocity = lv.limit_length(vmax_limit)
			var av: Vector3 = hb.angular_velocity
			if av.length_squared() > w2: hb.angular_velocity = av.limit_length(wmax_limit)

func _judge(e: Entry, step: float, tier: int) -> void:
	var a = e.actor
	if not is_instance_valid(a) or a.hitboxes.is_empty(): return
	var age := _now - e.t0
	var pressured := tier > 0
	if pressured and e.pressure_t < 0.0:
		e.pressure_t = _now
		for hb in a.hitboxes:      # успокоить: быстрее гасим движение
			hb.linear_damp = 1.2
			hb.angular_damp = 5.0
	var vmax := 0.0
	var wmax := 0.0
	var asleep := true
	for i in a.hitboxes.size():
		var hb: PhysicalBone3D = a.hitboxes[i]
		vmax = maxf(vmax, hb.linear_velocity.length())
		wmax = maxf(wmax, hb.angular_velocity.length())
		if asleep and not PhysicsServer3D.body_get_state(e.rids[i], PhysicsServer3D.BODY_STATE_SLEEPING):
			asleep = false
	var cs := calm_speed
	var cw := calm_ang
	var need_t := calm_time
	var min_a := min_age
	if pressured:
		cs = 0.6; cw = 2.5; need_t = 0.15; min_a = pressure_age
		if tier == 2:                  # лавина смертей: дольше ждать нельзя, замораживаем «на лету», но с опорой
			cs = 1.5; cw = 5.0; need_t = 0.05; min_a = 0.5
	if asleep or (vmax < cs and wmax < cw):
		e.calm += step
	else:
		e.calm = 0.0
	var go := false
	if age >= min_a and e.calm >= need_t: go = true
	elif age >= max_age and vmax < 1.0: go = true
	elif age >= hard_age: go = true
	elif pressured and _now - e.pressure_t >= pressure_hard and (vmax < 2.0 or _now - e.pressure_t >= pressure_hard + 2.0): go = true
	if not go: return
	# в воздухе не замораживаем (падает с лестницы, с люка), пока не упадёт — но недолго
	if _in_air(a, e) and e.mid_air < 12.0:
		e.mid_air += step
		return
	_begin_freeze(e)

## Есть ли опора под тазом (мир или другие тела), не считая собственных костей.
func _in_air(a, e: Entry) -> bool:
	var p: Vector3 = (a.hitboxes[0] as Node3D).global_position
	var q := PhysicsRayQueryParameters3D.create(p, p + Vector3(0, -0.7, 0), WORLD_MASK | LAYER)
	q.exclude = e.rids
	return a.get_world_3d().direct_space_state.intersect_ray(q).is_empty()

func _begin_freeze(e: Entry) -> void:
	e.freezing = true
	e.freezer.watch = e.actor.hitboxes
	e.freezer.arm()

func _apply_freeze(e: Entry) -> void:
	var a = e.actor
	e.freezing = false
	if not is_instance_valid(a) or e.frozen or e.freezer.pose.is_empty(): return
	var skel: Skeleton3D = a.skel
	a.sim.physical_bones_stop_simulation()
	for i in e.freezer.pose.size():
		skel.set_bone_pose(i, e.freezer.pose[i])
	a.fx.active = false
	a.fx_late.active = false
	e.freezer.active = false
	skel.advance(0.0)                       # один раз применить позу, кости-хитбоксы встанут по ней
	skel.modifier_callback_mode_process = Skeleton3D.MODIFIER_CALLBACK_MODE_PROCESS_MANUAL
	for hb in a.hitboxes:
		hb.collision_layer = LAYER
		hb.collision_mask = LAYER           # кинематика: на неё ложатся новые тела, выпавшее оружие и обломки (тот же слой)
	var dev := 0.0
	var worst := -1
	for i in a.hitboxes.size():   # кости-хитбоксы должны встать туда, где их оставила физика
		var di: float = ((a.hitboxes[i] as Node3D).global_position - e.freezer.watch_pos[i]).length()
		if di > dev: dev = di; worst = i
	freeze_dev_max = maxf(freeze_dev_max, dev)
	if dev > 0.05 and OS.is_debug_build() and OS.get_cmdline_user_args().has("--bmlog"):
		print("[bm] dev %.0f mm bone %d age %.1f pressure %.1f" % [dev * 1000.0, worst, _now - e.t0, e.pressure_t])
	e.frozen = true
	e.calm = 0.0
	frozen_n += 1
	active_n -= 1
	a.set("frozen", true)

## Оба вида обломков стены проходят через School._track().
func watch_debris(piece: RigidBody3D) -> void:
	if not enabled: return
	piece.max_contacts_reported = 8
	piece.contact_monitor = true
	piece.body_entered.connect(_on_debris_contact.bind(piece))

func _on_debris_contact(body: Node, piece: RigidBody3D) -> void:
	if not body is Hitbox or not is_frozen(body.actor): return
	# После удара сам обломок уже мог остановиться. Jolt хранит скорость точки до удара.
	var state := PhysicsServer3D.body_get_direct_state(piece.get_rid())
	for i in state.get_contact_count():
		if state.get_contact_collider_object(i) != body: continue
		if state.get_contact_local_normal(i).y <= 0.0: continue
		if state.get_contact_local_velocity_at_position(i).y < -0.5:
			wake.call_deferred(body.actor)  # меняем режим костей после обработки контактов
			return

## Разбудить замороженное тело (попадание, взрыв, обломок). impulse — на кость at (может быть null).
## Возвращает false, если разбудить нельзя (лимит) — тогда считайте, что тело «твёрдое».
func wake(a, hb: PhysicalBone3D = null, impulse := Vector3.ZERO, at_pos := Vector3.ZERO, force := false) -> bool:
	var e: Entry = entries.get(a)
	if e == null: return false
	if not e.frozen:
		if hb and impulse != Vector3.ZERO: hb.apply_impulse(impulse, at_pos - hb.global_position)
		return true
	var woken := 0
	for o in order:
		var oe: Entry = entries[o]
		if not oe.frozen and _now - oe.t0 < 2.0: woken += 1
	if woken >= wake_max and not force: return false
	var skel: Skeleton3D = a.skel
	skel.modifier_callback_mode_process = Skeleton3D.MODIFIER_CALLBACK_MODE_PROCESS_IDLE
	e.freezer.active = true
	a.fx.active = true
	a.fx_late.active = true
	a.sim.physical_bones_start_simulation()
	for hb2 in a.hitboxes:
		hb2.collision_layer = LAYER
		hb2.collision_mask = WORLD_MASK | LAYER
		hb2.linear_damp = 0.15
		hb2.angular_damp = 2.0
	e.frozen = false
	e.freezing = false
	e.calm = 0.0
	e.t0 = _now
	e.pressure_t = -1.0
	e.mid_air = 0.0
	frozen_n -= 1
	active_n += 1
	peak_active = maxi(peak_active, active_n)
	woke_n += 1
	a.set("frozen", false)
	if hb and impulse != Vector3.ZERO:
		hb.apply_impulse(impulse, at_pos - hb.global_position)
	return true

## Взрыв: будит замороженных рядом и толкает всех (в радиусе), даже спящих.
func blast(pos: Vector3, radius: float, strength: float) -> void:
	for a in order.duplicate():
		if not is_instance_valid(a): continue
		var p: Vector3 = (a.hitboxes[0] as Node3D).global_position
		var d := p.distance_to(pos)
		if d > radius: continue
		var k := 1.0 - d / radius
		var dir := ((p - pos) * Vector3(1, 0, 1)).normalized() + Vector3(0, 0.6, 0)
		wake(a, null, Vector3.ZERO, Vector3.ZERO, true)
		for hb in a.hitboxes:
			hb.apply_central_impulse(dir.normalized() * strength * k * hb.mass * 0.6)

## Старейшие замороженные трупы вне поля зрения камеры уходят, пока не сравняется с max_corpses.
func _cull() -> void:
	var cam := get_viewport().get_camera_3d()
	for a in order.duplicate():
		if order.size() <= max_corpses: break
		var e: Entry = entries[a]
		if not e.frozen: continue
		if cam:
			var p: Vector3 = (a.hitboxes[0] as Node3D).global_position
			if cam.is_position_in_frustum(p) and cam.global_position.distance_to(p) < 60.0: continue
		removed_n += 1
		a.queue_free()
		_on_actor_gone(a)

func stats() -> Dictionary:
	return {"active": active_n, "frozen": frozen_n, "removed": removed_n, "woke": woke_n, "peak_active": peak_active, "lifted": made_room_n, "freeze_dev_mm": snappedf(freeze_dev_max * 1000.0, 0.1)}
