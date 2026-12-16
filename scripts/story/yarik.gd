extends Node3D
## Ярик — говорящая птица в синей куртке с золотой цепью и кепке.
## Модель перенесена из makeZheka() в kvartal-12 (те же размеры и цвета, ~1.1 м).
## Локально птица смотрит в +Z. API: say(), face(), walk_to(), fly_to(), state.

signal arrived
signal spoken(speaker: String, text: String, seconds: float)

var body: Node3D
var coat: Node3D
var head: Node3D
var beak: Node3D
var feet: Array[Node3D] = []
var wings: Array[Node3D] = []
var mats := {}
var t := 0.0
var step := 0.0
var talking := 0.0      # сколько ещё секунд «говорит» (клюв двигается)
var walking := false
var flying := false
var target_yaw := 0.0
var look_target: Node3D = null
var _move_from := Vector3.ZERO
var _move_mid := Vector3.ZERO
var _move_to := Vector3.ZERO
var _move_t := 0.0
var _move_dur := 0.0
var _voice: AudioStreamPlayer3D
# --- боевой режим (поток «Ярик»: yarik_gun.gd, yarik_leader.gd) ---
var ext_speed := 0.0    # м/с: Ярика двигает внешний код (ведущий), от этого зависят бег и наклон
var crouch := 0.0       # 0..1 пригнулся (ноги согнуты, тело ниже)
var arm_aim := 0.0      # 0..1 правое крыло выставлено с пистолетом
var arm_elev := 0.0     # угол ствола вверх от горизонта, рад
var arm_yaw := 0.0      # доворот крыла по горизонтали, рад
var recoil := 0.0       # 0..1 импульс отдачи, затухает сам
var yaw_lock := false   # пока true, look_target не разворачивает Ярика
var gun: Node3D         # YarikGun, если подключён
var hand: Node3D        # кисть правого крыла: сюда ставится пистолет (двигается за крылом, длина крыла растёт при прицеливании)
var hand_l: Node3D      # кисть левого крыла: сюда берётся предмет (оружие для игрока, ящик)
# позы крыльев для действий (yarik_actions.gd): Euler крыла и вес 0..1; правое крыло слушается, пока не прицеливается
var pose_l := Vector3.ZERO
var pose_l_k := 0.0
var pose_r := Vector3.ZERO
var pose_r_k := 0.0

const INK := Color8(0x17, 0x24, 0x33)
const NAVY := Color8(0x18, 0x3a, 0x88)
const BLUE := Color8(0x26, 0x5c, 0xca)
const WHITE := Color8(0xff, 0xfb, 0xea)
const GOLD := Color8(0xf6, 0xb3, 0x39)
const SKIN := Color8(0x84, 0x95, 0xa8)
const ORANGE := Color8(0xe4, 0x81, 0x40)

func _ready() -> void:
	_build()
	_voice = AudioStreamPlayer3D.new(); _voice.unit_size = 8.0; _voice.position.y = 1.0
	_voice.bus = "Voice"; _voice.add_to_group("yarik_voice")
	add_child(_voice)

# ---------------- модель ----------------
func _mat(c: Color) -> StandardMaterial3D:
	var k := c.to_html()
	if not mats.has(k):
		var m := StandardMaterial3D.new(); m.albedo_color = c; m.roughness = 0.75
		mats[k] = m
	return mats[k]

func _group(p: Node3D, x := 0.0, y := 0.0, z := 0.0) -> Node3D:
	var g := Node3D.new(); g.position = Vector3(x, y, z); p.add_child(g); return g

func _oval(p: Node3D, x: float, y: float, z: float, w: float, h: float, d: float, c: Color) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	var sm := SphereMesh.new(); sm.radius = 1.0; sm.height = 2.0; sm.radial_segments = 14; sm.rings = 8
	mi.mesh = sm; mi.material_override = _mat(c)
	mi.position = Vector3(x, y, z); mi.scale = Vector3(w, h, d)
	mi.rotation_order = EULER_ORDER_XYZ
	p.add_child(mi); return mi

func _box(p: Node3D, x: float, y: float, z: float, w: float, h: float, d: float, c: Color) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new()
	mi.mesh = bm; mi.material_override = _mat(c)
	mi.position = Vector3(x, y, z); mi.scale = Vector3(w, h, d)
	mi.rotation_order = EULER_ORDER_XYZ
	p.add_child(mi); return mi

