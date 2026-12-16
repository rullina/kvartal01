class_name Heli
extends Node3D
## Вертолёт: "police" (сбиваемый: ~10 попаданий из винтовки или ~50 пуль пулемёта) или
## "gunship" (тяжёлый ударный, неуязвимый, миниган по игроку). Порт kvartal/heli/src/*.js.
##
## API:
##   configure("police"|"gunship")
##   fly_path(points, speed=26)  — пролёт по точкам, в конце зависает, сигнал arrived
##   hover_at(pos)               — зависнуть в точке (бортом/носом к игроку)
##   approach(from_dir)          — подлёт как в kvartal-12: из-за домов, пролёт над крышей, затем engage()
##   engage(center)              — бой: орбита вокруг center + заходы на атаку, очереди по игроку
##   health, invulnerable, weapons_free, target (по умолчанию группа "player")
##   signals: destroyed(heli) — сбит (начал падать), crashed(heli) — упал и взорвался,
##            arrived — долетел до конца fly_path, damaged(heli, info) — попадание.
## Вперёд = −Z узла. Падает на маркер StadiumField (если есть в сцене) или crash_point.

signal destroyed(heli: Heli)
signal crashed(heli: Heli)
signal arrived
signal damaged(heli: Heli, info: Dictionary)

const GRAV := 9.8
const CFG := {
	"police": {hp = 10.0, rate = 12.0, burst = [10, 18], gap = [0.9, 1.8], speed = 210.0, dmg = 1.0,
		burst_cap = 4.0, spread = 0.55, hit_chance = 0.05, flash = 1.5},
	"gunship": {hp = INF, rate = 30.0, burst = [40, 70], gap = [1.1, 2.0], speed = 250.0, dmg = 0.7,
		burst_cap = 4.0, spread = 0.8, hit_chance = 0.025, flash = 1.9},
}
const ZONE := {body = 1.0, engine = 1.5, boom = 1.0, tail = 2.0, wing = 1.0}
## Вес попадания по источнику: винтовка 1, пуля пулемёта 0.2 (≈50 пуль на 10 HP).
const WEIGHT := {"rifle": 1.0, "mg": 0.2}

@export var kind := "police"
var health := 10.0
var max_health := 10.0
var invulnerable := false
var weapons_free := true
var alive := true
var target: Node3D
var crash_point := Vector3(-42, 0, -30)
var arena_center := Vector3(-23, 0, -21)

var mode := "idle"
var mode_t := 0.0
var sim_time := 0.0
var phase := 0.0
var vel := Vector3.ZERO
var acc := Vector3.ZERO
var yaw := 0.0          # курс в системе three.js (0 = нос в +Z мира)
var yaw_rate := 0.0
var tilt := 0.0
var bank := 0.0
var rpm := 1.0
var tail_spin := 1.0
var stage := 0
var orbit_dir := -1.0
var theta := 0.0
var orbit_time := 8.0
var attack_point := Vector3.ZERO
var attack_slide := Vector3.ZERO
var attack_time := 6.5
var on_station := false
var route: Array = []
var wp := 0
var hover_pos := Vector3.ZERO
var engage_after_route := false
var crash_vy := 0.0
var spin_rate := 0.0
var burn_t := 0.0
var allow_orbit_fire := false
var gun_cool := 2.5
var burst: Dictionary = {}
var shot_n := 0
var muzzle_heat := 0.0
var armor_msg_t := -100.0
var search_on := true
var search_aim := Vector3.ZERO
var search_targets: Array[Vector3] = []

var body: Node3D
var parts: Dictionary
var spots: Array[SpotLight3D] = []
var beams: Array[MeshInstance3D] = []
var beam_mats: Array[ShaderMaterial] = []
var glows: Array[MeshInstance3D] = []
var flash_light: OmniLight3D
var muzzle_light: OmniLight3D
var muzzle_glow: MeshInstance3D
var damage_fx: VehBurner
var audio: Node   # Sfx.heli (scripts/sound/heli_audio.gd)
var hitboxes: Array[Area3D] = []

const HitboxScript := preload("res://scripts/vehicles/heli_hitbox.gd")
const RotorAudio := preload("res://scripts/vehicles/rotor_audio.gd")
const BEAM_SHADER := """
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform vec4 col : source_color = vec4(0.86, 0.9, 1.0, 1.0);
uniform float power = 0.35;
void fragment() {
	float edge = pow(abs(dot(NORMAL, VIEW)), 1.6);
	float along = UV.y;
	float a = edge * pow(1.0 - along, 1.4) * power;
	ALBEDO = col.rgb * a;
	ALPHA = a;
}
"""

func _ready() -> void:
	add_to_group("heli")
	add_to_group("vehicle")
	if parts.is_empty(): configure(kind)
	var stadium := _find_marker("StadiumField")
	if stadium: crash_point = stadium.global_position

func _find_marker(n: String) -> Node3D:
	var scene := get_tree().current_scene
	if scene == null: return null
	return scene.find_child(n, true, false) as Node3D

