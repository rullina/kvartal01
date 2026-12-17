extends CharacterBody3D
## Игрок от первого лица. Параметры перенесены из kvartal-12:
## шаг 3.48 м/с, бег 6, с прицелом 2.15, прыжок 4.65, гравитация 12.2,
## глаза на 1.59 м, присед опускает на 0.58 м. Клавиши по физическим кнопкам,
## поэтому работают и в русской раскладке.

signal weapon_changed(id: String)
signal damaged(amount: float)
signal downed

const Footsteps := preload("res://scripts/sound/footsteps.gd")
const MAX_HP := 100.0
var hp := MAX_HP
var is_downed := false
var invulnerable := false
var hurt_kick := 0.0
var hit_direction := Vector3.ZERO
var _hurt_time := 0.0

const WALK := 3.48
const RUN := 6.0
const AIM_WALK := 2.15
const JUMP := 4.65
const GRAVITY := 12.2
const EYE := 1.59
const CROUCH_DROP := 0.58
const HEIGHT := 1.74
const SENS := 0.00212

var yaw := 0.0
var pitch := 0.0
var crouch := 0.0
var prone := 0.0           # 0 стоим/присели … 1 лежим (клавиша Z)
var prone_wanted := false
const PRONE_DROP := 1.18   # глаза лёжа на 0.41 м
const PRONE_HEIGHT := 0.62
var bob := 0.0
var steps := 0.0
var walk_acc := 0.0
var aim := false
var held := false
var zoom := 0.0
var slow := false
var controls_enabled := true
var run_cap := 1.0          # 1 — бег как обычно, меньше — ограничен (сцена школы), 0 — бега нет

var head: Node3D
var cam: Camera3D
var holder: Node3D
var weapons := {}
var current: Node = null
var shape: CollisionShape3D
var ladder: Area3D = null      # пожарная лестница, в зоне которой стоим
var climbing := false
var in_hatch := false
var _wait_space_release := false
var inspecting := false
var _exit_t := -1.0
var _exit_from := Vector3.ZERO

func _ready() -> void:
	add_to_group("player")
	collision_layer = 1 << 3  # слой 4: игрок
	collision_mask = 1 | (1 << 2)  # мир и техника
	shape = CollisionShape3D.new()
	var cap := CapsuleShape3D.new(); cap.radius = 0.29; cap.height = HEIGHT
	shape.shape = cap; shape.position.y = HEIGHT * 0.5
	add_child(shape)
	head = Node3D.new(); head.position.y = EYE; add_child(head)
	cam = Camera3D.new(); cam.near = 0.03; cam.far = 1500; cam.fov = 62
	cam.doppler_tracking = Camera3D.DOPPLER_TRACKING_PHYSICS_STEP
	head.add_child(cam); cam.current = true
	holder = Node3D.new(); cam.add_child(holder)
	floor_snap_length = 0.3
	floor_max_angle = deg_to_rad(50)
	add_child(PlayerBody.new())   # ноги и тень (scripts/weapons/body.gd)

func give_weapon(id: String, w: Node) -> void:
	weapons[id] = w
	w.player = self
	holder.add_child(w)
	w.visible = false
	if current == null: select(id)

func select(id: String) -> void:
	if not weapons.has(id) or (current != null and current.id == id): return
	if current: current.on_holster()
	current = weapons[id]
	current.on_draw()
	held = false; aim = false
	for k in weapons: weapons[k].visible = (weapons[k] == current)
	weapon_changed.emit(id)

## Урон игроку (пули полиции, взрывы). Как damagePlayer в kvartal-12.
func damage(amount: float, origin := Vector3.INF) -> void:
	if invulnerable or is_downed or amount <= 0.0: return
	amount = minf(hp, amount)
	hp -= amount
	hit_direction = (origin - global_position).normalized() if origin.is_finite() else Vector3.ZERO
	if Settings.shake:
		hurt_kick = minf(0.048, hurt_kick + 0.009 + minf(amount, 40.0) * 0.0009)
		_hurt_time = 0.0
	Sfx.hurt(amount)
	damaged.emit(amount)
	if hp <= 0.0:
		is_downed = true
		controls_enabled = false
		held = false; aim = false
		downed.emit()

