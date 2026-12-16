extends CharacterBody3D
## Человек: мирный житель («civilian»), ППС («police») или SWAT («swat»).
## Модели Microsoft Rocketbox (MIT), анимации Rocketbox + процедурные добавки (pose_fx.gd),
## руки на автомате — TwoBoneIK3D, рэгдолл — PhysicalBoneSimulator3D + 14 PhysicalBone3D.
##
## Хитбоксы = кости рэгдолла: пока жив — кинематика на слое 2, после смерти — слой 5.
## Попадание: bullet_hit(info) у кости -> on_bullet(); зоны head/torso/arm/leg.
## Ранение — пружинный «вздрог» кости и корпуса; смерть — полный рэгдолл;
## SWAT от попадания падает (рэгдолл) и через 1.5–2.3 с встаёт (блендинг рэгдолл -> анимация).

signal died(actor: Node)
signal knocked_down(actor: Node)
signal hit(actor: Node, info: Dictionary)
signal got_up(actor: Node)
signal arrived(actor: Node)

const Gore := preload("res://scripts/actors/gore.gd")
const WeaponProp := preload("res://scripts/actors/weapon_prop.gd")
const PoseFx := preload("res://scripts/actors/pose_fx.gd")
const Hitbox := preload("res://scripts/actors/hitbox.gd")
const BodyManager := preload("res://scripts/actors/body_manager.gd")
const ANIMS := preload("res://assets/characters/anims/rocketbox_anims.res")
## Бой: стрельба стоя/из приседа/с колена, реакции на попадания, смерти, спринт (ретаргет Kevin Iglesias + Quaternius UAL,
## см. streams/анимации/README.md). Нет файла — работают прежние процедурные позы.
const COMBAT_PATH := "res://assets/characters/anims/rocketbox_combat.res"
const CHAR_DIR := "res://assets/characters/"

const MODELS := {
	"civilian": ["Male_Adult_01", "Male_Adult_03", "Male_Adult_04", "Male_Adult_06", "Male_Adult_07",
		"Male_Adult_08", "Male_Adult_09", "Male_Adult_10", "Male_Adult_12", "Male_Adult_13", "Male_Adult_18",
		"Female_Adult_01", "Female_Adult_02", "Female_Adult_04", "Female_Adult_07", "Female_Adult_13",
		"Female_Adult_17"],
	"police": ["Police_Male_01", "Police_Male_03", "Security_Male_01"],
	"swat": ["Police_Male_02"],
}
const HP := {"civilian": 100.0, "police": 100.0, "swat": 300.0}
const ZONE_MULT := {"head": 4.0, "torso": 1.0, "arm": 0.45, "leg": 0.6}
const WALK_SPEED := 1.45
const RUN_SPEED := 3.3
const SPRINT_SPEED := 5.4
const GRAVITY := 12.0
## Стрельба полиции (как в kvartal-12: скорость пули, разброс, урон, очередь)
const SHOT := {
	"police": {"speed": 66.0, "spread": 0.032, "damage": 15.0, "gap": 0.17},
	"swat": {"speed": 84.0, "spread": 0.023, "damage": 12.0, "gap": 0.13},
}

static var all: Array = []   # все живые и мёртвые актёры (для расталкивания)

var kind := "civilian"
var variant := ""            # имя модели; пусто = случайная своего типа
var female := false
var alive := true
var state := "idle"          # idle | move | down | knocked | rising
var hp := 100.0
var knock_acc := 0.0
var wounds := 0
var limp := 0.0
var fleeing := false
var use_nav := true          # false: идти по прямой к цели
var nav_map := RID()         # своя карта навигации (интерьер школы, school_nav.gd); пусто — карта мира
var frozen := false          # труп заморожен в позе (body_manager.gd)
var kneel_pref := false      # стреляет с колена, а не из приседа
var react_t := 0.0           # идёт реакция на попадание
var react_anim := ""
var shot_t := 0.0            # идёт анимация выстрела
## Клипы смерти гасили импульс пули и взрыва (владелец: «раньше разлетались, а сейчас нет»). Выключены: сразу рэгдолл с полным импульсом.
static var death_clips := false
var death_anim := ""         # клип смерти (state == "dying")
var death_t := 0.0
var death_len := 0.0
var _death_dir := Vector3.FORWARD
var _death_yaw_to := 0.0
var _combat := false         # библиотека "cb" подключена

var model: Node3D
var skel: Skeleton3D
var anim: AnimationPlayer
var sim: PhysicalBoneSimulator3D
var fx: Node      # pose_fx EARLY
var fx_late: Node # pose_fx LATE
var ik: TwoBoneIK3D
var weapon: Node3D
var hitboxes: Array[PhysicalBone3D] = []
var hb_by_bone := {}
var nav: NavigationAgent3D

var goal := Vector3.ZERO
var has_goal := false
var pace := 0                # 0 шаг, 1 бег, 2 спринт
var cover := false           # присесть по прибытии
var crouch_wanted := false
var aim_node: Node3D = null
var aim_hold := false        # держать оружие у плеча без стрельбы
var burst_left := 0
var burst_t := 0.0
var yaw := 0.0
var knock_t := 0.0
var rise_t := 0.0
var _cur_anim := ""
var _anim_acc := 0.0
var _anim_frame := 0
var _built := false
var _scream_t := 0.0
var _pool_done := false
var _nav_ok := false