func configure(k: String) -> void:
	if not parts.is_empty(): return
	kind = k
	phase = randf() * 3.0
	body = Node3D.new(); body.rotation.y = PI; add_child(body)
	parts = VehHeliModels.build_gunship(body) if kind == "gunship" else VehHeliModels.build_police(body)
	VehModelSwap.apply(body, kind, parts)   # внешняя модель, если файл есть
	max_health = CFG[kind].hp; health = max_health
	invulnerable = kind == "gunship"
	orbit_dir = 1.0 if kind == "gunship" else -1.0
	for hb in parts.hitboxes:
		var a: Area3D = HitboxScript.new()
		a.heli = self; a.zone = hb.zone
		a.collision_layer = VehFx.LAYER_VEHICLE; a.collision_mask = 0
		a.monitoring = false; a.monitorable = true
		var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = hb.max - hb.min
		cs.shape = sh; cs.position = (hb.max + hb.min) * 0.5
		a.add_child(cs); body.add_child(a); hitboxes.append(a)
	# прожекторы
	var bs := Shader.new(); bs.code = BEAM_SHADER
	for head in parts.search_heads:
		var sp := SpotLight3D.new()
		sp.light_color = Color(0.86, 0.9, 1.0)
		sp.light_energy = 40.0 if kind == "police" else 32.0
		sp.spot_range = 150.0; sp.spot_angle = 8.6; sp.spot_angle_attenuation = 0.6
		sp.spot_attenuation = 0.6
		sp.shadow_enabled = true
		sp.light_volumetric_fog_energy = 0.25
		(head as Node3D).add_child(sp); spots.append(sp)
		var beam := MeshInstance3D.new()
		var cm := CylinderMesh.new(); cm.top_radius = 0.12; cm.bottom_radius = 1.0; cm.height = 1.0
		cm.radial_segments = 24; cm.rings = 1; cm.cap_top = false; cm.cap_bottom = false
		beam.mesh = cm
		var bm := ShaderMaterial.new(); bm.shader = bs
		beam.material_override = bm; beam.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		beam.rotation.x = PI / 2
		(head as Node3D).add_child(beam); beams.append(beam); beam_mats.append(bm)
		glows.append(VehFx.glow_sprite(head, Color(0.88, 0.92, 1.0, 0.9), 1.6, Vector3(0, 0, -0.25)))
		search_targets.append(position + Vector3(0, -20, -10))
	flash_light = OmniLight3D.new(); flash_light.omni_range = 26.0; flash_light.light_energy = 0.0
	flash_light.position = Vector3(0, 0.6, 0); body.add_child(flash_light)
	muzzle_light = OmniLight3D.new(); muzzle_light.omni_range = 12.0; muzzle_light.light_energy = 0.0
	muzzle_light.light_color = Color(1, 0.7, 0.35)
	(parts.muzzle as Node3D).add_child(muzzle_light)
	muzzle_glow = VehFx.glow_sprite(parts.muzzle, Color(1, 0.75, 0.35, 1), 1.2 * CFG[kind].flash)
	muzzle_glow.visible = false
	audio = Sfx.heli(self, "gunship" if kind == "gunship" else "police")

# ---------- Команды ----------

func fly_path(points: PackedVector3Array, speed := 26.0) -> void:
	if not alive or points.is_empty(): return
	route = []
	for i in points.size():
		route.append({p = points[i], v = speed if i < points.size() - 1 else speed * 0.6})
	wp = 0; engage_after_route = false
	_set_mode("route")

func hover_at(pos: Vector3) -> void:
	if not alive: return
	hover_pos = pos
	_set_mode("hover")

func engage(center := Vector3.INF) -> void:
	if not alive: return
	if center != Vector3.INF: arena_center = center
	theta = atan2(global_position.z - arena_center.z, global_position.x - arena_center.x)
	orbit_time = 8.0 + randf() * 3.0
	_set_mode("orbit")

## Подлёт как в kvartal-12: из-за домов, низко над крышей игрока, потом бой.
func approach(from_dir := Vector3(-0.62, 0, -0.78)) -> void:
	var roof := _eye() - Vector3(0, 1.45, 0)
	var dir := from_dir.normalized(); var side := Vector3(-dir.z, 0, dir.x)
	var far := 260.0 if kind == "gunship" else 230.0
	route = [
		{p = roof + dir * far + Vector3(0, 26, 0), v = 34.0},
		{p = roof + dir * 90.0 - side * 10.0 + Vector3(0, 16, 0), v = 32.0},
		{p = roof + dir * 25.0 - side * 4.0 + Vector3(0, 11, 0), v = 26.0},
		{p = roof + side * 3.0 + Vector3(0, 13.0 if kind == "gunship" else 10.5, 0), v = 24.0},
		{p = roof - dir * 30.0 + side * 12.0 + Vector3(0, 15, 0), v = 17.0},
	]
	global_position = route[0].p
	yaw = _yaw_to(route[0].p, route[1].p)
	vel = (route[1].p - route[0].p).normalized() * route[0].v
	wp = 0; engage_after_route = true
	_set_mode("route")