## Ударная волна (взрыв машины, вертолёта): 35·(1−d/9.5) как в kvartal-12, радиус растёт с power.
func apply_blast(pos: Vector3, power: float) -> void:
	var r: float = 9.5 * max(power, 0.1)
	var d := (global_position + Vector3(0, 1.0, 0)).distance_to(pos)
	if d < r:
		damage(round(35.0 * power * (1.0 - d / r)), pos)
	if Settings.shake:
		hurt_kick = minf(0.048, hurt_kick + 0.02 * clampf(1.0 - d / (r * 2.0), 0.0, 1.0))

func bullet_hit(info: Dictionary) -> bool:
	if info.source in ["rifle", "mg", "yarik"]: return true
	# в присяде пули выше головы пролетают мимо (как в оригинале)
	var head_y := global_position.y + 1.75 - CROUCH_DROP * crouch - (1.75 - 0.5) * prone
	if info.position.y > head_y: return true
	var incoming: Vector3 = info.get("velocity", Vector3.ZERO)
	damage(info.damage, global_position - incoming)
	return true

## Повернуть взгляд на точку (катсцены).
func look_at_point(p: Vector3) -> void:
	var d := p - cam.global_position
	yaw = atan2(-d.x, -d.z)
	pitch = atan2(d.y, Vector2(d.x, d.z).length())

func view_scale() -> float:
	if not current: return 1.0
	return tan(deg_to_rad(current.view_angle(zoom) * 0.5)) / tan(deg_to_rad(31.0))

func _unhandled_input(e: InputEvent) -> void:
	if not controls_enabled: return
	if e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		var motion: Vector2 = e.screen_relative * Settings.mouse_factor() * SENS * view_scale()
		yaw -= motion.x
		pitch = clamp(pitch - motion.y, -1.46, 1.43)
		if current: current.add_sway(e.relative)
	elif e is InputEventMouseButton:
		if Input.mouse_mode != Input.MOUSE_MODE_CAPTURED:
			if e.pressed: Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
			return
		if inspecting: return
		if e.button_index == MOUSE_BUTTON_LEFT:
			held = e.pressed
			if e.pressed and current: current.trigger()
		elif e.button_index == MOUSE_BUTTON_RIGHT:
			aim = e.pressed
	elif e is InputEventKey and e.pressed and not e.echo:
		match Settings.code(e):
			KEY_1: select("rifle")
			KEY_2: select("mg")
			KEY_3: select("rpg")
			KEY_4: select("ak")
			KEY_5: select("pm")
			KEY_Z: toggle_prone()
			KEY_R:
				if current and current.has_method("reload"): current.reload()
			KEY_Q:
				if OS.is_debug_build():
					slow = not slow
					Engine.time_scale = 0.25 if slow else 1.0
					Sfx.play("slow", -4.0)

func toggle_prone() -> void:
	if climbing or in_hatch or not controls_enabled: return
	if not prone_wanted and not is_on_floor(): return
	set_prone(not prone_wanted)

func set_prone(on: bool) -> void:
	prone_wanted = on

func _capsule_height() -> float:
	var h := HEIGHT - CROUCH_DROP * crouch
	return lerpf(h, PRONE_HEIGHT, prone)

func _apply_capsule() -> void:
	var capsule := shape.shape as CapsuleShape3D
	capsule.height = _capsule_height()
	shape.position.y = capsule.height * 0.5

func _update_prone(dt: float) -> void:
	var goal := 1.0 if prone_wanted else 0.0
	if prone == goal: return
	var next := lerpf(prone, goal, 1.0 - exp(-dt * 6.0))
	if absf(next - goal) < 0.002: next = goal
	if next < prone:
		# вставать можно, только если над головой есть место
		var hit := KinematicCollision3D.new()
		var rise := (HEIGHT - PRONE_HEIGHT) * (prone - next) + 0.05
		if test_move(global_transform, Vector3.UP * rise, hit) and hit.get_normal().y < -0.01:
			return
	prone = next
	_apply_capsule()

func _update_crouch(wanted: bool, dt: float) -> void:
	var goal := 1.0 if wanted else 0.0
	if crouch == goal: return
	var next := lerpf(crouch, goal, 1.0 - exp(-dt * 12.0))
	if absf(next - goal) < 0.001: next = goal
	# Перед выпрямлением проверяем верхнюю полусферу капсулы на всём пути.
	if next < crouch:
		var hit := KinematicCollision3D.new()
		if test_move(global_transform, Vector3.UP * CROUCH_DROP * crouch, hit) and hit.get_normal().y < -0.01:
			return
	crouch = next
	_apply_capsule()