func configure(k: String, model_name := "") -> void:
	kind = k
	variant = model_name
	if is_inside_tree() and not _built: _build()

func _ready() -> void:
	add_to_group("actor")
	if not _built: _build()

func _exit_tree() -> void:
	all.erase(self)

# ---------------------------------------------------------------- сборка

func _build() -> void:
	_built = true
	add_to_group(kind)
	all.append(self)
	hp = HP.get(kind, 100.0)
	collision_layer = 0
	collision_mask = 1 | 4
	var cs := CollisionShape3D.new(); var cap := CapsuleShape3D.new()
	cap.radius = 0.26; cap.height = 1.7
	cs.shape = cap; cs.position.y = 0.85; add_child(cs)
	floor_snap_length = 0.4
	floor_max_angle = deg_to_rad(50)
	yaw = rotation.y

	var list: Array = MODELS.get(kind, MODELS["civilian"])
	if variant == "": variant = list[randi() % list.size()]
	female = variant.begins_with("Female")
	var ps: PackedScene = load(CHAR_DIR + variant + "/" + variant + ".fbx")
	model = ps.instantiate()
	model.rotation.y = PI            # модели смотрят в +Z, у нас «вперёд» = −Z
	add_child(model)
	skel = model.get_node("Skeleton3D")
	anim = model.get_node("AnimationPlayer")
	anim.add_animation_library("rb", ANIMS)
	if ResourceLoader.exists(COMBAT_PATH):
		anim.add_animation_library("cb", load(COMBAT_PATH))
		_combat = true
	kneel_pref = hash(variant + str(get_instance_id())) % 3 == 0
	anim.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
	for mi in skel.find_children("*", "MeshInstance3D", true, false):
		_apply_materials(mi as MeshInstance3D)
		(mi as MeshInstance3D).layers = Gore.WOUND_LAYER
	for att in skel.find_children("*", "BoneAttachment3D", false, false):
		att.queue_free()

	fx = PoseFx.new(); fx.name = "PoseFx"; fx.setup(PoseFx.EARLY, self)
	skel.add_child(fx)
	if kind == "police" or kind == "swat":
		weapon = WeaponProp.new(); weapon.name = "Weapon"
		add_child(weapon); weapon.build(kind == "swat")
		fx.weapon = weapon
		_build_ik()
	_build_ragdoll()
	fx_late = PoseFx.new(); fx_late.name = "PoseFxLate"; fx_late.setup(PoseFx.LATE, self)
	skel.add_child(fx_late)

	nav = NavigationAgent3D.new()
	nav.path_desired_distance = 0.7
	nav.target_desired_distance = 0.5
	nav.radius = 0.35
	nav.path_max_distance = 3.0
	add_child(nav)
	_play(_idle_anim(), 0.0)
	anim.seek(randf() * 5.0, true)

static var _mat_cache := {}

func _apply_materials(mi: MeshInstance3D) -> void:
	var mesh := mi.mesh
	for s in mesh.get_surface_count():
		var src := mesh.surface_get_material(s)
		var sname := src.resource_name if src else ""
		if sname == "": continue
		var key := variant + "/" + sname
		if not _mat_cache.has(key):
			var m := StandardMaterial3D.new()
			var base := CHAR_DIR + variant + "/" + sname.replace("equpiment", "equipment")  # опечатка в FBX Police_Male_03
			var col: Texture2D = _tex(base + "_color")
			m.albedo_texture = col
			m.roughness = 0.82
			var nrm: Texture2D = _tex(base + "_normal")
			if nrm:
				m.normal_enabled = true; m.normal_texture = nrm; m.normal_scale = 0.8
			if sname.ends_with("_opacity"):
				m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
				m.alpha_scissor_threshold = 0.45
				m.cull_mode = BaseMaterial3D.CULL_DISABLED
			if sname.ends_with("_head"):
				m.roughness = 0.62
			if sname.ends_with("_pistol") or sname.ends_with("_equipment") or sname.ends_with("_helmet"):
				m.roughness = 0.5
			_mat_cache[key] = m
		mi.set_surface_override_material(s, _mat_cache[key])

func _tex(base: String) -> Texture2D:
	for ext in [".jpg", ".png"]:
		if ResourceLoader.exists(base + ext): return load(base + ext)
	return null

func _build_ik() -> void:
	ik = TwoBoneIK3D.new(); ik.name = "ArmsIK"
	skel.add_child(ik)
	var pole_r := Marker3D.new(); pole_r.name = "PoleR"; pole_r.position = Vector3(0.5, -0.45, 0.25)
	var pole_l := Marker3D.new(); pole_l.name = "PoleL"; pole_l.position = Vector3(-0.45, -0.5, -0.2)
	weapon.add_child(pole_r); weapon.add_child(pole_l)
	ik.set_setting_count(2)
	var sides := [["R", weapon.grip, pole_r], ["L", weapon.fore, pole_l]]
	for i in 2:
		var s: String = sides[i][0]
		ik.set_root_bone_name(i, "Bip01 %s UpperArm" % s)
		ik.set_middle_bone_name(i, "Bip01 %s Forearm" % s)
		ik.set_end_bone_name(i, "Bip01 %s Hand" % s)
		ik.set_target_node(i, ik.get_path_to(sides[i][1]))
		ik.set_pole_node(i, ik.get_path_to(sides[i][2]))