func _set_mode(m: String) -> void:
	mode = m; mode_t = 0.0

# ---------- Полёт ----------

func _target() -> Node3D:
	if is_instance_valid(target): return target
	target = get_tree().get_first_node_in_group("player") as Node3D
	return target

func _eye() -> Vector3:
	var t := _target()
	if t == null: return arena_center + Vector3(0, 10, 0)
	if t.has_method("eye_transform"): return t.eye_transform().origin
	return t.global_position + Vector3(0, 1.45, 0)

static func _wrap(a: float) -> float: return atan2(sin(a), cos(a))
static func _yaw_to(a: Vector3, b: Vector3) -> float: return atan2(b.x - a.x, b.z - a.z)
## курс, при котором правый борт модели (+X, дверь стрелка) смотрит на цель
static func _yaw_side_to(a: Vector3, b: Vector3) -> float: return atan2(-(b.z - a.z), b.x - a.x)

func _fly(dt: float, tgt: Vector3, tvel: Vector3, face: float, vmax: float, amax := 7.0) -> float:
	var pos := global_position
	var d := tgt - pos
	var dist := d.length()
	var vd := tvel + d * 1.15
	if vd.length() > vmax: vd = vd.normalized() * vmax
	var a := (vd - vel) * 1.9
	var ah := Vector2(a.x, a.z).length()
	if ah > amax: a.x *= amax / ah; a.z *= amax / ah
	a.y = clampf(a.y, -4.5, 4.5)
	vel += a * dt
	pos += vel * dt
	global_position = pos
	acc = acc.lerp(a, 1.0 - exp(-dt * 5.0))
	var diff := _wrap(face - yaw)
	var max_rate := 0.75 if kind == "gunship" else 1.0
	yaw_rate = lerpf(yaw_rate, clampf(diff * 1.5, -max_rate, max_rate), 1.0 - exp(-dt * 2.2))
	yaw = _wrap(yaw + yaw_rate * dt)
	var f := Vector3(sin(yaw), 0, cos(yaw)); var l := Vector3(cos(yaw), 0, -sin(yaw))
	var aF := acc.dot(f); var aL := acc.dot(l); var vF := vel.dot(f); var vL := vel.dot(l)
	var t := sim_time + phase
	var tilt_t := atan2(aF, GRAV) * 0.85 + vF * 0.0075 + sin(t * 0.53) * 0.012
	var bank_t := -atan2(aL, GRAV) * 0.95 - vL * 0.004 + sin(t * 0.71) * 0.016 - yaw_rate * 0.05
	tilt = lerpf(tilt, clampf(tilt_t, -0.3, 0.3), 1.0 - exp(-dt * 3.0))
	bank = lerpf(bank, clampf(bank_t, -0.7, 0.7), 1.0 - exp(-dt * 3.0))
	return dist

func _physics_process(dt: float) -> void:
	sim_time += dt
	mode_t += dt
	match mode:
		"route": _think_route(dt)
		"hover": _think_hover(dt)
		"orbit", "attack": _think_engage(dt)
		"crash": _think_crash(dt)
		"wreck": _think_wreck(dt)
		_: _fly(dt, global_position, Vector3.ZERO, yaw, 4.0)
	if mode != "wreck":
		rotation = Vector3(-tilt, yaw + PI, -bank)
	_aim_search(dt)
	_step_gun(dt)
	_step_tracers(dt)
	_downwash(dt)
	if stage == 2 and alive:
		bank += sin(sim_time * 9.3) * 0.004; yaw_rate += sin(sim_time * 5.1) * 0.01

func _think_route(dt: float) -> void:
	var w: Dictionary = route[wp]
	var has_next := wp + 1 < route.size()
	var nxt: Dictionary = route[wp + 1] if has_next else w
	var tv: Vector3 = ((nxt.p - w.p).normalized() * w.v) if has_next else Vector3.ZERO
	var look: Vector3 = vel if vel.length_squared() > 1.0 else tv
	var face := yaw if look.length_squared() < 0.01 else atan2(look.x, look.z)
	var d := _fly(dt, w.p, tv, face, w.v + 6.0, 9.0)
	var passed: bool = has_next and (global_position - w.p).dot(nxt.p - w.p) > 0.0
	if d < 10.0 or (passed and d < 30.0) or (not has_next and d < 3.0):
		wp += 1
	search_aim = global_position + vel * 1.6
	search_aim.y = _eye().y - 1.45 - 3.0
	if global_position.distance_to(_eye()) < 45.0: search_aim = search_aim.lerp(_eye(), 0.7)
	if wp >= route.size():
		if engage_after_route: engage()
		else:
			hover_at(route[route.size() - 1].p)
			arrived.emit()

