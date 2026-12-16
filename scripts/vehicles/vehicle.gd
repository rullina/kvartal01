class_name Vehicle
extends AnimatableBody3D
## Машина полиции: УАЗ ППС ("uaz") или броневик SWAT ("swat"). Слой коллизий 3, группа `vehicle`.
## Едет по точкам (сглаженная кривая, разгон/торможение), мигалки, сирена, фары, двери
## распахиваются на остановке. Попадания по мотору УАЗа: дым → огонь → взрыв (3 пули). SWAT бронирован: только искры и рикошет.
## Взрыв один (без вторичного), потом горящий остов ~46 с.
##
## API: configure(kind), drive_path(points), signal arrived, unload_points() -> Array[Vector3],
##      bullet_hit(info) -> bool, explode(), set_siren(on), signal exploded(vehicle).
## Вперёд = −Z (как в Godot). Позиция — точка на земле под центром машины.

signal arrived
signal exploded(vehicle: Vehicle)
signal engine_damaged(vehicle: Vehicle, hits: float)

const ENGINE_HITS := {"uaz": 3.0, "swat": 5.0}  # swat не используется: броня
const SPEED := {"uaz": 13.0, "swat": 11.0}
## Вес попадания по мотору от источника. Источники NPC машины не портят.
const HIT_WEIGHT := {"rifle": 1.0, "mg": 0.5}

@export var kind := "uaz"
@export var index := 0
@export var siren := true
@export var ground_snap := true
## Бронированный (SWAT): пули дают только искры и рикошет, машина не горит и не взрывается.
var armored := false

var cruise := 13.0
var accel := 6.0
var brake := 7.5
var engine_hits := 0.0
var is_exploded := false
var moving := false
var stopped := false
var speed := 0.0

var sway: Node3D
var pivot: Node3D
var parts: Dictionary
var curve: Curve3D
var dist := 0.0
var path_len := 0.0
var yaw := 0.0
var flash_clock := 0.0
var door_angle := 0.0
var pitch_v := 0.0
var pitch := 0.0
var wheel_spin := 0.0
var light_red: OmniLight3D
var light_blue: OmniLight3D
var glow_red: MeshInstance3D
var glow_blue: MeshInstance3D
var head_spot: SpotLight3D
var head_glows: Array = []
var smoke: VehBurner
var siren_p: AudioStreamPlayer3D
var engine_p := preload("res://scripts/sound/car/audio.gd").new()
# остов
var wreck_vy := 0.0
var wreck_hop := 0.0
var wreck_pitch := 0.0
var wreck_roll := 0.0

func _init() -> void:
	sync_to_physics = false

func _ready() -> void:
	add_to_group("vehicle")
	collision_layer = VehFx.LAYER_VEHICLE
	collision_mask = 0
	if parts.is_empty(): configure(kind)

## kind: "uaz" (патрульный УАЗ ППС) или "swat" (броневик).
func configure(k: String, idx := -1) -> void:
	if not parts.is_empty(): return
	kind = k
	if idx >= 0: index = idx
	cruise = SPEED.get(kind, 12.0)
	armored = kind == "swat"
	sway = Node3D.new(); add_child(sway)
	pivot = Node3D.new(); pivot.rotation.y = PI; sway.add_child(pivot)
	parts = VehModels.build_swat(pivot, index) if kind == "swat" else VehModels.build_uaz(pivot, index)
	VehModelSwap.apply(pivot, kind, parts)   # внешняя модель, если файл есть; иначе примитивы
	for hb in parts.hitboxes:
		var cs := CollisionShape3D.new(); var sh := BoxShape3D.new()
		sh.size = hb.max - hb.min
		cs.shape = sh
		var c: Vector3 = (hb.max + hb.min) * 0.5
		cs.position = Vector3(-c.x, c.y, -c.z)   # pivot повёрнут на 180°
		cs.set_meta("zone", hb.zone)
		add_child(cs)
	# мигалки
	light_red = _bar_light(Color(1, 0.12, 0.15), parts.bar_red)
	light_blue = _bar_light(Color(0.15, 0.4, 1.0), parts.bar_blue)
	glow_red = VehFx.glow_sprite(pivot, Color(1, 0.16, 0.22, 0.95), 3.8, parts.bar_red)
	glow_blue = VehFx.glow_sprite(pivot, Color(0.17, 0.55, 1, 0.95), 3.8, parts.bar_blue)
	# фары
	head_spot = SpotLight3D.new()
	head_spot.light_color = Color(1.0, 0.95, 0.85)
	head_spot.light_energy = 6.0; head_spot.spot_range = 32.0; head_spot.spot_angle = 32.0
	head_spot.spot_attenuation = 1.2
	head_spot.position = Vector3(0, 1.1, -2.2)
	head_spot.rotation.x = -0.08
	head_spot.shadow_enabled = false
	sway.add_child(head_spot)
	for hp in parts.head_pos:
		head_glows.append(VehFx.glow_sprite(pivot, Color(1, 0.94, 0.8, 0.5), 0.9, hp + Vector3(0, 0, 0.12)))
	# звук: сирена и мотор
	siren_p = _loop("siren", 2.0, 26.0)
	add_child(engine_p)
	set_siren(siren)