## Кости рэгдолла: [кость, конец (кость или ""), форма, радиус/размер, зона, масса, сустав]
const RAG := [
	["Bip01 Pelvis", "", "box", Vector3(0.32, 0.2, 0.22), "torso", 11.0, "none"],
	["Bip01 Spine", "Bip01 Spine2", "box", Vector3(0.3, 0.0, 0.2), "torso", 10.0, "spine"],
	["Bip01 Spine2", "Bip01 Neck", "box", Vector3(0.36, 0.0, 0.23), "torso", 13.0, "spine"],
	["Bip01 Head", "", "sphere", Vector3(0.115, 0, 0), "head", 5.0, "neck"],
	["Bip01 L UpperArm", "Bip01 L Forearm", "capsule", Vector3(0.055, 0, 0), "arm", 2.5, "shoulder"],
	["Bip01 R UpperArm", "Bip01 R Forearm", "capsule", Vector3(0.055, 0, 0), "arm", 2.5, "shoulder"],
	["Bip01 L Forearm", "Bip01 L Hand", "capsule", Vector3(0.045, 0, 0), "arm", 1.6, "elbow"],
	["Bip01 R Forearm", "Bip01 R Hand", "capsule", Vector3(0.045, 0, 0), "arm", 1.6, "elbow"],
	["Bip01 L Thigh", "Bip01 L Calf", "capsule", Vector3(0.085, 0, 0), "leg", 8.0, "hip"],
	["Bip01 R Thigh", "Bip01 R Calf", "capsule", Vector3(0.085, 0, 0), "leg", 8.0, "hip"],
	["Bip01 L Calf", "Bip01 L Foot", "capsule", Vector3(0.062, 0, 0), "leg", 4.0, "knee"],
	["Bip01 R Calf", "Bip01 R Foot", "capsule", Vector3(0.062, 0, 0), "leg", 4.0, "knee"],
	["Bip01 L Foot", "Bip01 L Toe0", "capsule", Vector3(0.045, 0, 0), "leg", 1.0, "ankle"],
	["Bip01 R Foot", "Bip01 R Toe0", "capsule", Vector3(0.045, 0, 0), "leg", 1.0, "ankle"],
]

func _build_ragdoll() -> void:
	sim = PhysicalBoneSimulator3D.new(); sim.name = "Ragdoll"
	skel.add_child(sim)
	var fwd := Vector3(0, 0, 1)   # «вперёд» модели в пространстве скелета
	for d in RAG:
		var bname: String = d[0]
		var b := skel.find_bone(bname)
		if b < 0: continue
		var g := skel.get_bone_global_rest(b)
		var center := g.origin
		var dir := Vector3.UP
		var length := 0.0
		if d[1] != "":
			var e := skel.get_bone_global_rest(skel.find_bone(d[1])).origin
			if bname.ends_with("Forearm"): e += (e - g.origin).normalized() * 0.09
			dir = e - g.origin
			length = dir.length()
			dir = dir / max(length, 0.001)
			center = (g.origin + e) * 0.5
		elif d[2] == "sphere":
			center = g.origin + Vector3(0, 0.09, 0.02)
		elif bname.ends_with("Pelvis"):
			center = g.origin + Vector3(0, -0.02, 0)
		var basis := Basis()
		if d[2] == "capsule": basis = _basis_y(dir)
		var body_t := Transform3D(basis, center)
		var pb: PhysicalBone3D = Hitbox.new()
		pb.name = bname.replace("Bip01 ", "").replace(" ", "")
		pb.bone_name = bname
		pb.actor = self
		pb.zone = d[4]
		pb.mass = d[5]
		pb.friction = 0.8
		pb.linear_damp = 0.15
		pb.angular_damp = 2.0
		pb.collision_layer = 2
		pb.collision_mask = 0
		pb.body_offset = g.affine_inverse() * body_t
		var cs := CollisionShape3D.new()
		var sz: Vector3 = d[3]
		match d[2]:
			"box":
				var bs := BoxShape3D.new()
				bs.size = Vector3(sz.x, length + 0.04 if length > 0 else sz.y, sz.z)
				cs.shape = bs
			"sphere":
				var ss := SphereShape3D.new(); ss.radius = sz.x; cs.shape = ss
			_:
				var c := CapsuleShape3D.new(); c.radius = sz.x
				c.height = max(length + sz.x * 0.6, sz.x * 2.0 + 0.01)
				cs.shape = c
		pb.add_child(cs)
		# Сустав в начале кости. X сустава — вдоль кости (ось скручивания конуса),
		# Z — ось сгиба для шарниров (колено/локоть).
		var jtype: String = d[6]
		var jx := dir if d[1] != "" else Vector3.UP
		var jz := jx.cross(fwd)
		if jz.length() < 0.1: jz = Vector3.RIGHT
		jz = jz.normalized()
		var jy := jz.cross(jx).normalized()
		var jb := Basis(jx, jy, jz)
		pb.joint_offset = Transform3D(basis.inverse() * jb, body_t.affine_inverse() * g.origin)
		match jtype:
			"none":
				pb.joint_type = PhysicalBone3D.JOINT_TYPE_NONE
			"knee", "elbow":
				pb.joint_type = PhysicalBone3D.JOINT_TYPE_HINGE
				pb.set("joint_constraints/angular_limit_enabled", true)
				if jtype == "knee":
					pb.set("joint_constraints/angular_limit_upper", 2.0)
					pb.set("joint_constraints/angular_limit_lower", -135.0)
				else:
					pb.set("joint_constraints/angular_limit_upper", 140.0)
					pb.set("joint_constraints/angular_limit_lower", -2.0)
			_:
				pb.joint_type = PhysicalBone3D.JOINT_TYPE_CONE
				var spans := {"spine": [22.0, 15.0], "neck": [40.0, 35.0], "shoulder": [80.0, 50.0],
					"hip": [65.0, 25.0], "ankle": [25.0, 10.0]}
				var sp: Array = spans.get(jtype, [30.0, 20.0])
				pb.set("joint_constraints/swing_span", sp[0])
				pb.set("joint_constraints/twist_span", sp[1])
		sim.add_child(pb)
		hitboxes.append(pb)
		hb_by_bone[b] = pb

