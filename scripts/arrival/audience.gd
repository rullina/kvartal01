extends Node3D
## В старой сцене модели визуальные, в свободной игре включаем попадания. Выбираем существующие стулья, исключая место у доски.
const CLIPS := preload("res://assets/characters/anims/rocketbox_anims.res")
const VARIANTS := ["Male_Adult_01","Male_Adult_03","Male_Adult_04","Male_Adult_06","Male_Adult_07",
	"Male_Adult_08","Male_Adult_09","Male_Adult_10","Male_Adult_12","Male_Adult_13","Male_Adult_18",
	"Female_Adult_01","Female_Adult_02","Female_Adult_04","Female_Adult_07","Female_Adult_13","Female_Adult_17"]
# Подборка взрослых Rocketbox по внешности и одежде для свободной игры.
const YOUNG_ADULTS := [
	"Male_Adult_01", "Female_Adult_04", "Male_Adult_10", "Female_Adult_01",
	"Male_Adult_06", "Female_Adult_13", "Male_Adult_12", "Female_Adult_07",
	"Male_Adult_09", "Female_Adult_17"
]
# Проёмы в существующей декорации и три независимые полосы в общем плане.
const ROOMS := {"201": [-19.6,3.52,8.70],"202": [-9.1,4.23,8.31],"203": [1.5,5.01,7.93]}
const PACE := 3.26
var _all: Array[Dictionary] = []
var _counts := {}
var _materials := {}
var _evac_time := -1.0
var _departed := 0
var _question := -1.0
var _arm: Array[Dictionary] = []
const Motions := preload("res://scripts/arrival/gestures.gd")
var seats: Array[Dictionary] = []
var elapsed := 0.0
var cue := -1.0
var chair_count := 0

const SEAT_TOP := 0.4625
var short_cast := false
const Guest := preload("res://scripts/arrival/guest.gd")
const DOORS := {"101":-19.6,"102":-9.1,"103":1.5,"201":-19.6,"202":-9.1,"203":1.5,"204":12.4,"Учительская":4.3}
const ROOM_GAP := 0.78
const FLOOR_GAP := 1.45
var rooms_alerted := {}
var wave: Array[String] = []
var wave_wait := 0.0
var origin_floor := 0.0
var observed_room := ""
var entered_at := 0.0
var visitor := Vector3.ZERO
var splatter: Node3D
var building: Node


func build(school: Node, number: String, shorter_adults := false) -> void:
	building = school
	short_cast = shorter_adults
	if short_cast:
		splatter = preload("res://scripts/arrival/splatter.gd").new()
		add_child(splatter)
	_fill(school,number,true)
	for code in ROOMS:
		if code != number: _fill(school,code,false)
	if short_cast:
		for code in ["101","102","103","204","Учительская"]:
			_fill(school,code,false)
	else:
		_prepare_arm()
	print("[arrival] occupied ",_counts)
	animate(0.0)

# В каждом десятке один взрослый обычного роста. Остальные распределены
# по 11 значениям независимо от случайных чисел анимации и поведения.
static func shorter_index(index: int) -> int:
	return index - floori((index + 4) / 10.0)

static func guest_scale(index: int) -> float:
	if index % 10 == 5: return 1.0
	var rank := shorter_index(index)
	return (70 + (rank * 7 + 3) % 11) / 100.0