func _think_hover(dt: float) -> void:
	var eye := _eye()
	var face := yaw
	if _target():
		face = _yaw_to(global_position, eye) if kind == "gunship" else _yaw_side_to(global_position, eye)
	_fly(dt, hover_pos, Vector3.ZERO, face, 14.0, 6.0)
	var s := sim_time * 0.8 + phase
	search_aim = eye + Vector3(sin(s) * 3.0, 0, cos(s * 1.3) * 3.0)
	if search_override != Vector3.INF: search_aim = search_override
	on_station = global_position.distance_to(hover_pos) < 6.0

func _think_engage(dt: float) -> void:
	var eye := _eye(); var C := arena_center
	if mode == "orbit":
		var R := 34.0 + 6.0 * sin(sim_time * 0.11 + phase)
		var alt := (30.0 if kind == "gunship" else 25.0) + 4.0 * sin(sim_time * 0.17 + phase * 2.0)
		var spd := 13.0 if kind == "gunship" else 15.0
		var w := orbit_dir * spd / R
		theta += w * dt
		var lead := theta + w * 1.2
		var tgt := Vector3(C.x + R * cos(lead), C.y + alt, C.z + R * sin(lead))
		var tv := Vector3(-sin(lead), 0, cos(lead)) * orbit_dir * spd
		var face := atan2(tv.x, tv.z) + (0.25 * orbit_dir if kind == "police" else 0.0)
		_fly(dt, tgt, tv, face, spd + 8.0, 7.5)
		var s := sim_time * 0.8 + phase
		search_aim = eye + Vector3(sin(s) * 7.0, 0, cos(s * 1.3) * 7.0)
		if mode_t > orbit_time: _begin_attack()
	else:
		attack_point += attack_slide * dt
		var tv := attack_slide
		if kind == "gunship":
			var dd := Vector3(eye.x - attack_point.x, 0, eye.z - attack_point.z)
			if dd.length() > 34.0:
				attack_point += dd.normalized() * dt * 3.2; tv = tv + dd.normalized() * 3.2
		var face := _yaw_to(global_position, eye) if kind == "gunship" else _yaw_side_to(global_position, eye)
		var far := global_position.distance_to(attack_point)
		if not on_station and far < 6.0: on_station = true
		if not on_station:
			mode_t = minf(mode_t, 0.01); _fly(dt, attack_point, tv, face, 20.0, 8.0)
		else: _fly(dt, attack_point, tv, face, 9.0, 5.0)
		search_aim = eye + Vector3(sin(sim_time * 2.1) * 1.2, 0, cos(sim_time * 1.7) * 1.2)
		if mode_t > attack_time:
			theta = atan2(global_position.z - C.z, global_position.x - C.x)
			orbit_time = 7.0 + randf() * 5.0
			_set_mode("orbit")

func _begin_attack() -> void:
	var eye := _eye()
	var dir := Vector3(global_position.x - eye.x, 0, global_position.z - eye.z)
	if dir.length_squared() < 1.0: dir = Vector3(0, 0, -1)
	dir = dir.normalized()
	# не висим за спиной у дома: держимся над стадионом (как в оригинале)
	if dir.z > 0.35: dir.z = 0.35; dir = dir.normalized()
	var dist := 52.0 if kind == "gunship" else 31.0
	attack_point = eye + dir * dist
	attack_point.y = eye.y + (16.0 if kind == "gunship" else 10.0)
	attack_slide = Vector3(-dir.z, 0, dir.x) * (-1.0 if randf() < 0.5 else 1.0) * (2.2 if kind == "gunship" else 2.8)
	on_station = false
	attack_time = 8.0 if kind == "gunship" else 6.5 + randf() * 2.0
	_set_mode("attack")

func _aim_search(dt: float) -> void:
	var k := 1.0 - exp(-dt * (2.4 if mode == "attack" else 1.3))
	for i in parts.search_heads.size():
		search_targets[i] = search_targets[i].lerp(search_aim, k)
		if i > 0: search_targets[i].x += sin(sim_time * 1.7) * 0.05
		var head: Node3D = parts.search_heads[i]
		var from := head.global_position
		var to := search_targets[i]
		if from.distance_to(to) < 0.5: continue
		var want := Transform3D(Basis.looking_at(to - from, Vector3.UP if absf((to - from).normalized().y) < 0.98 else Vector3.RIGHT), from)
		var cur := head.global_transform
		head.global_transform = Transform3D(cur.basis.orthonormalized().slerp(want.basis, 1.0 - exp(-dt * 4.0)), from)

# ---------- Стрельба ----------

## Ручное управление огнём (сцена школы, strafe.gd): собственный ИИ вертолёта не стреляет и не наводит пушку.
var manual_fire := false
var search_override := Vector3.INF   # куда светит прожектор в режиме hover (сцена школы)