static func _basis_y(d: Vector3) -> Basis:
	var y := d.normalized()
	var ref := Vector3.FORWARD if abs(y.dot(Vector3.FORWARD)) < 0.9 else Vector3.RIGHT
	var x := ref.cross(y).normalized()
	var z := x.cross(y).normalized()
	return Basis(x, y, z)

# ---------------------------------------------------------------- публичный API

func move_to(pos: Vector3) -> void:
	_go(pos, 0, false)

func run_to(pos: Vector3) -> void:
	_go(pos, 2 if fleeing else 1, false)

func take_cover(pos: Vector3) -> void:
	_go(pos, 1, true)

func stop() -> void:
	has_goal = false

## Целиться и выпустить очередь (ППС 1–2 выстрела, SWAT 3). null — опустить оружие.
func shoot_at(target: Node3D) -> void:
	aim_node = target
	if target == null or weapon == null or not alive:
		burst_left = 0; return
	burst_left = 3 if kind == "swat" else 1 + int(randf() < 0.45)
	burst_t = max(burst_t, 0.28)

## Держать цель на мушке без стрельбы (true) или опустить (false).
func aim_at(target: Node3D, hold := true) -> void:
	aim_node = target
	aim_hold = hold

func panic(from_pos: Vector3) -> void:
	if not alive or kind != "civilian": return
	var first := not fleeing
	fleeing = true
	var away := global_position - from_pos; away.y = 0
	if away.length() < 0.1: away = Vector3(randf() - 0.5, 0, randf() - 0.5)
	away = away.normalized().rotated(Vector3.UP, randf_range(-0.8, 0.8))
	if first: _scream_t = randf_range(0.1, 1.2)
	_go(global_position + away * randf_range(14.0, 28.0), 2, false)

func is_down() -> bool:
	return state == "down" or state == "knocked"

## Взрывная волна (зовёт поток «Техника»): power 1 ≈ взрыв машины.
## Ближе 4.5*power м — смерть, ближе 9*power — сбивает с ног (SWAT встаёт), дальше — толчок.
func apply_blast(pos: Vector3, power: float) -> void:
	var c := global_position + Vector3(0, 1.0, 0)
	var d := c.distance_to(pos)
	var r_kill := 4.5 * power
	var r_knock := 9.0 * power
	if d > r_knock * 1.6: return
	var dir := (c - pos); dir.y = 0
	dir = (dir.normalized() + Vector3(0, 0.6, 0)).normalized()
	var strength: float = clamp(1.0 - d / (r_knock * 1.6), 0.0, 1.0) * 9.0 * power
	var pelvis: PhysicalBone3D = hitboxes[0]
	if not alive:
		if wake_body(true):
			for hb in hitboxes: hb.apply_central_impulse(dir * strength * hb.mass * 0.6)
		return
	if d < r_kill:
		hp = 0
		_die(dir, strength * 1.2, pelvis, pelvis.global_position, false)
	elif d < r_knock:
		hp -= 40.0 * power
		if hp <= 0 or kind == "civilian":
			_die(dir, strength, pelvis, pelvis.global_position, false)
		else:
			_knock(dir, strength, pelvis, pelvis.global_position)
	else:
		if fx: fx.kick(skel.find_bone("Bip01 Spine2"), Vector3.UP.cross(dir).normalized(), 3.0)
		panic(pos)

## Периодический урон без импульса и эффектов попадания.
func apply_fire(amount: float) -> void:
	if not alive or amount <= 0.0 or hitboxes.is_empty(): return
	hp = maxf(0.0, hp - amount)
	if hp <= 0.0:
		_die(Vector3.UP, 0.0, hitboxes[0], hitboxes[0].global_position, false)