func _fill(school: Node, number: String, principal: bool) -> void:
	var room: Dictionary = school.room(number)
	var rect: Rect2 = room.rect
	var group: Array[Dictionary] = []
	var special := number in ["204","Учительская"]
	var chairs: Array[RigidBody3D] = []
	for chair: RigidBody3D in school.props:
		var p := chair.global_position
		if not is_equal_approx(chair.mass,4.0) or not is_equal_approx(p.y,room.y0): continue
		if (not special and p.x < rect.position.x+2) or not rect.has_point(Vector2(p.x,p.z)): continue
		chairs.append(chair)
	# Каждому взрослому своё место, без прежнего ограничения на число стульев.
	for chair in chairs:
		var p := chair.global_position
		var n := _all.size()
		var variant_index := 4 if n == 2 else (2 if n == 4 else n)
		var id: String = VARIANTS[(variant_index*7+3)%VARIANTS.size()]
		var stature := guest_scale(n) if short_cast else 1.0
		if stature < 1.0:
			id = YOUNG_ADULTS[shorter_index(n) % YOUNG_ADULTS.size()]
		var guest: Guest
		var model: Node3D
		if short_cast:
			guest = Guest.new()
			guest.configure("civilian",id)
			if stature < 1.0: guest.set_meta("age_years", 18)
			guest.position = p
			add_child(guest)
			model = guest.model
			guest.anim.stop()
		else:
			var file := "res://assets/characters/%s/%s.fbx" % [id,id]
			model = (load(file) as PackedScene).instantiate() as Node3D
			add_child(model)
		var sk := model.get_node("Skeleton3D") as Skeleton3D
		var anim := model.get_node("AnimationPlayer") as AnimationPlayer
		if not short_cast:
			for mi in sk.find_children("*","MeshInstance3D",true,false):
				_dress(mi,id)
			anim.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
			anim.add_animation_library("crowd",CLIPS)
			for att in sk.find_children("*","BoneAttachment3D",false,false):
				att.queue_free()
		model.rotation.y = -PI/2+chair.rotation.y*0.6
		if number == "204": model.rotation.y = PI if p.z < rect.get_center().y else 0.0
		if number == "Учительская": model.rotation.y = PI/2 if p.x < rect.get_center().x else -PI/2
		sk.reset_bone_poses()
		var hip := sk.get_bone_global_rest(sk.find_bone("Bip01 Pelvis")).origin
		# Масштаб относительно сиденья. Не меняем рост при повторном запуске.
		model.scale *= stature
		var seat_height := SEAT_TOP + (0.554 - SEAT_TOP) * stature
		var seat_offset := -0.022 if short_cast else 0.017
		model.global_position = p + Vector3(seat_offset,seat_height,0) - sk.global_basis * hip
		var lean := 0.065+0.048*sin(n*3.81)
		for side in ["L","R"]:
			var prefix: String = "Bip01 "+side+" "
			var sign_side := 1.0 if side=="L" else -1.0
			_align(sk,prefix+"Thigh",prefix+"Calf",Vector3(sign_side*0.078,-0.12,1))
			_align(sk,prefix+"Calf",prefix+"Foot",Vector3(0,-1,0.07+0.14*sin(n)))
			_orient(sk,prefix+"Foot",Basis.IDENTITY)
			_align(sk,prefix+"UpperArm",prefix+"Forearm",Vector3(0.055*sign_side,-0.89,0.47+lean))
			var forearm := Vector3(-sign_side*(0.32+lean),0.12,0.95)
			if short_cast:
				# Кисти у столешницы при любом масштабе модели.
				var elbow := sk.get_bone_global_pose(sk.find_bone(prefix+"Forearm")).origin
				var wrist := sk.get_bone_global_pose(sk.find_bone(prefix+"Hand")).origin
				var reach := sk.to_global(wrist).distance_to(sk.to_global(elbow))
				var sine := clampf((p.y+0.806-sk.to_global(elbow).y)/reach,-0.85,0.85)
				forearm.y = Vector2(forearm.x,forearm.z).length()*sine/sqrt(1.0-sine*sine)
			_align(sk,prefix+"Forearm",prefix+"Hand",forearm)
			_align(sk,prefix+"Hand",prefix+"Finger2",Vector3(-sign_side*0.41,-0.05,1.0))
		var head := sk.find_bone("Bip01 Head")
		var neck := sk.find_bone("Bip01 Neck")
		var spine := sk.find_bone("Bip01 Spine1")
		var person := {"stature":stature,"number":number,"anim":anim,"prefix":"crowd/f_" if id.begins_with("Female") else "crowd/m_",
			"seated":model.transform,"done":false,"moving":false,"stood":false,"track":Motions.TRACKS[n%Motions.TRACKS.size()],"node":model,"sk":sk,"chair":chair,"head":head,"spine":spine,
			"base":sk.get_bone_pose_rotation(head),"chest":sk.get_bone_pose_rotation(spine),
			"up":sk.get_bone_global_rest(neck).basis.inverse()*Vector3.UP,
			"right":sk.get_bone_global_rest(neck).basis.inverse()*Vector3.RIGHT,
			"axis":sk.get_bone_global_rest(sk.get_bone_parent(spine)).basis.inverse()*Vector3.RIGHT,
			"lean":lean,"delay":0.11+fmod(0.61*n,1.45),"phase":n*4.743}
		if short_cast:
			person.body = guest
			guest.sit(chair,stature,_escape(number,rect,p,n))
			guest.startled.connect(_alarm.bind(number))
		else: _layout(person,p)
		_all.append(person)
		group.append(person)
		if principal: seats.append(person)
	_counts[number] = group.size()
	chair_count = seats.size()
	if short_cast: return
	group.sort_custom(func(a,b): return a.to_door < b.to_door)
	# Резервируем интервалы на выходе. Дальние ряды двигаются к проходу раньше очереди.
	var slot := 1.24 + 0.09*(int(number)-201)
	for person in group:
		var travel: float = person.to_door / PACE
		slot = maxf(slot,0.75+travel)
		person.leave = slot-travel
		person.rise = minf(person.leave-0.51,0.105+person.delay*0.81)
		slot += 0.253+0.019*cos(person.phase)