func _bar_light(c: Color, local: Vector3) -> OmniLight3D:
	var l := OmniLight3D.new()
	l.light_color = c; l.omni_range = 16.0; l.light_energy = 0.0
	l.shadow_enabled = false
	l.position = local + Vector3(0, 0.25, 0)
	pivot.add_child(l)
	return l

func _loop(name: String, db: float, unit: float) -> AudioStreamPlayer3D:
	var s: AudioStream = Sfx.get_stream(name)
	if s == null: return null
	if s is AudioStreamMP3:
		s = s.duplicate(); s.loop = true
	var p := AudioStreamPlayer3D.new()
	p.stream = s; p.volume_db = db; p.unit_size = unit; p.max_db = 3.0
	p.doppler_tracking = AudioStreamPlayer3D.DOPPLER_TRACKING_PHYSICS_STEP
	add_child(p)
	return p

func set_siren(on: bool) -> void:
	siren = on
	if siren_p == null: return
	if not is_inside_tree():
		siren_p.autoplay = on and not is_exploded
		return
	if on and not is_exploded:
		if not siren_p.playing: siren_p.play(randf() * 2.0)
	else:
		siren_p.stop()

## Ехать по точкам (мировые координаты, на земле). Последняя точка — место остановки.
## Скорость: cruise (м/с), торможение к концу. По приезде: тормоза, двери, сигнал arrived.
func drive_path(points: PackedVector3Array, cruise_speed := -1.0) -> void:
	if is_exploded or points.size() < 2: return
	if cruise_speed > 0.0: cruise = cruise_speed
	curve = Curve3D.new()
	curve.bake_interval = 0.5
	var n := points.size()
	for i in n:
		var p := points[i]
		var prev := points[maxi(0, i - 1)]; var nxt := points[mini(n - 1, i + 1)]
		var tan := (nxt - prev) * 0.25
		if i == 0 or i == n - 1: tan *= 0.5
		curve.add_point(p, -tan, tan)
	path_len = curve.get_baked_length()
	dist = 0.0
	speed = cruise * 0.6
	moving = true; stopped = false
	door_angle = 0.0
	global_position = points[0]
	var d := points[1] - points[0]
	yaw = atan2(-d.x, -d.z)
	rotation = Vector3(0, yaw, 0)
	engine_p.start(kind)

## Поставить машину без движения (точка, курс в радианах: 0 = смотрит в −Z).
func park(at: Vector3, heading: float) -> void:
	global_position = at; yaw = heading; rotation = Vector3(0, yaw, 0)
	moving = false; stopped = true; speed = 0.0

## Где высаживаются люди (мировые точки у дверей, на земле).
func unload_points() -> Array[Vector3]:
	var out: Array[Vector3] = []
	for p in parts.get("unload", []):
		out.append(pivot.to_global(p) * Vector3(1, 0, 1) + Vector3(0, global_position.y, 0))
	return out

## Мировая точка мотора (для эффектов).
func engine_point() -> Vector3:
	return pivot.to_global(parts.engine)

func _physics_process(dt: float) -> void:
	flash_clock += dt
	if is_exploded:
		_wreck(dt); return
	if moving: _drive(dt)
	_lights(dt)
	_doors(dt)
	engine_p.route(speed, dt)

func _drive(dt: float) -> void:
	var left := path_len - dist
	var v_stop := sqrt(maxf(0.0, 2.0 * brake * left))
	var target := minf(cruise, v_stop)
	if speed < target: speed = minf(target, speed + accel * dt)
	else: speed = maxf(target, speed - brake * 1.4 * dt)
	var prev_speed := speed
	dist = minf(path_len, dist + speed * dt)
	var p := curve.sample_baked(dist, true)
	var ahead := curve.sample_baked(minf(path_len, dist + 2.0), true)
	if ground_snap:
		p.y = VehFx.ground_y(get_world_3d(), p, p.y, [get_rid()])
	var dir := ahead - curve.sample_baked(maxf(0.0, dist - 0.5), true)
	if Vector2(dir.x, dir.z).length() > 0.05:
		var want := atan2(-dir.x, -dir.z)
		yaw = lerp_angle(yaw, want, 1.0 - exp(-dt * 6.0))
	global_transform = Transform3D(Basis(Vector3.UP, yaw), p)
	wheel_spin += speed * dt / parts.wheel_r
	for w in parts.wheels: (w as Node3D).rotation.x = wheel_spin
	for w in parts.get("wheels_glb", []): (w as Node3D).rotation.x = wheel_spin
	# клевок носом при торможении (нос в −Z: отрицательный поворот по X опускает нос)
	var decel := (prev_speed - speed) / maxf(dt, 1e-4)
	pitch_v += (-(clampf(decel, -3, 8) * 0.004) - pitch) * 40.0 * dt
	pitch_v *= exp(-dt * 6.0)
	pitch += pitch_v * dt
	if left < 0.05 or (speed < 0.05 and left < 1.0):
		_stop()