# ---------------------------------------------------------------- попадания

func on_bullet(hb: PhysicalBone3D, info: Dictionary) -> bool:
	var vel: Vector3 = info.get("velocity", Vector3.FORWARD)
	var dir := vel.normalized()
	var pos: Vector3 = info.get("position", hb.global_position)
	var nrm: Vector3 = info.get("normal", -dir)
	var dmg: float = info.get("damage", 50.0)
	var zone: String = hb.zone
	var force: float = clamp(dmg / 100.0, 0.25, 1.0)
	if wounds < 10 or not alive:
		Gore.wound(hb, pos, nrm, 0.11 + 0.06 * force)
	wounds += 1
	var sc := get_tree().current_scene
	Gore.spray(sc, pos, dir, 10 + int(12 * force))
	Gore.spray(sc, pos, nrm, 5)
	if not alive:
		if frozen:
			BodyManager.of(get_tree()).wake(self, hb, dir * 55.0 * force, pos)
		else:
			hb.apply_impulse(dir * 55.0 * force, pos - hb.global_position)
		return true
	info["is_target"] = true
	var plate := kind == "swat" and zone == "torso"
	if plate:
		Sfx.play_at("metal", pos, -6.0)
	else:
		Sfx.play_at("hit", pos, -14.0)
	var mult: float = ZONE_MULT.get(zone, 1.0)
	if plate: mult = 0.75
	hp -= dmg * mult
	knock_acc += dmg * mult
	info["zone"] = zone
	info["killed"] = hp <= 0.0
	hit.emit(self, info)
	if kind == "civilian":
		if randf() < 0.7: _scream(1.5)
		panic(pos - dir * 30.0)
	if hp <= 0.0:
		_die(dir, 30.0 + 50.0 * force, hb, pos)
		return true
	# ранение: пружинный вздрог кости и корпуса
	var axis := Vector3.UP.cross(dir)
	if axis.length() < 0.1: axis = global_basis.x
	axis = axis.normalized()
	if _combat and not (kind == "swat" and (dmg >= 50.0 or knock_acc >= 90.0)):
		_react(zone)
	fx.kick(skel.find_bone(hb.bone_name), axis, 14.0 * force)
	fx.kick(skel.find_bone("Bip01 Spine2"), axis, 6.0 * force)
	fx.kick(skel.find_bone("Bip01 Spine"), axis, 3.0 * force)
	velocity += Vector3(dir.x, 0, dir.z) * 1.2 * force
	if zone == "leg": limp = min(1.0, limp + 0.5)
	if kind == "swat" and (dmg >= 50.0 or knock_acc >= 90.0):
		_knock(dir, 22.0 + 30.0 * force, hb, pos)
	return true

func _scream(gain := 1.0) -> void:
	var n := "scream%d" % (randi() % 8)
	Sfx.play_at(n, global_position + Vector3(0, 1.6, 0), -4.0 + 6.0 * log(gain) / log(10.0))

func _start_ragdoll(dir: Vector3, power: float, at: PhysicalBone3D, at_pos: Vector3) -> void:
	if ik: ik.active = false
	for hb in hitboxes:
		hb.collision_layer = 16
		hb.collision_mask = 1 | 4
	sim.physical_bones_start_simulation()
	var v := velocity
	for hb in hitboxes:
		hb.linear_velocity = v
	at.apply_impulse(dir * power, at_pos - at.global_position)
	hitboxes[0].apply_central_impulse(dir * power * 0.4)
	anim.pause()
	# труп (а не сбитый SWAT) ставим на учёт менеджера тел только когда рэгдолл реально пошёл
	# (при анимации смерти из потока «Анимации» это позже _die)
	if not alive and BodyManager.enabled:
		var bm := BodyManager.of(get_tree())
		bm.make_room(self)
		bm.track(self)

func _die(dir: Vector3, power: float, at: PhysicalBone3D, at_pos: Vector3, use_anim := true) -> void:
	if not alive: return
	var was_knocked := state == "knocked"
	var clip := ""
	if death_clips and use_anim and _combat and state in ["idle", "move"] and power < 95.0:
		clip = _pick_death(dir)
	alive = false
	state = "down"
	burst_left = 0
	has_goal = false
	collision_mask = 0
	remove_from_group(kind)
	if clip != "":
		_begin_death(clip, dir)
	elif not was_knocked:
		_start_ragdoll(dir, power, at, at_pos)
	else:
		at.apply_impulse(dir * power, at_pos - at.global_position)
	all.erase(self)      # мёртвые не участвуют в расталкивании (O(n²) по куче трупов)
	if was_knocked and BodyManager.enabled: BodyManager.of(get_tree()).track(self)   # остальные попадают в учёт в _start_ragdoll
	if weapon and is_instance_valid(weapon):
		weapon.drop(velocity)
		weapon = null
		fx.weapon = null
	if kind == "civilian" and randf() < 0.5: _scream(2.0)
	died.emit(self)
	get_tree().create_timer(maxf(1.4, death_len * 0.8), false).timeout.connect(_make_pool)