## Одна пуля в точку aim с разбросом (для сценариев). dmg < 0 — урон по умолчанию из CFG.
func fire_manual(aim: Vector3, dmg := -1.0, source := "") -> void:
	var c: Dictionary = CFG[kind]
	_aim_gun(aim)
	var o: Vector3 = (parts.muzzle as Node3D).global_position
	var dir := (aim - o).normalized()
	dir += Vector3(randf_range(-0.003, 0.003), randf_range(-0.003, 0.003), randf_range(-0.003, 0.003))
	dir = dir.normalized()
	var src := source if source != "" else ("heli" if kind == "police" else "gunship")
	Ballistics.fire(o, dir * c.speed, 2.5, 0.0, c.dmg if dmg < 0.0 else dmg, src, false)
	_tracer(o, dir * c.speed)
	shot_n += 1
	muzzle_heat = 1.0
	var d := o.distance_to(_eye())
	if shot_n % 3 == 0:
		Sfx.play_at("far", o, linear_to_db(minf(1.1, 1.2 / (1.0 + d * 0.018))) + 2.0)
	if shot_n % 8 == 0:
		Sfx.play_at("report", o, linear_to_db(0.42 / (1.0 + d * 0.02)) + 2.0)

func _step_gun(dt: float) -> void:
	muzzle_heat = maxf(0.0, muzzle_heat - dt * 8.0)
	if manual_fire: return
	if not alive or mode == "crash" or mode == "wreck": return
	var c: Dictionary = CFG[kind]
	gun_cool -= dt
	var can_fire: bool = weapons_free and _target() != null and (
		(mode == "attack" and on_station)
		or (mode == "hover" and on_station)
		or (mode == "orbit" and kind == "police" and global_position.distance_to(_eye()) < 48.0 and allow_orbit_fire))
	if burst.is_empty():
		if can_fire and gun_cool <= 0.0: _start_burst()
		else:
			_aim_gun(_eye())
			return
	burst.acc += dt * c.rate
	while burst.acc >= 1.0 and burst.left > 0:
		burst.acc -= 1.0; burst.left -= 1
		_fire_round()
	if burst.left <= 0:
		burst = {}
		gun_cool = randf_range(c.gap[0], c.gap[1])
		allow_orbit_fire = randf() < 0.35

func _start_burst() -> void:
	var c: Dictionary = CFG[kind]
	var eye := _eye(); var feet := eye - Vector3(0, 1.45, 0)
	var a := randf() * TAU; var r := randf_range(6.5, 11.0)
	var start := Vector3(eye.x + cos(a) * r, feet.y, eye.z + sin(a) * r)
	var side := Vector3(-sin(a), 0, cos(a)) * (-1.0 if randf() < 0.5 else 1.0) * randf_range(1.4, 2.6)
	var end := feet + side + Vector3(-cos(a), 0, -sin(a)) * randf_range(5.0, 9.0)
	var n := int(round(randf_range(c.burst[0], c.burst[1])))
	burst = {left = n, total = n, start = start, end = end, acc = 0.0, aimed = 0.0}

func _aim_gun(at: Vector3) -> void:
	if parts.gunner:
		var gun: Node3D = parts.gunner.gun
		var d := at - gun.global_position
		if d.length() > 0.5:
			var want := Basis.looking_at(d.normalized(), Vector3.UP)
			gun.global_basis = gun.global_basis.orthonormalized().slerp(want, 0.3)
	elif parts.turret:
		var tur: Node3D = parts.turret
		var l: Vector3 = (tur.get_parent() as Node3D).to_local(at) - tur.position
		tur.rotation.y = lerpf(tur.rotation.y, clampf(atan2(l.x, l.z), -1.6, 1.6), 0.25)
		var bar: Node3D = parts.barrels
		bar.rotation.x = lerpf(bar.rotation.x, clampf(atan2(-l.y, Vector2(l.x, l.z).length()), -0.2, 1.3), 0.25)

func _fire_round() -> void:
	var c: Dictionary = CFG[kind]
	var eye := _eye()
	var u: float = 1.0 - float(burst.left) / burst.total
	var aim: Vector3 = burst.start.lerp(burst.end, u)
	aim.x += (randf() + randf() - 1.0) * c.spread * 2.0
	aim.z += (randf() + randf() - 1.0) * c.spread * 2.0
	aim.y = eye.y - 1.45 + randf_range(-0.2, 0.4)
	# редкие «прицельные» пули — только они реально могут задеть (не больше burst_cap HP за очередь)
	if randf() < c.hit_chance and burst.aimed + c.dmg <= c.burst_cap:
		burst.aimed += c.dmg
		aim = eye + Vector3(randf_range(-0.35, 0.35), -randf_range(0.1, 0.8), randf_range(-0.35, 0.35))
	_aim_gun(aim)
	var o: Vector3 = (parts.muzzle as Node3D).global_position
	var dir := (aim - o).normalized()
	dir += Vector3(randf_range(-0.004, 0.004), randf_range(-0.004, 0.004), randf_range(-0.004, 0.004))
	dir = dir.normalized()
	Ballistics.fire(o, dir * c.speed, 2.5, 0.0, c.dmg, "heli" if kind == "police" else "gunship", false)
	_tracer(o, dir * c.speed)
	shot_n += 1
	muzzle_heat = 1.0
	var d := o.distance_to(eye)
	if kind == "police" or shot_n % 3 == 0:
		Sfx.play_at("far", o, linear_to_db(minf(1.1, 1.2 / (1.0 + d * 0.018))) + 2.0)
	if shot_n % (3 if kind == "police" else 8) == 0:
		Sfx.play_at("report", o, linear_to_db(0.42 / (1.0 + d * 0.02)) + 2.0)