func _stop() -> void:
	moving = false; stopped = true; speed = 0.0
	engine_p.mechanics.door(engine_p, Vector3(-1.0, 1.0, -0.1), false)
	pitch_v -= 0.25
	arrived.emit()

func _lights(_dt: float) -> void:
	var strobe := int(floor((flash_clock + index * 0.23) * 11.0)) % 2 == 0
	var pulse := 0.35 + 0.65 * absf(sin((flash_clock + index * 0.15) * 22.0))
	glow_red.visible = strobe; glow_blue.visible = not strobe
	(glow_red.material_override as StandardMaterial3D).albedo_color.a = 0.9 * pulse
	(glow_blue.material_override as StandardMaterial3D).albedo_color.a = 0.9 * pulse
	light_red.light_energy = 5.0 * pulse if strobe else 0.0
	light_blue.light_energy = 0.0 if strobe else 6.0 * pulse
	(parts.mat_red as StandardMaterial3D).emission_energy_multiplier = 6.0 if strobe else 0.3
	(parts.mat_blue as StandardMaterial3D).emission_energy_multiplier = 0.3 if strobe else 6.0
	sway.rotation.x = pitch

func _doors(dt: float) -> void:
	var want: float = parts.door_open if stopped else 0.0
	door_angle = move_toward(door_angle, want, dt * 2.2)
	for d in parts.doors:
		(d.hinge as Node3D).rotation.y = d.side * door_angle * (1.0 if kind == "swat" else 1.0)

## Попадание пули (вызывает Ballistics). Мотор: дым → огонь → взрыв.
func bullet_hit(info: Dictionary) -> bool:
	if is_exploded: return false
	var w: float = HIT_WEIGHT.get(info.get("source", ""), 0.0)
	var owner_id := shape_find_owner(info.get("shape", 0))
	var zone := "body"
	if owner_id >= 0:
		var cs := shape_owner_get_owner(owner_id)
		if cs: zone = cs.get_meta("zone", "body")
	info["zone"] = zone
	if armored:
		# броня: искры и рикошет, без урона (по ТЗ SWAT не взрывается)
		Sfx.play_at("metal", info.position, -3.0)
		var n: Vector3 = info.get("normal", Vector3.UP)
		VehFx.burst(get_parent(), info.position, {amount = 12, life = 0.4, rand = 0.5, mat = "spark",
			size = 0.1, grow = [1.0, 0.5], vel = [3.0, 9.0], spread = 55, dir = n,
			gravity = Vector3(0, -9.8, 0), scale_min = 0.5,
			ramp = VehFx.gradient([[0, Color(1, 0.9, 0.6, 1)], [1, Color(1, 0.4, 0.1, 0)]])})
		return true
	if zone == "engine" and w > 0.0:
		info["is_target"] = true
		engine_hits += w
		engine_damaged.emit(self, engine_hits)
		Sfx.play_at("metal", info.position, -2.0)
		_engine_smoke()
		VehFx.burst(get_parent(), info.position, {amount = 6, life = 1.2, mat = "smoke", size = 1.0,
			grow = [0.6, 2.0], vel = [1.0, 2.5], spread = 40,
			ramp = VehFx.gradient([[0, Color(0.3, 0.3, 0.32, 0.7)], [1, Color(0.3, 0.3, 0.32, 0)]])})
		if engine_hits >= ENGINE_HITS.get(kind, 3.0):
			explode()
			return true
	else:
		Sfx.play_at("metal", info.position, -9.0)
	return false

func _engine_smoke() -> void:
	if smoke == null:
		smoke = VehBurner.new()
		smoke.size = 0.7; smoke.spread_radius = 0.25
		sway.add_child(smoke)
		smoke.position = Vector3(0, 1.4, -absf(parts.engine.z))
	var k: float = engine_hits / ENGINE_HITS.get(kind, 3.0)
	smoke.set_levels(0.35 + 0.5 * k, 0.6 if engine_hits >= 2.0 else 0.0, 0.3 + 0.5 * k)