## Разбудить замороженный труп (взрыв и т.п.). true — тело подвижно, можно толкать.
func wake_body(force := false) -> bool:
	return not frozen or BodyManager.of(get_tree()).wake(self, null, Vector3.ZERO, Vector3.ZERO, force)

func _make_pool() -> void:
	if _pool_done or not is_inside_tree(): return
	_pool_done = true
	var p: Vector3 = (hitboxes[1] as Node3D).global_position
	var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 0.5, 0), p + Vector3(0, -2.5, 0), 1)
	var r := get_world_3d().direct_space_state.intersect_ray(q)
	var floor_p: Vector3 = r.position if r else Vector3(p.x, global_position.y, p.z)
	Gore.pool(get_tree().current_scene, floor_p, randf_range(0.8, 1.3))

func _knock(dir: Vector3, power: float, at: PhysicalBone3D, at_pos: Vector3) -> void:
	if state == "knocked": return
	state = "knocked"
	knock_acc = 0.0
	knock_t = randf_range(1.5, 2.3)
	burst_left = 0
	if weapon:
		var gt := weapon.global_transform
		var fore: Node3D = hitboxes[7]   # правое предплечье
		weapon.reparent(fore)
		weapon.global_transform = gt
	_start_ragdoll(dir, power, at, at_pos)
	knocked_down.emit(self)

func _get_up() -> void:
	var pelvis: Node3D = hitboxes[0]
	var head: Node3D = hitboxes[3]
	var chest: Node3D = hitboxes[2]
	var p := pelvis.global_position
	var to_head := head.global_position - p; to_head.y = 0
	# лицом вверх или вниз: «вперёд» груди в мире
	var cb := skel.get_bone_global_rest(skel.find_bone("Bip01 Spine2")).basis
	var chest_fwd := (chest.global_basis * (chest as PhysicalBone3D).body_offset.basis.inverse() * cb.inverse() * Vector3(0, 0, 1))
	var face_dir := -to_head if chest_fwd.y > 0.0 else to_head
	if face_dir.length() < 0.05: face_dir = -global_basis.z
	fx_late.begin_blend_from_current(1.15)
	sim.physical_bones_stop_simulation()
	for hb in hitboxes:
		hb.collision_layer = 2; hb.collision_mask = 0
	var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 0.8, 0), p + Vector3(0, -3, 0), 1)
	var r := get_world_3d().direct_space_state.intersect_ray(q)
	global_position = Vector3(p.x, r.position.y if r else global_position.y, p.z)
	yaw = atan2(-face_dir.x, -face_dir.z)
	rotation.y = yaw
	velocity = Vector3.ZERO
	state = "rising"
	rise_t = 1.25
	anim.play()
	_play("rb/m_crouch_idle", 0.0)
	if weapon and weapon.get_parent() != self:
		weapon.reparent(self)
	if ik: ik.active = true

# ---------------------------------------------------------------- движение и анимация

## Клип смерти по направлению пули: тело падает туда, куда толкнула пуля (актёр доворачивается до 70°).
func _pick_death(dir: Vector3) -> String:
	var lib: AnimationLibrary = anim.get_animation_library("cb")
	var d := Vector2(dir.x, dir.z)
	if d.length() < 0.05: d = Vector2(-sin(yaw), -cos(yaw))
	d = d.normalized()
	var best := ""
	var best_a := 99.0
	var best_yaw := 0.0
	for n in ["death_a", "death_b", "death_c", "death_d"]:
		var fall: Vector2 = lib.get_animation(n).get_meta("fall", Vector2.ZERO)
		# падение в пространстве актёра (модель повёрнута на PI), затем в мир
		var f := Vector2(-fall.x, -fall.y).rotated(-yaw)   # (x,z) -> мир; rotated по оси Y инвертирует знак
		var da := wrapf(atan2(d.x, d.y) - atan2(f.x, f.y), -PI, PI)
		var pen := randf() * 0.35      # разнообразие: не всегда лучший клип
		if absf(da) + pen < best_a:
			best_a = absf(da) + pen; best = n; best_yaw = da
	_death_yaw_to = yaw + clampf(best_yaw, -1.2, 1.2)
	return best

func _begin_death(clip: String, dir: Vector3) -> void:
	state = "dying"
	collision_mask = 1 | 4   # пока играет анимация, капсула стоит на земле
	death_anim = "cb/" + clip
	death_t = 0.0
	_death_dir = dir
	if ik: ik.active = false
	fx.aim_weight = 0.0
	crouch_wanted = false
	var an := anim.get_animation(death_anim)
	death_len = an.length
	anim.speed_scale = 1.0
	anim.play(death_anim, 0.08)
	_cur_anim = death_anim

func _dying(dt: float) -> void:
	death_t += dt
	yaw = lerp_angle(yaw, _death_yaw_to, clampf(dt * 9.0, 0.0, 1.0))
	rotation.y = yaw
	velocity.x = move_toward(velocity.x, 0.0, dt * 12.0)
	velocity.z = move_toward(velocity.z, 0.0, dt * 12.0)
	velocity.y = -0.5 if is_on_floor() else velocity.y - GRAVITY * dt
	move_and_slide()
	anim.advance(dt)
	if death_t >= death_len + 0.05:
		# анимация упала на землю: дальше обычный рэгдолл (по трупам стреляют, толкают взрывом)
		state = "down"
		collision_mask = 0
		_start_ragdoll(_death_dir, 0.0, hitboxes[0], hitboxes[0].global_position)