func _texture(base: String) -> Texture2D:
	for ext in [".jpg",".png"]:
		if ResourceLoader.exists(base+ext): return load(base+ext)
	return null

func _dress(mi: MeshInstance3D, id: String) -> void:
	for i in mi.mesh.get_surface_count():
		var src := mi.mesh.surface_get_material(i)
		if src == null: continue
		var base := "res://assets/characters/"+id+"/"+src.resource_name
		if not _materials.has(base):
			var m := StandardMaterial3D.new()
			m.albedo_texture = _texture(base+"_color")
			m.roughness = 0.8
			m.normal_texture = _texture(base+"_normal")
			m.normal_enabled = m.normal_texture != null
			if base.ends_with("_opacity"):
				m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
				m.alpha_scissor_threshold = 0.45
				m.cull_mode = BaseMaterial3D.CULL_DISABLED
			_materials[base] = m
		mi.set_surface_override_material(i,_materials[base])

func _orient(sk: Skeleton3D, bone: String, change: Basis) -> void:
	var i := sk.find_bone(bone)
	if i < 0: return
	var parent := sk.get_bone_global_pose(sk.get_bone_parent(i)).basis
	var local := parent.inverse()*change*sk.get_bone_global_rest(i).basis
	sk.set_bone_pose_rotation(i,local.orthonormalized().get_rotation_quaternion())

func _align(sk: Skeleton3D, bone: String, child: String, target: Vector3) -> void:
	var i := sk.find_bone(bone)
	var j := sk.find_bone(child)
	if i < 0 or j < 0: return
	var dir := sk.get_bone_global_rest(j).origin-sk.get_bone_global_rest(i).origin
	_orient(sk,bone,Basis(Quaternion(dir.normalized(),target.normalized())))

func react() -> void:
	cue = elapsed

func _sample(track: Array) -> Vector2:
	var now := fmod(elapsed,float(track.back()[0]))
	for i in range(1,track.size()):
		var b: Array = track[i]
		if b[0] < now: continue
		var a: Array = track[i-1]
		var amount := smoothstep(a[0],b[0],now)
		return Vector2(a[1],a[2]).lerp(Vector2(b[1],b[2]),amount)*(PI/180.0)
	return Vector2.ZERO