## Видимый трассер (толще, чем у Ballistics: летит с той же скоростью, гаснет на препятствии).
var tracers: Array = []
static var _tracer_mesh: Mesh
static var _tracer_mat: StandardMaterial3D

func _tracer(o: Vector3, v: Vector3) -> void:
	if _tracer_mesh == null:
		var cm := CylinderMesh.new(); cm.top_radius = 0.06; cm.bottom_radius = 0.02; cm.height = 1.0
		cm.radial_segments = 6; cm.rings = 1
		_tracer_mesh = cm
		_tracer_mat = StandardMaterial3D.new()
		_tracer_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_tracer_mat.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
		_tracer_mat.albedo_color = Color(1.0, 0.62, 0.25)
		_tracer_mat.emission_enabled = true; _tracer_mat.emission = Color(1.0, 0.6, 0.25)
		_tracer_mat.emission_energy_multiplier = 8.0
	var mi := MeshInstance3D.new()
	mi.mesh = _tracer_mesh; mi.material_override = _tracer_mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	get_parent().add_child(mi)
	tracers.append({m = mi, p = o, v = v, t = 0.0, len = randf_range(5.0, 8.0), o = o})

func _step_tracers(dt: float) -> void:
	var space := get_world_3d().direct_space_state
	for i in range(tracers.size() - 1, -1, -1):
		var s: Dictionary = tracers[i]
		s.t += dt
		s.v.y -= 2.5 * dt
		var nxt: Vector3 = s.p + s.v * dt
		var q := PhysicsRayQueryParameters3D.create(s.p, nxt, VehFx.LAYER_WORLD | VehFx.LAYER_VEHICLE | 2)
		var hit := space.intersect_ray(q)
		var mi: MeshInstance3D = s.m
		if hit or s.t > 2.2:
			mi.queue_free(); tracers.remove_at(i); continue
		s.p = nxt
		var d: Vector3 = (s.v as Vector3).normalized()
		var L: float = minf(s.len, s.p.distance_to(s.o) * 0.8 + 0.2)
		var up := Vector3.UP if absf(d.y) < 0.99 else Vector3.RIGHT
		var b := Basis.looking_at(d, up)   # −Z по полёту
		# цилиндр по Y → кладём вдоль −Z: хвост позади головы
		var bb := b * Basis(Vector3.RIGHT, -PI / 2)
		mi.global_transform = Transform3D(bb * Basis.from_scale(Vector3(1, L, 1)), s.p - d * L * 0.5)

# ---------- Попадания ----------

## Вызывается хитбоксами (heli_hitbox.gd).
func on_bullet(info: Dictionary) -> bool:
	var src: String = info.get("source", "")
	var w: float = WEIGHT.get(src, 0.0)
	var p: Vector3 = info.position
	VehFx.burst(get_parent(), p, {amount = 14 if invulnerable else 9, life = 0.45, rand = 0.5, mat = "spark",
		size = 0.1, grow = [1.0, 0.5], vel = [2.0, 7.0], spread = 80, dir = -(info.velocity as Vector3).normalized(),
		gravity = Vector3(0, -9.8, 0), ramp = VehFx.gradient([[0, Color(1, 0.9, 0.6, 1)], [1, Color(1, 0.4, 0.1, 0)]]), scale_min = 0.5})
	if w <= 0.0: return false
	Sfx.play_at("metal", p, -2.0)
	info["is_target"] = true
	if invulnerable:
		if sim_time - armor_msg_t > 6.0:
			armor_msg_t = sim_time
			_msg("Броня! Этот вертолёт так не взять")
		damaged.emit(self, info)
		return false
	if not alive: return false
	health -= w * ZONE.get(info.get("zone", "body"), 1.0)
	bank += randf_range(-0.06, 0.06); yaw_rate += randf_range(-0.25, 0.25)
	var was := stage
	stage = 2 if health <= max_health * 0.3 else (1 if health <= max_health * 0.6 else 0)
	if stage > was:
		if stage == 1: _msg("Попал! Вертолёт дымит")
		if stage == 2: _msg("Двигатель горит!")
		_update_damage_fx()
	damaged.emit(self, info)
	if health <= 0.0: _start_crash()
	return false