## Реакция на несмертельное попадание: короткий клип поверх шага/стойки.
func _react(zone: String) -> void:
	if state != "idle" and state != "move": return
	if react_t > 0.15: return
	var n := "hit_head" if zone == "head" else ("hit_chest" if zone == "torso" else ("hit_a" if randf() < 0.5 else "hit_b"))
	react_anim = "cb/" + n
	react_t = anim.get_animation(react_anim).length
	_cur_anim = ""

## Ходить по навигационной карте map (школа). Агент остаётся на ней, пока актёр жив.
func use_nav_map(map: RID) -> void:
	nav_map = map
	use_nav = map.is_valid()
	if nav: nav.set_navigation_map(map)

func _go(pos: Vector3, p: int, c: bool) -> void:
	if not alive: return
	goal = pos; has_goal = true; pace = p; cover = c
	crouch_wanted = false
	var map := nav_map if nav_map.is_valid() else get_world_3d().navigation_map
	_nav_ok = use_nav and not NavigationServer3D.map_get_regions(map).is_empty()
	if _nav_ok: nav.target_position = pos

func _physics_process(dt: float) -> void:
	if not _built: return
	match state:
		"down":
			return
		"dying":
			_dying(dt)
			return
		"knocked":
			knock_t -= dt
			if knock_t <= 0.0 and hitboxes[0].linear_velocity.length() < 1.2 or knock_t < -1.5:
				_get_up()
			return
		"rising":
			rise_t -= dt
			if rise_t <= 0.0:
				state = "idle"
				got_up.emit(self)
	react_t = max(0.0, react_t - dt)
	shot_t = max(0.0, shot_t - dt)
	_move(dt)
	_shooting(dt)
	if fleeing and kind == "civilian":
		_scream_t -= dt
		if _scream_t <= 0.0:
			_scream_t = randf_range(2.5, 8.0)
			if randf() < 0.6: _scream()

func _move(dt: float) -> void:
	var want := Vector3.ZERO
	if has_goal and state != "rising":
		var target := goal
		if _nav_ok and not nav.is_navigation_finished():
			target = nav.get_next_path_position()
		var to := target - global_position; to.y = 0
		var rest := goal - global_position; rest.y = 0
		if rest.length() < 0.45:
			has_goal = false
			if cover: crouch_wanted = true
			arrived.emit(self)
		else:
			var spd: float = [WALK_SPEED, RUN_SPEED, SPRINT_SPEED][pace]
			spd *= 1.0 - 0.45 * limp
			if rest.length() < 1.5 and pace > 0: spd = max(WALK_SPEED, spd * rest.length() / 1.5)
			if to.length() > 0.01: want = to.normalized() * spd
	# расталкивание соседей
	var push := Vector3.ZERO
	for o in all:
		if o == self or not o.alive or o.state == "down": continue
		var d: Vector3 = global_position - o.global_position; d.y = 0
		var l := d.length()
		if l < 0.75 and l > 0.001: push += d / l * (0.75 - l) * 4.0
	want += push
	var acc := 10.0 if want.length() > velocity.length() else 7.0
	var hv := Vector3(velocity.x, 0, velocity.z).lerp(want, clamp(acc * dt, 0.0, 1.0))
	velocity.x = hv.x; velocity.z = hv.z
	if is_on_floor(): velocity.y = -0.5
	else: velocity.y -= GRAVITY * dt
	_step_up(want, dt)
	move_and_slide()
	# поворот: по ходу, иначе к цели
	var face := yaw
	if hv.length() > 0.4 and not (aim_node and burst_left > 0 and hv.length() < 2.0):
		face = atan2(-hv.x, -hv.z)
	elif aim_node and is_instance_valid(aim_node):
		var t := aim_node.global_position - global_position
		face = atan2(-t.x, -t.z)
	yaw = lerp_angle(yaw, face, clamp(dt * 7.0, 0.0, 1.0))
	rotation.y = yaw
	if limp > 0.0: limp = max(0.0, limp - dt * 0.02)

## Ступенька до ~0.4 м (кромка площадки лестницы, порог): без неё CharacterBody3D упирается в уступ.
func _step_up(hv: Vector3, dt: float) -> void:
	if hv.length() < 0.8 or not is_on_floor(): return
	var dir := hv.normalized() * 0.25
	if not test_move(global_transform, dir): return
	var raised := global_transform; raised.origin.y += 0.42
	if test_move(raised, dir): return
	global_position.y += minf(0.42, 4.5 * dt)

func _aim_point(n: Node3D) -> Vector3:
	if n.has_method("aim_point"): return n.aim_point()
	var h = n.get("head")
	if h is Node3D: return (h as Node3D).global_position - Vector3(0, 0.25, 0)
	return n.global_position + Vector3(0, 1.3, 0)