func _tube(p: Node3D, a: Vector3, b: Vector3, r: float, c: Color, n := 8, r2 := -1.0) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var cm := CylinderMesh.new()
	var dir := b - a
	cm.bottom_radius = r; cm.top_radius = r if r2 < 0.0 else r2
	cm.height = dir.length(); cm.radial_segments = n; cm.rings = 1
	mi.mesh = cm; mi.material_override = _mat(c)
	mi.position = (a + b) * 0.5
	var y := dir.normalized()
	if abs(y.dot(Vector3.UP)) > 0.9999:
		mi.basis = Basis() if y.y > 0 else Basis(Vector3.RIGHT, PI)
	else:
		mi.quaternion = Quaternion(Vector3.UP, y)
	p.add_child(mi); return mi

func _build() -> void:
	body = _group(self); coat = _group(body); head = _group(body, 0, 0.93, 0.07)
	for s in [-1.0, 1.0]:
		var foot := _group(body, s * 0.127, 0.03, 0.016)
		_tube(foot, Vector3(0, 0.01, 0), Vector3(0, 0.29, -0.02), 0.027, ORANGE)
		for i in range(-1, 2):
			_tube(foot, Vector3(0, 0.008, 0), Vector3(i * 0.068, 0.004, 0.155 - 0.029 * abs(i)), 0.023, ORANGE, 6, 0.009)
		feet.append(foot)
	for i in range(-2, 3):
		var f := _oval(coat, i * 0.067, 0.405, -0.355, 0.074, 0.065, 0.315, Color8(0x40, 0x51, 0x6b))
		f.rotation = Vector3(0.33, -i * 0.14, 0)
	_oval(coat, 0, 0.398, -0.016, 0.292, 0.264, 0.311, Color8(0x66, 0x7c, 0x92))
	_oval(coat, 0, 0.57, 0.012, 0.36, 0.374, 0.351, NAVY)
	_oval(coat, 0, 0.62, 0.027, 0.354, 0.335, 0.356, BLUE)
	_oval(coat, 0, 0.851, 0.008, 0.251, 0.154, 0.236, INK)
	_oval(coat, 0, 0.9, 0.039, 0.222, 0.19, 0.208, Color8(0x17, 0x75, 0x6f))
	_oval(coat, 0, 0.832, 0.184, 0.173, 0.1, 0.101, Color8(0x50, 0x52, 0x76))
	for i in 10:  # молния куртки
		var y := 0.334 + 0.048 * i
		var z := 0.029 + 0.357 * sqrt(max(0.0, 1.0 - pow((y - 0.62) / 0.34, 2.0)))
		_box(coat, 0, y, z, 0.014, 0.055, 0.013, WHITE)
	for s in [-1.0, 1.0]:
		for j in 8:  # золотая цепь
			var a := j / 8.0; var b := (j + 1) / 8.0
			_tube(coat, _link(s, a), _link(s, b), 0.012, GOLD, 6)
		var wing := _group(body, 0.292 * s, 0.737, -0.002)
		_oval(wing, 0, -0.164, -0.035, 0.136, 0.266, 0.22, NAVY).rotation.x = 0.39
		for j in range(-1, 2):  # полоски «адидас» на рукавах
			_tube(wing, Vector3(s * 0.07, 0.055, 0.033 + j * 0.048), Vector3(s * 0.137, -0.164, -0.035 + j * 0.048), 0.013, WHITE)
			_tube(wing, Vector3(s * 0.137, -0.164, -0.035 + j * 0.048), Vector3(s * 0.077, -0.351, -0.117 + j * 0.048), 0.013, WHITE)
		for j in 3:
			_oval(wing, s * 0.021, -0.34 + 0.042 * j, -0.145 - j * 0.044, 0.076, 0.143, 0.062, Color8(0x45, 0x53, 0x6c)).rotation.x = 0.58
		wings.append(wing)
	_oval(coat, 0, 0.588, 0.411, 0.049, 0.052, 0.012, GOLD)          # кулон
	_oval(coat, 0, 0.59, 0.422, 0.027, 0.031, 0.007, Color8(0xa7, 0x6a, 0x19))
	_oval(head, 0, 0.124, 0.013, 0.239, 0.242, 0.244, SKIN)
	_oval(head, 0, 0.068, 0.108, 0.18, 0.131, 0.159, Color8(0xb0, 0xb9, 0xc4))
	for s in [-1.0, 1.0]:  # глаза
		_oval(head, s * 0.119, 0.147, 0.198, 0.092, 0.09, 0.067, WHITE)
		_oval(head, s * 0.11, 0.145, 0.252, 0.061, 0.068, 0.032, Color8(0xff, 0xb4, 0x32))
		_oval(head, s * 0.105, 0.147, 0.273, 0.036, 0.045, 0.02, INK)
		_oval(head, s * 0.096, 0.164, 0.29, 0.012, 0.014, 0.006, WHITE)
		_box(head, 0.126 * s, 0.216, 0.249, 0.14, 0.03, 0.03, INK).rotation.z = s * 0.21 + 0.13
	_tube(head, Vector3(0, 0.066, 0.224), Vector3(0, 0.028, 0.426), 0.082, Color8(0xff, 0xb6, 0x38), 9, 0.012).scale.x = 1.18
	_oval(head, 0, 0.108, 0.269, 0.067, 0.035, 0.046, Color8(0xf5, 0xe0, 0xc9))
	var cap := _group(head, 0, 0.267, -0.006)
	cap.rotation_order = EULER_ORDER_XYZ
	cap.rotation = Vector3(0, 0.24, -0.13)
	_oval(cap, 0, 0.015, 0, 0.269, 0.136, 0.264, INK)
	_oval(cap, 0, -0.02, 0.17, 0.285, 0.024, 0.221, Color8(0x0e, 0x1a, 0x2e))
	_oval(cap, 0, 0.149, -0.027, 0.032, 0.018, 0.034, INK)
	for j in range(-1, 2):
		_box(cap, j * 0.036, 0.048, 0.248, 0.022, 0.056, 0.012, WHITE).rotation.z = -0.38
	beak = _group(head, 0, 0.018, 0.229)
	_tube(beak, Vector3.ZERO, Vector3(0, 0.002, 0.179), 0.063, ORANGE, 9, 0.012).scale.x = 1.22
	hand = _group(body); hand.name = "Hand"
	hand_l = _group(body); hand_l.name = "HandL"
	for mi in find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON

func _link(s: float, t2: float) -> Vector3:
	return Vector3(s * 0.205 * (1.0 - t2), 0.849 - 0.235 * t2, 0.2 + 0.206 * sin(t2 * PI / 2.0))

# ---------------- поведение ----------------
func stop_speech() -> void:
	talking = 0.0
	_voice.stop()

## Реплика: проигрывает запись (если есть) и показывает субтитр.
func say(voice_name: String, subtitle := "", dur := 0.0) -> float:
	stop_speech()
	var length := dur
	var s: AudioStream = Sfx.get_stream("yarik_" + voice_name) if voice_name != "" else null
	if s:
		_voice.stream = s; _voice.play()
		length = max(length, s.get_length())
	if length <= 0.0: length = 1.0 + subtitle.length() * 0.06
	talking = length
	if subtitle != "":
		if spoken.has_connections():
			spoken.emit("Ярик", subtitle, length)
		else:
			var hud = get_tree().get_first_node_in_group("hud")
			if hud: hud.subtitle("Ярик: " + subtitle, length)
	return length

func face(pos: Vector3) -> void:
	var d := pos - global_position
	target_yaw = atan2(d.x, d.z)

func walk_to(pos: Vector3, speed := 1.4) -> void:
	_start_move(pos, global_position.distance_to(pos) / speed, false)

## Перелёт по дуге через точку mid (или над серединой пути).
func fly_to(pos: Vector3, dur: float, mid := Vector3.INF) -> void:
	_start_move(pos, dur, true, mid)

func _start_move(pos: Vector3, dur: float, fly: bool, mid := Vector3.INF) -> void:
	_move_from = global_position; _move_to = pos; _move_t = 0.0; _move_dur = max(dur, 0.05)
	_move_mid = mid if mid != Vector3.INF else (_move_from + pos) * 0.5 + Vector3(0, 3.0 + _move_from.distance_to(pos) * 0.15, 0)
	flying = fly; walking = not fly
	# звук крыльев убран по просьбе владельца

