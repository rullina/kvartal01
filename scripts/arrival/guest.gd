extends "res://scripts/actors/actor.gd"
## Поведение взрослых в свободном вступлении. Остальные актёры кампании не меняются.
signal startled

const CROWD := 1 << 20
const BODY := 16
const WALK_MASK := 1 | 4 | CROWD
const TRIP_CHANCE := 0.12
const CLEAR_TIME := 0.28
var crossing := 0.0
var step_height := 0.0
var probe_wait := 0.0
var foot_ray := PhysicsRayQueryParameters3D.create(Vector3.ZERO, Vector3.DOWN, BODY)
const Split := preload("res://scripts/arrival/limb.gd")
const BREAK_CHANCE := 0.22
var seated := true
var delay := -1.0
var path := PackedVector3Array()
var waypoint := 0
var chair: RigidBody3D
var cooldown := 0.0
var stalled := 0.0
var previous := Vector3.ZERO
var lost := {}
var falls := 0

func sit(seat: RigidBody3D, stature: float, route: PackedVector3Array) -> void:
	chair = seat
	path = route
	use_nav = false
	all.erase(self)
	var shape := get_child(0) as CollisionShape3D
	var cap := shape.shape as CapsuleShape3D
	cap.radius = 0.21
	cap.height *= stature
	shape.position.y = cap.height/2
	collision_mask = 0
	add_collision_exception_with(chair)
	set_physics_process(false)
	set_process(false)

func alert(wait: float) -> void:
	if not alive or not seated: return
	delay = wait if delay < 0 else minf(delay,wait)
	set_physics_process(true)

func panic(_from: Vector3) -> void:
	startled.emit()
	alert(0.03)

func _stand() -> void:
	seated = false
	fleeing = true
	_scream_t = randf_range(0.1,3.0)
	# Снимок сидячей позы для того же плавного перехода, что при подъёме после падения.
	state = "knocked"
	fx_late._late(skel,0.0)
	fx_late.begin_blend_from_current(0.42)
	state = "rising"
	rise_t = 0.43
	yaw = model.rotation.y - PI
	rotation.y = yaw
	model.rotation.y = PI
	model.position = Vector3.ZERO
	_cur_anim = ""
	_play(_idle_anim(),0)
	anim.advance(0)
	set_process(true)
	collision_layer = CROWD
	collision_mask = WALK_MASK
	all.append(self)
	previous = global_position
	probe_wait = (get_instance_id() % 4) / 60.0
	if is_instance_valid(chair):
		chair.freeze = false
		chair.apply_central_impulse(global_basis.z*1.35)

func _physics_process(dt: float) -> void:
	if not alive: return
	if seated:
		delay -= dt
		if delay <= 0: _stand()
		return
	cooldown = maxf(0.0,cooldown-dt)
	if state in ["knocked","rising"]:
		super(dt)
		return
	if waypoint < path.size():
		while waypoint < path.size() and global_position.distance_to(path[waypoint]) < 0.27:
			waypoint += 1
		if waypoint < path.size():
			goal = path[waypoint]
			has_goal = true
			pace = 1 if waypoint < 2 else 2
		else:
			stop()
			fleeing = false
			crouch_wanted = true
	super(dt)

func _move(dt: float) -> void:
	if state == "rising": return
	var desired := Vector3.ZERO
	if has_goal:
		var delta := goal-global_position
		delta.y = 0
		desired = delta.normalized() * minf(delta.length()*7.5, (3.1 if pace == 1 else 4.6)*(1.0-limp*0.5))
		if previous.distance_to(global_position) < 0.13:
			stalled += dt
		else:
			stalled = 0.0
			previous = global_position
		if stalled > 0.32:
			var side := 1.0 if get_instance_id()%2 else -1.0
			desired += desired.normalized().cross(Vector3.UP)*side*2.0*cos(stalled*5.0)
		if stalled > 1.6 and waypoint+1 < path.size():
			waypoint += 1
			stalled = 0
	var hv := Vector3(velocity.x,0,velocity.z).lerp(desired,1.0-exp(-dt*10.0))
	velocity = hv + Vector3.UP*(-0.5 if is_on_floor() else velocity.y-GRAVITY*dt)
	if hv.length() > 0.18:
		yaw = lerp_angle(yaw,atan2(-hv.x,-hv.z),1.0-exp(-dt*11.0))
		rotation.y = yaw
	move_and_slide()
	if _step_over(dt,hv): return
	for i in get_slide_collision_count():
		var contact := get_slide_collision(i)
		var obstacle := contact.get_collider()
		if obstacle is RigidBody3D and obstacle.is_in_group("school_furniture") and obstacle.mass < 5:
			obstacle.freeze = false
			obstacle.apply_central_impulse(desired*dt*5.0)
		if cooldown > 0 or hv.length() < 2.0: continue
		if obstacle is CharacterBody3D and obstacle.collision_layer == CROWD:
			var closing: float = (hv-obstacle.velocity).dot(-contact.get_normal())
			if closing > 1.8:
				obstacle.velocity += hv.normalized()*minf(1.55,closing*0.32)
				if closing > 4.5 and randf() < 0.04:
					_trip(hv)
					return