func _msg(t: String) -> void:
	var hud := get_tree().get_first_node_in_group("hud")
	if hud and hud.has_method("message"): hud.message(t, 2.0)

func _update_damage_fx() -> void:
	var st := 3 if mode == "crash" else stage
	if st == 0: return
	if damage_fx == null:
		damage_fx = VehBurner.new(); damage_fx.size = 0.8; damage_fx.spread_radius = 0.2
		(parts.exhaust[0] as Node3D).add_child(damage_fx)
	match st:
		1: damage_fx.set_levels(0.55, 0.0, 0.1)
		2: damage_fx.set_levels(0.85, 0.55, 0.75)
		3: damage_fx.set_levels(1.0, 1.0, 0.8)

# ---------- Падение и остов ----------

func _start_crash() -> void:
	if mode == "crash" or mode == "wreck": return
	alive = false; burst = {}
	crash_vy = vel.y; spin_rate = yaw_rate
	_set_mode("crash")
	_msg("Хвостовой винт отказал! Он падает!")
	Sfx.play_at("boom", global_position, 0.0)
	VehFx.burst(get_parent(), global_position, {amount = 20, life = 1.0, mat = "spark", size = 0.12,
		grow = [1.0, 0.5], vel = [4.0, 12.0], spread = 180, gravity = Vector3(0, -9.8, 0),
		ramp = VehFx.gradient([[0, Color(1, 0.9, 0.6, 1)], [1, Color(1, 0.4, 0.1, 0)]])})
	_update_damage_fx()
	destroyed.emit(self)

func _think_crash(dt: float) -> void:
	tail_spin = maxf(0.0, tail_spin - dt * 1.5)
	rpm = maxf(0.55, rpm - dt * 0.06)
	spin_rate = minf(3.8, spin_rate + dt * 1.6)
	yaw += spin_rate * dt
	var to := crash_point - global_position; to.y = 0.0
	var want := to.normalized() * minf(11.0, to.length() * 0.6) if to.length_squared() > 4.0 else Vector3.ZERO
	vel.x = lerpf(vel.x, want.x, 1.0 - exp(-dt * 0.9)); vel.z = lerpf(vel.z, want.z, 1.0 - exp(-dt * 0.9))
	crash_vy = maxf(-10.0, crash_vy - dt * 3.6); vel.y = crash_vy
	global_position += vel * dt
	var t := mode_t
	bank = lerpf(bank, 0.32 * sin(t * 2.6) + 0.15, 1.0 - exp(-dt * 4.0))
	tilt = lerpf(tilt, 0.22 * sin(t * 1.9 + 1.0) - 0.1, 1.0 - exp(-dt * 4.0))
	var ground := VehFx.ground_y(get_world_3d(), global_position, crash_point.y)
	if global_position.y <= ground + 0.9: _impact(ground)

func _impact(ground: float) -> void:
	_set_mode("wreck")
	global_position.y = ground + 0.55
	vel = Vector3.ZERO; rpm = 0.0; search_on = false
	bank = 1.05 * (-1.0 if randf() < 0.5 else 1.0); tilt = 0.18
	rotation = Vector3(-tilt, yaw + PI, -bank)
	# лопасти отрываются и летят
	var charred := StandardMaterial3D.new(); charred.albedo_color = Color(0.07, 0.068, 0.065); charred.roughness = 1.0
	var main: Dictionary = parts.main
	for b in main.blades:
		var bn: Node3D = b
		var size := Vector3(main.R * 0.9, 0.06, 0.4 if kind == "police" else 0.55)
		var out := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
		VehDebris.spawn(get_parent(), bn.global_position + bn.global_basis.x * main.R * 0.5, size, charred,
			out * randf_range(9, 16) + Vector3(0, randf_range(6, 12), 0),
			Vector3(randf_range(-2, 2), randf_range(-9, 9), randf_range(-2, 2)), 30.0)
	(main.spin as Node3D).visible = false
	(main.disc as Node3D).visible = false
	(parts.tail.disc as Node3D).visible = false
	# обугливание: все сетки корпуса — тёмный матовый материал, огни гаснут
	_char(body, charred)
	for l in parts.lights.values(): (l as Node3D).visible = false
	for g in glows: g.visible = false
	for s in spots: s.visible = false
	for b in beams: b.visible = false
	flash_light.visible = false; muzzle_light.visible = false; muzzle_glow.visible = false
	for l in parts.labels: (l as Label3D).modulate = Color(0.15, 0.14, 0.13)
	# взрыв и горящий остов
	var center := global_position + Vector3(0, 1.2, 0)
	Explosion.spawn(get_parent(), center, 2.0)
	if damage_fx: damage_fx.queue_free(); damage_fx = null
	var burn := VehBurner.new()
	burn.smoke = 1.0; burn.fire = 1.0; burn.dark = 0.85; burn.size = 1.6
	burn.spread_radius = 1.6; burn.duration = 70.0; burn.fade_s = 20.0; burn.with_light = true
	get_parent().add_child(burn)
	burn.global_position = global_position + Vector3(0, 0.6, 0)
	if audio: audio.stop()
	crashed.emit(self)