func animate(dt: float) -> void:
	elapsed += dt
	if _question >= 0:
		var age := elapsed-_question
		_pose_arm(smoothstep(0.0,0.42,age)*(1.0-smoothstep(2.5,3.04,age)))
		if age >= 3.04: _question = -1.0
	if _evac_time >= 0.0: _evac_time += dt
	for seat in _all:
		if seat.done: continue
		if short_cast and (not is_instance_valid(seat.body) or not seat.body.seated or not seat.body.alive): continue
		if not short_cast and _evac_time >= seat.rise:
			_move(seat,dt)
			continue
		var sk: Skeleton3D = seat.sk
		var t: float = elapsed+seat.phase
		var k := 0.0 if cue < 0 else smoothstep(0.0,0.52,elapsed-cue-seat.delay)
		var idle := _sample(seat.track)
		if short_cast and observed_room.begins_with(seat.number):
			var turn := smoothstep(0.0,0.43,elapsed-entered_at-seat.delay*0.32)
			var local := sk.to_local(visitor)
			var angle := clampf(atan2(local.x,local.z),-0.94,0.94)
			idle = idle.lerp(Vector2(angle,-0.16),turn*0.92)
		var yaw := lerpf(idle.x,0.52+0.096*sin(t*0.95),k)
		var pitch := lerpf(idle.y,-0.06+0.043*cos(t),k)
		sk.set_bone_pose_rotation(seat.head,Quaternion(Vector3(seat.up).normalized(),yaw)*Quaternion(Vector3(seat.right).normalized(),pitch)*seat.base)
		sk.set_bone_pose_rotation(seat.spine,Quaternion(Vector3(seat.axis).normalized(),seat.lean+0.012*sin(t*2)-0.061*k)*seat.chest)

func total_count() -> int:
	return _all.size()

func room_counts() -> Dictionary:
	return _counts.duplicate()

func escaped_count() -> int:
	return _departed

func evacuate() -> void:
	if _evac_time >= 0.0: return
	_pose_arm(0.0)
	_question = -1.0
	_evac_time = 0.0
	react()

func reset_scene() -> void:
	elapsed = 0.0
	cue = -1.0
	_evac_time = -1.0
	_departed = 0
	for person in _all:
		if not person.stood: continue
		var anim: AnimationPlayer = person.anim
		anim.stop()
		person.node.transform = person.seated
		person.node.show()
		var sk: Skeleton3D = person.sk
		for i in sk.get_bone_count():
			sk.set_bone_pose_rotation(i,person.rotations[i])
		sk.set_bone_pose_position(0,person.hip)
		person.stood = false
		person.done = false
		person.moving = false
	_pose_arm(0.0)
	_question = -1.0
	animate(0.0)

func moving_people() -> Array[Node3D]:
	var people: Array[Node3D] = []
	for person in _all:
		if person.moving and not person.done: people.append(person.node)
	return people

func _prepare_arm() -> void:
	if seats.size()<3: return
	var sk: Skeleton3D = seats[2].sk
	for pair in [
		["UpperArm","Forearm",Vector3(-0.44,0.69,0.6)],
		["Forearm","Hand",Vector3(0.04,0.99,0.055)],
		["Hand","Finger2",Vector3(-0.08,0.97,0.18)]]:
		var bone: String = "Bip01 R "+pair[0]
		var i := sk.find_bone(bone)
		var before := sk.get_bone_pose_rotation(i)
		_align(sk,bone,"Bip01 R "+pair[1],pair[2])
		_arm.append({"id":i,"base":before,"up":sk.get_bone_pose_rotation(i)})
	_pose_arm(0.0)

func _pose_arm(amount: float) -> void:
	if _arm.is_empty(): return
	var sk: Skeleton3D = seats[2].sk
	for bone in _arm:
		sk.set_bone_pose_rotation(bone.id,bone.base.slerp(bone.up,amount))

func ask_question() -> void:
	if _evac_time < 0.0: _question = elapsed