# Капсула идёт по полу, скелет поднимается над опорой. Вся полоса
# соприкасающихся костей даёт один шанс споткнуться, даже при низком FPS.
func _step_over(dt: float, motion: Vector3) -> bool:
	probe_wait -= dt
	crossing = maxf(0.0,crossing-dt)
	if probe_wait <= 0.0:
		probe_wait = 0.05
		var p := global_position + motion.limit_length(4.0)*0.045
		foot_ray.from = p + Vector3.UP*1.65
		foot_ray.to = p - Vector3.UP*0.06
		var hit := get_world_3d().direct_space_state.intersect_ray(foot_ray)
		if hit.get("collider") is PhysicalBone3D:
			var first := crossing <= 0.0
			crossing = CLEAR_TIME
			step_height = clampf(hit.position.y-p.y+0.025,0.0,1.45)
			if first and cooldown <= 0.0 and motion.length_squared() > 4.0 and randf() < TRIP_CHANCE:
				_trip(motion)
				return true
		elif crossing < CLEAR_TIME-0.08:
			step_height = 0.0
	model.position.y = move_toward(model.position.y,step_height,dt*4.5)
	return false

func _trip(motion: Vector3) -> void:
	if not alive or seated or state in ["knocked","rising"] or cooldown > 0: return
	falls += 1
	cooldown = 3.0
	collision_layer = 0
	collision_mask = 0
	velocity = motion.limit_length(4.0)
	_knock(motion.normalized(), 9.0, hitboxes[2], hitboxes[2].global_position)
	if BodyManager.enabled: BodyManager.of(get_tree()).make_room(self)
	for i in hitboxes.size():
		hitboxes[i].collision_mask |= BODY
		for j in range(i):
			hitboxes[i].add_collision_exception_with(hitboxes[j])

func _get_up() -> void:
	super()
	model.position.y = 0.0
	step_height = 0.0
	crossing = CLEAR_TIME
	collision_layer = CROWD
	collision_mask = WALK_MASK
	cooldown = 3.5
	stalled = 0.0

func _die(dir: Vector3, power: float, at: PhysicalBone3D, at_pos: Vector3, _clip := true) -> void:
	collision_layer = 0
	seated = false
	# Ограничиваем горизонтальный вынос. BodyManager поднимает новый
	# рэгдолл над опорой и сохраняет столкновения между слоями.
	velocity = velocity.limit_length(1.5)
	super(dir,minf(power,14.0),at,at_pos,false)
	for bone in hitboxes:
		bone.linear_damp = 0.75
		bone.angular_damp = 3.2

func on_bullet(hb: PhysicalBone3D, info: Dictionary) -> bool:
	get_parent().splatter.burst(info.get("position",hb.global_position),info.get("velocity",Vector3.FORWARD))
	var zone: String = hb.zone
	if info.get("source") == "mg" and zone in ["arm","leg"] and randf() < BREAK_CHANCE:
		separate(hb,info.velocity)
	var adjusted := info.duplicate()
	adjusted.damage = ceilf(HP.civilian / float(ZONE_MULT[zone]))
	var result := super(hb,adjusted)
	if adjusted.get("is_target",false): info.is_target = true
	return result

func separate(hb: PhysicalBone3D, motion: Vector3) -> bool:
	if hb.zone not in ["arm","leg"]: return false
	var branch: String = String(hb.bone_name).substr(0,7) + hb.zone
	if lost.has(branch): return false
	if not Split.detach(self,hb,motion): return false
	lost[branch] = true
	return true