## Взрыв машины (один раз): огненный шар, ударная волна, капот/двери/колёса летят, остов горит.
func explode(force := false) -> void:
	if is_exploded or (armored and not force): return
	is_exploded = true
	moving = false; stopped = true; speed = 0.0
	var eng := engine_point()
	var P := 1.35 if kind == "uaz" else 1.6
	Explosion.spawn(get_parent(), eng + Vector3(0, 0.3, 0), P)
	# обугливание
	var charred := Color(0.12, 0.115, 0.11)
	for m in parts.char_mats:
		var sm: StandardMaterial3D = m
		sm.albedo_color = charred; sm.metallic = 0.0; sm.roughness = 1.0
	if parts.has("glb"):
		var cm := StandardMaterial3D.new(); cm.albedo_color = Color(0.1, 0.095, 0.09); cm.roughness = 1.0
		VehModelSwap.char_model(parts.glb, cm)
	(parts.glass_mat as StandardMaterial3D).albedo_color = Color(0.05, 0.05, 0.05, 0.25)
	for m in [parts.head_mat, parts.tail_mat, parts.mat_red, parts.mat_blue]:
		var sm: StandardMaterial3D = m
		sm.emission_enabled = false; sm.albedo_color = Color(0.1, 0.09, 0.09)
	for l in parts.labels: (l as Label3D).modulate = Color(0.15, 0.14, 0.13)
	for g in head_glows: (g as Node3D).visible = false
	glow_red.visible = false; glow_blue.visible = false
	light_red.visible = false; light_blue.visible = false; head_spot.visible = false
	set_siren(false)
	engine_p.silence()
	var scrap: StandardMaterial3D = parts.char_mats[0]
	var root := get_parent()
	# капот улетает вверх, кувыркаясь, горит
	var hood: Node3D = parts.hood
	hood.visible = false
	VehDebris.spawn(root, eng + Vector3(0, 0.4, 0), parts.hood_size, scrap,
		Vector3(randf_range(-4, 4), randf_range(12.5, 17), randf_range(-4, 4)),
		Vector3(randf_range(6, 12), randf_range(4, 9), randf_range(5, 10)), 12.0, 4.0)
	# двери и два колеса
	var b := global_transform.basis
	for i in parts.doors.size():
		var d: Dictionary = parts.doors[i]
		var hinge: Node3D = d.hinge
		if kind == "uaz" or i == 0:
			hinge.visible = false
			var out := (hinge.global_position - global_position) * Vector3(1, 0, 1)
			VehDebris.spawn(root, hinge.global_position, Vector3(0.07, 0.95, 1.05) if kind == "uaz" else Vector3(0.94, 1.46, 0.08),
				scrap, out.normalized() * randf_range(6, 13) + Vector3(0, randf_range(7, 14), 0),
				Vector3(randf_range(-7, 7), randf_range(-5, 5), randf_range(-7, 7)), 12.0, 3.0)
	for i in [0, 3]:
		var w: Node3D = parts.wheels[i]
		w.visible = false
		var cm := CylinderMesh.new(); cm.top_radius = parts.wheel_r; cm.bottom_radius = parts.wheel_r; cm.height = 0.28
		var out2 := (w.global_position - global_position) * Vector3(1, 0, 1)
		var dw := VehDebris.spawn(root, w.global_position + Vector3(0, 0.3, 0), Vector3(0.6, 0.28, 0.6), parts.char_mats[parts.char_mats.size() - 1],
			out2.normalized() * randf_range(5, 10) + Vector3(0, randf_range(6, 11), 0),
			Vector3(randf_range(-10, 10), randf_range(-6, 6), randf_range(-10, 10)), 12.0, 0.0, cm)
		dw.rotation.z = PI / 2
	# горящий остов: огонь ~46 с, гаснет за последние 10
	if smoke: smoke.queue_free(); smoke = null
	var burn := VehBurner.new()
	burn.smoke = 0.9; burn.fire = 1.0; burn.dark = 0.85; burn.size = 1.25
	burn.spread_radius = 0.9; burn.duration = 46.0; burn.fade_s = 10.0; burn.with_light = true
	sway.add_child(burn)
	burn.position = Vector3(0, 1.1, -0.3)
	# подброс остова
	wreck_vy = 3.4
	wreck_pitch = randf_range(-0.11, 0.11)
	wreck_roll = randf_range(-0.12, 0.12)
	exploded.emit(self)

func _wreck(dt: float) -> void:
	if wreck_hop > 0.0 or wreck_vy > 0.0:
		wreck_vy -= dt * 14.0
		wreck_hop = maxf(0.0, wreck_hop + wreck_vy * dt)
		if wreck_hop == 0.0: wreck_vy = 0.0
	sway.position.y = wreck_hop
	sway.rotation = Vector3(wreck_pitch, 0, wreck_roll)