## Пробел, которым пропустили катсцену, не должен стать прыжком в первом же кадре.
func block_held_jump() -> void:
	_wait_space_release = Settings.held(KEY_SPACE)

func _physics_process(dt: float) -> void:
	if in_hatch: return
	var jump := Settings.held(KEY_SPACE)
	if not jump: _wait_space_release = false
	var real_dt := dt / Engine.time_scale
	# Обзор стрелками (как в оригинале)
	var turn := real_dt * view_scale() if controls_enabled else 0.0
	yaw += (float(Settings.held(KEY_LEFT)) - float(Settings.held(KEY_RIGHT))) * turn * 1.54
	pitch = clamp(pitch + (float(Settings.held(KEY_UP)) - float(Settings.held(KEY_DOWN))) * turn * 1.25, -1.46, 1.43)
	var want_aim := aim and current != null and controls_enabled
	zoom = lerp(zoom, 1.0 if want_aim else 0.0, 1.0 - exp(-real_dt * (6.6 if want_aim else 10.0)))
	var want_crouch := controls_enabled and (Settings.held(KEY_CTRL) or Settings.held(KEY_C)) and is_on_floor()
	if prone_wanted and want_crouch: want_crouch = false
	_update_crouch(want_crouch, real_dt)
	_update_prone(real_dt)

	if _ladder_step(dt): return
	var input := Vector3.ZERO
	if controls_enabled:
		input.x = float(Settings.held(KEY_D)) - float(Settings.held(KEY_A))
		input.z = float(Settings.held(KEY_S)) - float(Settings.held(KEY_W))
	var run := Settings.held(KEY_SHIFT) and prone < 0.2
	var spd := AIM_WALK if aim else (lerpf(WALK, RUN, run_cap) if run else WALK)
	spd *= lerp(1.0, 0.55, crouch)
	spd *= lerp(1.0, 0.3, prone)
	var wish := input.normalized().rotated(Vector3.UP, yaw) * spd
	var k := 1.0 - pow(0.85, dt * 60.0)
	velocity.x = lerp(velocity.x, wish.x, k)
	velocity.z = lerp(velocity.z, wish.z, k)
	if is_on_floor():
		if controls_enabled and jump and not _wait_space_release and crouch < 0.5 and prone < 0.3:
			velocity.y = JUMP
	else:
		velocity.y -= GRAVITY * dt
	var was_air := not is_on_floor()
	var fall_v := velocity.y
	_step_up(wish)
	move_and_slide()
	preload("res://scripts/school/furniture_physics.gd").push(self, wish, dt)
	if was_air and is_on_floor() and fall_v < -3.0:
		Sfx.play("land", -4.0)

	var hspeed := Vector2(velocity.x, velocity.z).length()
	bob = lerp(bob, hspeed / 4.0 if is_on_floor() else 0.0, 1.0 - pow(0.91, dt * 60.0))
	var stride := dt * hspeed
	steps += stride * 2.48
	if is_on_floor():
		walk_acc += stride
		if walk_acc >= (1.8 if run and not aim else 1.42) * (1.0 + prone * 1.2):
			walk_acc = 0.0
			Sfx.play(Footsteps.clip(Footsteps.ground(self)), Footsteps.volume_db(run and not aim, crouch, prone))

	if held and current and controls_enabled: current.hold()

## Пороги, плинтусы, обломки и кромки до STEP_H проходятся сами (свод 5.3): CharacterBody3D иначе упирается в уступ
## выше пары сантиметров. Если шагу вперёд мешает вертикальная преграда, а над ней и впереди место есть, ставим игрока
## на верх уступа сразу (иначе привязка к полу тянула бы обратно), а камеру опускаем на высоту подъёма и плавно возвращаем.
const STEP_H := 0.3
const STEP_EASE := 2.6   # м/с, как быстро камера догоняет подъём
var step_ease := 0.0

