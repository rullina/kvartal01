extends SkeletonModifier3D
## Процедурные добавки к анимации.
## mode EARLY (до IK рук и рэгдолла): наклон корпуса к цели, установка автомата у плеча,
##   пружинные «вздрагивания» костей от попаданий (частичная физическая реакция).
## mode LATE (после рэгдолла): плавный переход из позы рэгдолла в анимацию при вставании.

enum { EARLY, LATE }

var mode := EARLY
var actor: Node3D            # actor.gd
var weapon: Node3D           # weapon_prop.gd или null

# прицел
var aim_pitch := 0.0         # рад, + вверх
var aim_yaw := 0.0           # рад, доворот корпуса к цели относительно актёра
var aim_weight := 0.0        # 0 — оружие опущено, 1 — у плеча
var lean := 0.0              # наклон корпуса вперёд (бег в панике)
var _spine: PackedInt32Array
var _chest := -1
var _head := -1

# пружины: bone -> [rotvec (рад, в пространстве скелета), скорость]
var _springs := {}
const K := 90.0
const DAMP := 9.0

# Вставание: таз в мировых координатах, дочерние кости в локальных.
var _snap: Array[Transform3D] = []
var _pelvis := -1
var _limbs: Array[int] = []
var _blend_t := 1.0
var _blend_dur := 1.0

func setup(m: int, a: Node3D) -> void:
	mode = m; actor = a

func _skeleton_changed(_o: Skeleton3D, n: Skeleton3D) -> void:
	if n == null: return
	_spine = PackedInt32Array([n.find_bone("Bip01 Spine1"), n.find_bone("Bip01 Spine2")])
	_chest = n.find_bone("Bip01 Spine2")
	_head = n.find_bone("Bip01 Head")

func kick(bone: int, axis_world: Vector3, angle: float) -> void:
	## Мгновенный толчок кости (рад/с), гаснет пружиной за ~0.4 с.
	var sk := get_skeleton()
	if sk == null or bone < 0: return
	var ax := (sk.global_basis.inverse() * axis_world).normalized()
	var s: Array = _springs.get(bone, [Vector3.ZERO, Vector3.ZERO])
	s[1] += ax * angle
	_springs[bone] = s

func begin_blend_from_current(duration: float) -> void:
	# За пределами модификатора Godot уже вернул скелету анимационную позу.
	if _snap.is_empty(): return
	_blend_t = 0.0
	_blend_dur = maxf(duration, 0.001)

func blending() -> bool:
	return _blend_t < 1.0

func _process_modification_with_delta(delta: float) -> void:
	var sk := get_skeleton()
	if sk == null: return
	if mode == LATE:
		_late(sk, delta)
	else:
		_early(sk, delta)

func _early(sk: Skeleton3D, delta: float) -> void:
	var inv := sk.global_basis.inverse()
	var right_s := (inv * actor.global_basis.x).normalized()
	var up_s := (inv * Vector3.UP).normalized()
	# наклон и доворот корпуса
	var pitch := aim_pitch * aim_weight
	var tilt := -pitch * 0.5 + lean * 0.5
	if abs(tilt) > 0.001 or abs(aim_yaw * aim_weight) > 0.001:
		for b in _spine:
			var g := sk.get_bone_global_pose(b)
			var q := Basis(right_s, tilt * 0.5) * Basis(up_s, aim_yaw * aim_weight * 0.5)
			sk.set_bone_global_pose(b, Transform3D(q * g.basis, g.origin))
		if _head >= 0 and aim_weight > 0.01:
			var h := sk.get_bone_global_pose(_head)
			sk.set_bone_global_pose(_head, Transform3D(Basis(right_s, -tilt * 0.4) * h.basis, h.origin))
	# пружины
	if not _springs.is_empty():
		# На длинных кадрах один большой шаг раскачивает пружину до NaN.
		# Дробим его, сохраняя обычный шаг при 60 Гц и выше.
		var steps := clampi(ceili(delta * 60.0), 1, 60)
		var dt := minf(delta, 1.0) / steps
		var dead := []
		for b in _springs:
			var s: Array = _springs[b]
			var off: Vector3 = s[0]; var vel: Vector3 = s[1]
			for i in steps:
				vel += (-off * K - vel * DAMP) * dt
				off += vel * dt
			s[0] = off; s[1] = vel
			if off.length() < 0.002 and vel.length() < 0.02:
				dead.append(b); continue
			var g := sk.get_bone_global_pose(b)
			var ang := off.length()
			if ang > 0.0001:
				sk.set_bone_global_pose(b, Transform3D(Basis(off / ang, ang) * g.basis, g.origin))
		for b in dead: _springs.erase(b)
	# автомат у плеча
	if weapon and _chest >= 0 and weapon.get_parent() == actor:
		var chest := sk.global_transform * sk.get_bone_global_pose(_chest)
		var ab := actor.global_basis
		var yaw_b := Basis(Vector3.UP, aim_yaw * aim_weight)
		var low := 1.0 - aim_weight
		var p := lerp(-0.75, pitch, aim_weight) as float
		var basis := ab * yaw_b * Basis(Vector3.RIGHT, p)
		var sh := chest.origin + ab * yaw_b * Vector3(0.13 + 0.05 * low, 0.13 - 0.2 * low, -0.02 - 0.08 * low)
		# ложа упирается в правое плечо, оружие вынесено вперёд по линии прицела
		weapon.global_transform = Transform3D(basis, sh + basis * Vector3(0, 0, -0.24))

func _late(sk: Skeleton3D, delta: float) -> void:
	if actor.state == "knocked":
		# Снимаем фактическую позу сразу после PhysicalBoneSimulator3D.
		if _pelvis < 0:
			_pelvis = sk.find_bone("Bip01 Pelvis")
			if _pelvis < 0: return
			_collect_children(sk, _pelvis)
		_snap.resize(sk.get_bone_count())
		for i in _limbs:
			_snap[i] = sk.get_bone_pose(i)
		_snap[_pelvis] = sk.global_transform * sk.get_bone_global_pose(_pelvis)
		return
	if actor.state != "rising":
		_blend_t = 1.0
		_snap.clear()
		return
	if _blend_t >= 1.0: return
	_blend_t = minf(1.0, _blend_t + delta / _blend_dur)
	var w := smoothstep(0.0, 1.0, _blend_t)
	# Только таз перемещаем целиком. Смешивание мировых координат коленей,
	# локтей и кистей по прямой укорачивало конечности в середине перехода.
	var start := sk.global_transform.affine_inverse() * _snap[_pelvis]
	var goal := sk.get_bone_global_pose(_pelvis)
	sk.set_bone_global_pose(_pelvis, start.interpolate_with(goal, w))
	for i in _limbs:
		var q := _snap[i].basis.get_rotation_quaternion()
		sk.set_bone_pose_rotation(i, q.slerp(sk.get_bone_pose_rotation(i), w))

func _collect_children(sk: Skeleton3D, parent: int) -> void:
	for child in sk.get_bone_children(parent):
		_limbs.append(child)
		_collect_children(sk, child)