func _layout(person: Dictionary,p: Vector3) -> void:
	var lane: Array = ROOMS[person.number]
	var door: float = lane[0]
	var z: float = lane[1]
	var stairs: float = lane[2]
	var y := p.y
	# За каждым рядом есть поперечный проход. Встаём со своего места боком.
	var aisle := 6.49
	if p.z > 12.0: aisle = 12.98
	elif p.z > 10.0: aisle = 10.87
	elif p.z > 7.5: aisle = 8.62
	var curve := Curve3D.new()
	curve.bake_interval = 0.07
	var side := signf(aisle-p.z)
	var aisle_dir := Vector3(0,0,side)
	var first := p-Vector3(0.102,0,0)
	var rear := door+0.37
	curve.add_point(first)
	if rear-first.x>0.9:
		curve.add_point(Vector3(first.x,y,aisle),-aisle_dir*0.27,Vector3.RIGHT*0.31)
		if aisle > 7.0:
			curve.add_point(Vector3(rear,y,aisle),Vector3.LEFT*0.27,Vector3.FORWARD*0.33)
	else:
		curve.add_point(Vector3(first.x,y,aisle),-aisle_dir*0.21,Vector3.RIGHT*0.17)
		if aisle > 7.0:
			curve.add_point(Vector3(rear,y,aisle-0.17),Vector3.LEFT*0.25,Vector3.FORWARD*0.31)
	if aisle > 7.0:
		curve.add_point(Vector3(rear,y,6.94),Vector3.BACK*0.16,Vector3.FORWARD*0.28)
	curve.add_point(Vector3(door,y,6.0),Vector3.BACK*0.32,Vector3.FORWARD*0.31)
	person.to_door = curve.get_baked_length()
	var lateral := sin(person.phase)*0.077
	curve.add_point(Vector3(door+0.47,y,z+lateral),Vector3.LEFT*0.5,Vector3.RIGHT*0.48)
	curve.add_point(Vector3(stairs-0.64,y,z+lateral),Vector3.LEFT*0.51,Vector3.RIGHT*0.47)
	curve.add_point(Vector3(stairs,y,6.0),Vector3.FORWARD*0.41,Vector3.BACK*0.49)
	curve.add_point(Vector3(stairs,y-1.83,10.47))
	person.curve = curve
	person.floor_y = y
	person.origin = first
	person.first_yaw = atan2(0.0,side)

func _move(person: Dictionary, dt: float) -> void:
	var model: Node3D = person.node
	var sk: Skeleton3D = person.sk
	var anim: AnimationPlayer = person.anim
	var curve: Curve3D = person.curve
	var since: float = _evac_time-person.rise
	if not person.stood:
		person.stood = true
		var rest: Array[Quaternion] = []
		for i in sk.get_bone_count():
			rest.append(sk.get_bone_pose_rotation(i))
		person.rotations = rest
		person.hip = sk.get_bone_pose_position(0)
		anim.play(person.prefix+"idle_nervous_01")
		anim.seek(fmod(person.phase,anim.current_animation_length),true)
	var run: float = _evac_time-person.leave
	if run < 0:
		anim.advance(dt)
		var k := smoothstep(0.0,0.48,since)
		var from: Transform3D = person.seated
		model.position = from.origin.lerp(person.origin,k)
		model.rotation.y = lerp_angle(from.basis.get_euler().y,person.first_yaw,smoothstep(0.13,0.6,since))
		# Короткая передача веса вперёд перед разгибанием ног.
		model.position.x -= 0.068*sin(k*PI)
		if k < 1.0:
			for i in sk.get_bone_count():
				sk.set_bone_pose_rotation(i,person.rotations[i].slerp(sk.get_bone_pose_rotation(i),k))
			sk.set_bone_pose_position(0,Vector3(person.hip).lerp(sk.get_bone_pose_position(0),k))
		return
	var distance := run*PACE
	var end := curve.get_baked_length()
	if distance >= end:
		model.hide()
		anim.stop()
		person.done = true
		_departed += 1
		return
	if not person.moving:
		person.moving = true
		anim.play(person.prefix+"run_neutral",0.19)
		anim.advance(fmod(person.phase,0.13))
	var p := curve.sample_baked(distance)
	var ahead := curve.sample_baked(minf(distance+0.26,end))
	var behind := curve.sample_baked(maxf(distance-0.21,0))
	var dir := ahead-behind
	model.position = p
	model.rotation.y = lerp_angle(model.rotation.y,atan2(dir.x,dir.z),1.0-exp(-dt*17.0))
	anim.advance(dt*(1.0+0.046*sin(person.phase)))

func observe(point: Vector3) -> void:
	visitor = point
	var room: String = building.room_at(point)
	if room != observed_room:
		observed_room = room
		entered_at = elapsed