func _char(n: Node, m: Material) -> void:
	for c in n.get_children():
		if c is MeshInstance3D and c.visible:
			var mi := c as MeshInstance3D
			var sm := mi.material_override as StandardMaterial3D
			if sm and sm.blend_mode == BaseMaterial3D.BLEND_MODE_ADD: mi.visible = false
			else: mi.material_override = m
		_char(c, m)

func _think_wreck(dt: float) -> void:
	burn_t += dt

# ---------- Поток от винта ----------

func _downwash(dt: float) -> void:
	if not alive or _target() == null: return
	var tp := _target().global_position
	var d := Vector2(global_position.x - tp.x, global_position.z - tp.z).length()
	var hgt := global_position.y - tp.y
	var k := clampf(1.0 - d / (parts.rotor_r * 3.2), 0, 1) * clampf(1.0 - (hgt - 4.0) / (32.0 if kind == "gunship" else 26.0), 0, 1)
	if k > 0.02: VehFx.shake(get_tree(), k * dt * (1.0 if kind == "gunship" else 0.8) * 1.2)

# ---------- Внешний вид ----------

func _process(dt: float) -> void:
	var main: Dictionary = parts.main; var tail: Dictionary = parts.tail
	var main_rate := (4.1 if kind == "gunship" else 5.6) * TAU * rpm
	main.angle += main_rate * dt; (main.spin as Node3D).rotation.y = main.angle
	tail.angle += main_rate * 4.6 * dt * tail_spin; (tail.spin as Node3D).rotation.y = tail.angle
	for r in [main, tail]:
		var dm: StandardMaterial3D = r.disc_mat
		dm.albedo_color.a = clampf(rpm * 1.3 - 0.2, 0.0, 0.32)
		var bm: StandardMaterial3D = r.blade_mat
		bm.albedo_color.a = lerpf(1.0, 0.35, clampf(rpm * 1.3 - 0.25, 0.0, 1.0))
	if audio: audio.rpm = rpm
	if mode == "wreck": return
	var time := sim_time + phase
	var L: Dictionary = parts.lights
	var ph := fmod(time, 1.2)
	(L.strobe as Node3D).visible = ph < 0.05 or (ph > 0.14 and ph < 0.19)
	var beacon := 0.5 + 0.5 * sin(time * TAU * 1.4)
	_glow_a(L.beaconTop, pow(beacon, 3.0))
	if L.has("beaconBot"): _glow_a(L.beaconBot, pow(1.0 - beacon, 3.0))
	var red := pow(beacon, 3.0); var blue := 0.0
	if L.has("flashR"):
		var q := fmod(time * 3.2, 2.0)
		red = _tri(q, 0.0); blue = _tri(q, 1.0)
		_glow_a(L.flashR, red); _glow_a(L.flashB, blue)
	flash_light.light_color = Color(maxf(red, 0.05), 0.08, blue)
	flash_light.light_energy = (red + blue) * 3.0
	# прожектор: длина луча — до цели
	for i in spots.size():
		var head: Node3D = parts.search_heads[i]
		var L2 := clampf(head.global_position.distance_to(search_targets[i]) + 2.0, 6.0, 140.0)
		var r := tan(deg_to_rad(spots[i].spot_angle)) * L2 * 1.15
		beams[i].scale = Vector3(r, L2, r)
		beams[i].position = Vector3(0, 0, -L2 * 0.5)
		beams[i].visible = search_on; spots[i].visible = search_on; glows[i].visible = search_on
		beam_mats[i].set_shader_parameter("power", 0.18)
		var cam := get_viewport().get_camera_3d()
		if cam:
			var to_cam := (cam.global_position - head.global_position).normalized()
			var fwd := -head.global_basis.z
			var inside := clampf(acos(clampf(to_cam.dot(fwd), -1, 1)) / deg_to_rad(spots[i].spot_angle), 0, 1)
			glows[i].scale = Vector3.ONE * (1.0 + 2.5 * pow(1.0 - inside, 2.0))
	# дульная вспышка
	muzzle_light.light_energy = muzzle_heat * 6.0 * (0.6 + 0.4 * randf())
	muzzle_glow.visible = muzzle_heat > 0.6 and randf() < 0.7
	if parts.get("spin_barrels"):
		(parts.spin_barrels as Node3D).rotation.z += dt * (60.0 if muzzle_heat > 0.0 else 2.0 * rpm)

static func _tri(q: float, n: float) -> float:
	var x := (q - n) * 6.0
	return (1.0 if fmod(x, 1.0) < 0.55 else 0.0) if x >= 0.0 and x < 3.0 else 0.0

func _glow_a(g: MeshInstance3D, a: float) -> void:
	var m := g.material_override as StandardMaterial3D
	m.albedo_color.a = a
	g.visible = a > 0.02