func _step_up(wish: Vector3) -> void:
	if not is_on_floor() or velocity.y > 0.5 or prone > 0.2 or wish.length() < 0.3: return
	var dir := wish.normalized() * 0.2
	var hit := KinematicCollision3D.new()
	if not test_move(global_transform, dir, hit, 0.001, false, 2): return
	if hit.get_normal().y > 0.7: return                   # пологий склон проходится по floor_max_angle
	if test_move(global_transform, Vector3.UP * STEP_H): return   # над головой низкий потолок
	var over := global_transform; over.origin.y += STEP_H
	if test_move(over, dir): return                       # преграда выше STEP_H
	over.origin += dir
	var down := KinematicCollision3D.new()
	if not test_move(over, Vector3.DOWN * STEP_H, down, 0.001, false, 1): return   # за кромкой пусто
	if down.get_normal().y < 0.7: return
	var rise := STEP_H - down.get_travel().length()
	if rise < 0.02: return
	global_position.y += rise + 0.004
	step_ease -= rise

## Лестница (группа "ladder", meta bottom/top/exit): W — вверх, S — вниз, наверху — выход на крышу.
func _ladder_step(dt: float) -> bool:
	if _exit_t >= 0.0:
		_exit_t += dt / 0.55
		var ex: Vector3 = ladder.get_meta("exit")
		var k := smoothstep(0.0, 1.0, min(_exit_t, 1.0))
		global_position = _exit_from.lerp(ex, k) + Vector3(0, sin(k * PI) * 0.35, 0)
		if _exit_t >= 1.0: _exit_t = -1.0; climbing = false; velocity = Vector3.ZERO
		return true
	ladder = null
	for a in get_tree().get_nodes_in_group("ladder"):
		if a is Area3D and (a as Area3D).overlaps_body(self): ladder = a
	if ladder == null or not controls_enabled:
		climbing = false
		return false
	var up := Settings.held(KEY_W)
	var down := Settings.held(KEY_S)
	var bottom: Vector3 = ladder.get_meta("bottom")
	var top: Vector3 = ladder.get_meta("top")
	if not climbing:
		var face: Vector3 = ladder.get_meta("facing", Vector3.FORWARD)
		var look := Vector3(-sin(yaw), 0, -cos(yaw))
		if up and look.dot(face) > 0.3: climbing = true
		else: return false
	var y := global_position.y
	var dir := float(up) - float(down)
	y = clamp(y + dir * 2.3 * dt, bottom.y, top.y)
	var hp := Vector3(bottom.x, 0, bottom.z).lerp(Vector3(top.x, 0, top.z), 0.35)
	global_position = Vector3(lerp(global_position.x, hp.x, 0.2), y, lerp(global_position.z, hp.z, 0.2))
	velocity = Vector3.ZERO
	if dir != 0.0:
		steps += dt * 6.0
		walk_acc += dt * 2.3
		if walk_acc > 0.61: walk_acc = 0.0; Sfx.play("rung%d" % randi_range(0, 1), -6.0)
	if y >= top.y - 0.01 and up:
		_exit_t = 0.0; _exit_from = global_position
	elif y <= bottom.y + 0.01 and down:
		climbing = false
	return true

func _process(dt: float) -> void:
	step_ease = move_toward(step_ease, 0.0, STEP_EASE * dt)
	head.position.y = EYE - CROUCH_DROP * crouch - PRONE_DROP * prone + (sin(steps * 2.0) * bob * 0.026 if Settings.bob else 0.0) + step_ease
	var kick: Vector2 = current.view_kick() if current else Vector2.ZERO
	head.rotation = Vector3(0, yaw, 0)
	holder.visible = not is_downed and not inspecting
	var real_dt := dt / maxf(0.001, Engine.time_scale)
	_hurt_time += real_dt
	hurt_kick = hurt_kick * exp(-13.0 * real_dt) if Settings.shake else 0.0
	var pitch_kick := hurt_kick * cos(_hurt_time * 39.0)
	var roll_kick := hurt_kick * 0.65 * sin(_hurt_time * 54.0)
	cam.rotation = Vector3(pitch + kick.x + pitch_kick, 0, kick.y + roll_kick)
	var screen := get_viewport().get_visible_rect().size
	cam.fov = Settings.vertical_fov(screen.aspect(), current.view_angle(zoom) if current else 62.0 - 22.0 * zoom)

func eye_transform() -> Transform3D:
	return cam.global_transform

func reset_to(t: Transform3D, look_yaw: float, look_pitch: float) -> void:
	global_transform = t
	yaw = look_yaw; pitch = look_pitch; velocity = Vector3.ZERO
	climbing = false; ladder = null; _exit_t = -1.0