func _process(dt: float) -> void:
	t += dt
	talking = max(0.0, talking - dt)
	if walking or flying:
		_move_t += dt / _move_dur
		var k: float = clamp(_move_t, 0.0, 1.0)
		var prev := global_position
		var p: Vector3
		if flying:
			var e := k * k * (3.0 - 2.0 * k)
			p = _move_from.lerp(_move_mid, e).lerp(_move_mid.lerp(_move_to, e), e)
		else:
			p = _move_from.lerp(_move_to, k)
			step += dt * 9.0
		global_position = p
		var d := p - prev
		if Vector2(d.x, d.z).length() > 0.0005: target_yaw = atan2(d.x, d.z)
		if k >= 1.0:
			walking = false; flying = false
			arrived.emit()
	elif look_target and not yaw_lock:
		face(look_target.global_position)
	if ext_speed > 0.15 and not walking and not flying:
		step += dt * (7.0 + ext_speed * 1.7)
	recoil = max(0.0, recoil - dt * 7.0)
	rotation.y = lerp_angle(rotation.y, target_yaw, min(1.0, dt * 9.0))
	_pose()

func _place_hand(h: Node3D, w: Node3D, side: float) -> void:
	if h == null: return
	var wb := w.basis.orthonormalized()
	h.transform = Transform3D(wb, w.position + wb * Vector3(0.03 * side, -0.395 * w.scale.y, -0.115))

func _pose() -> void:
	var run: float = clamp(ext_speed / 6.0, 0.0, 1.0) if not (walking or flying) else 0.0
	var moving := walking or run > 0.02
	var hop: float = abs(sin(step)) * 0.108 if walking else abs(sin(step)) * 0.17 * run
	var sink: float = 0.36 * crouch
	body.position.y = hop * (1.0 - crouch) + 0.011 * sin(t * 4.0) - sink
	body.rotation.z = 0.058 * sin(step) if walking else (0.07 * sin(step) * run if run > 0.02 else 0.017 * cos(t * 3.0))
	body.rotation.x = 0.28 if flying else (0.2 * run + 0.35 * crouch)
	head.position.z = 0.07 + (0.064 * cos(step * 2.0) if walking else (0.05 * cos(step * 2.0) * run if run > 0.02 else 0.019 * sin(t * 4.0)))
	var tk := talking > 0.0
	head.rotation.x = -0.32 if flying else (0.14 * cos(step * 2.0) if walking else (-0.2 * run - 0.25 * crouch if moving or crouch > 0.05 else -0.15 + 0.075 * sin(t * (12.0 if tk else 3.0))))
	head.rotation.z = 0.105 * sin(t * 2.1) + 0.076
	beak.rotation.x = 0.16 + 0.32 * abs(sin(t * 13.0)) if tk else 0.0
	for i in 2:
		var a := step + i * PI
		feet[i].position.z = -0.15 if flying else 0.016 + (0.113 * cos(a) if walking else 0.17 * cos(a) * run)
		feet[i].position.y = (0.18 if flying else 0.03 + (0.066 * max(0.0, sin(a)) if walking else 0.12 * max(0.0, sin(a)) * run)) + sink
		var sgn := 1.0 if i == 1 else -1.0
		var wz: float
		var wx := 0.0
		if flying: wz = 1.42 + 0.91 * sin(t * 21.0)
		elif walking: wz = 0.12 + 0.36 * hop * 6.0
		elif run > 0.02:
			wz = 0.16 + 0.1 * sin(step + i * PI)
			wx = 0.55 * run + 0.25 * sin(step + i * PI)   # крылья назад, как при беге
		elif tk and i == 1: wz = 0.82 + 0.18 * sin(t * 8.0)
		else: wz = 0.06 * cos(t * 3.0)
		wings[i].rotation = Vector3(wx, 0.0, sgn * wz)
	if arm_aim > 0.001:
		# правое крыло с пистолетом: вперёд, ствол вдоль крыла; отдача поднимает ствол и тянет крыло к телу
		var e: float = arm_elev + recoil * 0.34
		var w: Node3D = wings[1]
		var target := Vector3(-(PI * 0.5 + e), arm_yaw, 0.05)
		w.rotation = w.rotation.lerp(target, clamp(arm_aim, 0.0, 1.0))
		w.scale = Vector3(1.0, 1.0 + 0.45 * arm_aim, 1.0)    # рука вытянута вперёд
	else:
		wings[1].scale = Vector3.ONE
		if pose_r_k > 0.001:
			wings[1].rotation = wings[1].rotation.lerp(pose_r, clamp(pose_r_k, 0.0, 1.0))
	if pose_l_k > 0.001:
		wings[0].rotation = wings[0].rotation.lerp(pose_l, clamp(pose_l_k, 0.0, 1.0))
	_place_hand(hand, wings[1], 1.0)
	_place_hand(hand_l, wings[0], -1.0)
	if recoil > 0.0:
		body.position.z = -0.045 * recoil
	else:
		body.position.z = 0.0