func hear_impact(info: Dictionary) -> void:
	# Даже если выстрел был сделан далеко за дверью, слышен удар внутри.
	var point: Vector3 = info.position
	var incoming: Vector3 = info.velocity
	var room: String = building.room_at(point-incoming.normalized()*0.25)
	for code: String in DOORS:
		if room.begins_with(code):
			_alarm(code)
			return

func hear_shot(origin: Vector3, _source: String) -> void:
	# Повторные сигналы не сбивают очередь. Прямой удар в комнате
	# по-прежнему может поднять её раньше, чем дойдёт общая тревога.
	if not short_cast or not wave.is_empty() or rooms_alerted.size() == DOORS.size(): return
	var room: String = building.room_at(origin)
	var distances := {}
	origin_floor = building.F2 if origin.y >= building.F2 - 0.3 else building.F1
	for code: String in DOORS:
		var r: Dictionary = building.room(code)
		var door := Vector2(DOORS[code],r.rect.position.y)
		distances[code] = -1.0 if room.begins_with(code) else door.distance_squared_to(Vector2(origin.x,origin.z))
		wave.append(code)
	wave.sort_custom(func(a: String,b: String) -> bool:
		var near_a: bool = building.room(a).y0 == origin_floor
		var near_b: bool = building.room(b).y0 == origin_floor
		if near_a != near_b: return near_a
		return distances[a] < distances[b])
	_next_room()
	set_physics_process(not wave.is_empty())

func _physics_process(dt: float) -> void:
	if wave.is_empty(): return
	wave_wait -= dt
	if wave_wait <= 0.0: _next_room()

func _next_room() -> void:
	var code: String = wave.pop_front()
	_alarm(code)
	if wave.is_empty():
		set_physics_process(false)
		return
	wave_wait = ROOM_GAP
	if building.room(wave[0]).y0 != building.room(code).y0:
		wave_wait += FLOOR_GAP

func _alarm(code: String) -> void:
	if rooms_alerted.has(code): return
	rooms_alerted[code] = elapsed
	for seat in _all:
		if seat.number == code and is_instance_valid(seat.body):
			seat.body.alert(0.03 + seat.delay * 0.42)

func _escape(code: String, rect: Rect2, p: Vector3, index: int) -> PackedVector3Array:
	var path := PackedVector3Array()
	var door: float = DOORS[code]
	var z := rect.position.y
	var y := p.y
	if code == "204":
		# Стол преподавателя стоит в центре возле доски. Передний ряд
		# идёт вдоль мониторов, задний обходит стол с ближайшей стороны.
		var aisle := z+2.12
		if p.z > rect.get_center().y:
			path.append(Vector3(p.x,y,rect.end.y-2.74))
			var around := 11.91 if p.x < 13.1 else maxf(14.55,p.x)
			path.append(Vector3(around,y,rect.end.y-2.74))
			path.append(Vector3(around,y,aisle+0.38))
		else:
			path.append(Vector3(p.x,y,aisle))
		path.append(Vector3(door,y,aisle))
	elif code == "Учительская":
		var x := rect.get_center().x + signf(p.x-rect.get_center().x)*1.01
		path.append(Vector3(x,y,p.z))
		path.append(Vector3(x,y,z+0.59))
	else:
		# У каждой пары стульев свой выход в ближайший поперечный проход.
		var mid := rect.get_center().y
		var aisle := z+0.48
		if p.z > z+1.45: aisle = (z+1.45+mid)*0.5
		if p.z > mid: aisle = (mid+rect.end.y-1.7)*0.5
		if p.z > rect.end.y-1.7: aisle = rect.end.y-0.57
		var rear := rect.end.x-0.97
		path.append(Vector3(p.x+0.05,y,aisle))
		path.append(Vector3(rear,y,aisle))
		path.append(Vector3(rear,y,z+0.54))
	path.append(Vector3(door,y,z+0.37))
	path.append(Vector3(door,y,z-0.65))
	var lane := z-1.18-0.38*(index%4)
	path.append(Vector3(door,y,lane))
	var end := 8.8 if code.begins_with("1") else (-23.0 if door < -5.0 else 18.2)
	path.append(Vector3(end+0.39*(index%7),y,lane))
	return path