func _shooting(dt: float) -> void:
	if fx == null: return
	var aiming := weapon != null and aim_node != null and is_instance_valid(aim_node) \
		and (burst_left > 0 or aim_hold) and state == "idle" and Vector2(velocity.x, velocity.z).length() < 2.0
	var w := 1.0 if aiming else 0.0
	fx.aim_weight = move_toward(fx.aim_weight, w, dt * 4.0)
	if aim_node and is_instance_valid(aim_node) and weapon:
		var tp := _aim_point(aim_node)
		var sh := global_position + Vector3(0, 1.4 - (0.45 if crouch_wanted and burst_left == 0 else 0.0), 0)
		var d := tp - sh
		fx.aim_pitch = atan2(d.y, Vector2(d.x, d.z).length())
		var want_yaw := atan2(-d.x, -d.z)
		fx.aim_yaw = clamp(wrapf(want_yaw - yaw, -PI, PI), -0.7, 0.7)
	if fleeing and kind == "civilian":
		fx.lean = move_toward(fx.lean, 0.25 if Vector2(velocity.x, velocity.z).length() > 3.0 else 0.0, dt)
	if burst_left > 0 and aiming:
		burst_t -= dt
		if burst_t <= 0.0 and fx.aim_weight > 0.85:
			_fire_one()
			burst_left -= 1
			burst_t = SHOT[kind]["gap"]

func _fire_one() -> void:
	var cfg: Dictionary = SHOT[kind]
	var origin: Vector3 = weapon.muzzle.global_position
	var dir := (_aim_point(aim_node) - origin).normalized()
	var spread: float = cfg["spread"]
	dir += Vector3(randf_range(-spread, spread), randf_range(-spread, spread) * 0.9, randf_range(-spread, spread))
	dir = dir.normalized()
	Ballistics.fire(origin, dir * cfg["speed"], 1.0, 0.0, cfg["damage"], "police", true)
	weapon.fire_flash()
	if _combat:
		shot_t = 0.35
		_cur_anim = ""   # перезапуск клипа выстрела при каждом выстреле очереди
	Sfx.shot(origin, "swat" if kind == "swat" else "police")
	fx.kick(skel.find_bone("Bip01 Spine2"), global_basis.x, -2.5)

func _idle_anim() -> String:
	if fleeing: return "rb/f_idle_nervous_01" if female else "rb/m_idle_nervous_01"
	if kind == "civilian":
		return "rb/f_idle_neutral_01" if female else ("rb/m_idle_look_around_01" if hash(variant) % 2 == 0 else "rb/m_idle_neutral_01")
	return "rb/m_idle_neutral_01"

func _play(n: String, blend := 0.25) -> void:
	if n == _cur_anim: return
	_cur_anim = n
	anim.play(n, blend)

func _process(dt: float) -> void:
	if not _built or state == "down" or state == "knocked": return
	var hs := Vector2(velocity.x, velocity.z).length()
	var a := ""
	var rate := 1.0
	var aiming: bool = fx.aim_weight > 0.3
	var blend := 0.3
	if state == "dying": return
	if state == "rising":
		a = "rb/m_crouch_idle" if rise_t > 0.6 else _idle_anim()
	elif react_t > 0.0:
		a = react_anim; blend = 0.06
	elif _combat and weapon != null and aiming and hs < 1.0:
		# стойка с автоматом: стоя / присед / колено, и клип выстрела поверх
		var stance := "ar" if not crouch_wanted else ("kneel" if kneel_pref else "crouch")
		a = "cb/%s_%s" % [stance, "shoot" if shot_t > 0.0 else "aim"]
		blend = 0.05 if shot_t > 0.0 else 0.2
	elif hs < 0.25:
		a = "rb/m_crouch_idle" if crouch_wanted and not aiming else _idle_anim()
	elif hs < 2.4:
		a = "rb/f_walk_neutral" if female else ("rb/m_walk_fast_01" if kind != "civilian" else "rb/m_walk_neutral")
	elif _combat and cover and kind != "civilian":
		a = "cb/run_forward"        # перебежка к укрытию
	elif hs < 4.4:
		a = "rb/f_run_neutral" if female else "rb/m_run_neutral"
	elif _combat and fleeing and kind == "civilian":
		a = "cb/sprint"             # бег в панике
	else:
		a = "rb/f_run_fast_01" if female else "rb/m_run_fast_01"
	if a != _cur_anim:
		_play(a, blend)
		if a.ends_with("_shoot"): anim.seek(0.0, true)
	var an := anim.get_animation(a)
	var sp: float = an.get_meta("speed", 0.0)
	if sp > 0.1 and hs > 0.25: rate = clamp(hs / sp, 0.6, 1.6)
	anim.speed_scale = rate
	# анимационный LOD: дальних обновляем реже
	_anim_acc += dt
	_anim_frame += 1
	var step := 1
	var cam := get_viewport().get_camera_3d()
	if cam:
		var dist := cam.global_position.distance_to(global_position)
		step = 1 if dist < 30.0 else (2 if dist < 70.0 else 4)
	if _anim_frame % step == 0:
		anim.advance(_anim_acc)
		_anim_acc = 0.0
