extends Node3D
# Test the source School and, separately, a fresh world built exclusively from transferred boxes.
var source
var straight := false
var arranged := false
var data: Dictionary
var actor := CharacterBody3D.new()
var leaf: StaticBody3D
var failures := 0
var push := false
const DT := 1.0/60.0

func v(a: Array, i := 0) -> Vector3:
	return Vector3(a[i],a[i+1],a[i+2])

func pose(a: Array) -> Transform3D:
	return Transform3D(Basis(v(a,3),v(a,6),v(a,9)),v(a))

func verify(ok: bool, msg: String):
	print("PASS " if ok else "FAIL ",msg)
	if not ok: failures += 1

func room() -> String:
	if source: return source.room_at(actor.position)
	for r in data.rooms:
		var a := v(r.min)
		if AABB(a,v(r.max)-a).has_point(actor.position): return r.title
	return ""

func step(dir: Vector3):
	var wish := dir*(3.48 if push else 2.4)
	if push:
		actor.velocity.x=lerpf(actor.velocity.x,wish.x,0.15)
		actor.velocity.z=lerpf(actor.velocity.z,wish.z,0.15)
		if not actor.is_on_floor(): actor.velocity.y-=12.2*DT
	else: actor.velocity = wish + Vector3.UP*(actor.velocity.y-12.2*DT)
	actor.move_and_slide()
	if push: preload("res://scripts/school/furniture_physics.gd").push(actor,wish,DT)

func spawn(x: float, z: float):
	actor.position = Vector3(x,4.45,z)
	actor.velocity = Vector3.ZERO
	for i in 60:
		await get_tree().physics_frame
		step(Vector3.ZERO)
	verify(actor.is_on_floor() and absf(actor.position.y-4.35)<0.02 and absf(actor.velocity.y)<0.01 and
		absf(actor.position.x-x)<0.01 and absf(actor.position.z-z)<0.01,"drop 60 ticks feet=%s vy=%.4f" % [actor.position,actor.velocity.y])

func traverse(dir: Vector3, end: float, title: String):
	var ok := true
	var drift := 0.0
	var start_x := actor.position.x if arranged else 1.5
	for i in (240 if arranged else 180):
		if (end-actor.position.z)*dir.z<=(0.029 if push else 0.015): break
		await get_tree().physics_frame
		var target_x := 1.66 if actor.position.z>6.1 else 1.5
		var steer := clampf((target_x-actor.position.x),-0.75,0.75) if push and not straight else 0.0
		step((dir+Vector3.RIGHT*steer).normalized())
		drift=maxf(drift,absf(actor.position.x-start_x))
		ok = ok and actor.is_on_floor() and absf(actor.position.x-start_x)<=0.35
	verify(ok and (not arranged or drift<0.001) and absf(actor.position.z-end)<0.031 and room().begins_with(title),"TS-04 %s %s max|dx|=%.4f" % [actor.position,room(),drift])

func stop(tag: String,x: float,z: float,dir: Vector3,plane: float):
	await spawn(x,z)
	var hit := ""
	var grounded := true
	for i in 32:
		await get_tree().physics_frame
		step(dir)
		grounded = grounded and actor.is_on_floor()
		for j in actor.get_slide_collision_count():
			var contact := actor.get_slide_collision(j)
			if contact.get_normal().dot(dir)<-0.95: hit = contact.get_collider().get_meta("tag")
	var gap := plane-actor.position.dot(dir)
	verify(hit==tag and grounded and absf(gap-0.29)<=0.03,
		"TS-05 %s hit=%s gap=%.4f feet=%s" % [tag,hit,gap,actor.position])

func rebuild(chairs: Dictionary):
	for b in data.boxes:
		var body: PhysicsBody3D
		if b.tag=="Chair":
			if not chairs.has(b.owner):
				var rb := RigidBody3D.new()
				rb.mass=b.mass
				rb.freeze=b.frozen
				rb.add_to_group("school_furniture")
				rb.linear_damp=0.3
				rb.angular_damp=1.25
				rb.center_of_mass_mode=RigidBody3D.CENTER_OF_MASS_MODE_CUSTOM
				rb.center_of_mass=Vector3(0.03,0.35,0)
				rb.physics_material_override=PhysicsMaterial.new()
				rb.physics_material_override.friction=0.52
				rb.transform=pose(b.bodyPose)
				chairs[b.owner]=rb
			body=chairs[b.owner]
		else: body=StaticBody3D.new()
		body.set_meta("tag",b.tag)
		body.collision_layer = int(b.layer)
		body.collision_mask = int(b.mask)
		var cs := CollisionShape3D.new()
		var shape := BoxShape3D.new()
		shape.size = v(b.size)
		cs.shape = shape
		body.add_child(cs)
		cs.transform = pose(b.localPose) if b.tag=="Chair" else pose(b.pose)
		if not body.get_parent(): add_child(body)
		if b.tag=="Door":
			leaf = body
			leaf.transform=cs.transform
			cs.transform=Transform3D.IDENTITY

# Test the proposed Unity placement independently, keeping the reference unchanged.
func arrange(layout: Dictionary):
	for b in data.boxes:
		if not b.tag in ["Chair","Desk"] or b.bodyPose[0]<-5: continue
		var desk_x: float=b.bodyPose[0]-(0.48 if b.tag=="Chair" else 0.0)
		var column := roundi((desk_x+4.5)/1.35)
		var row := 0 if b.bodyPose[2]<8.5 else (1 if b.bodyPose[2]<11 else 2)
		for t in [b.bodyPose,b.pose]:
			t[0]+=column*(layout.columnStep-1.35)
			t[2]+=layout.rowShiftZ[row]

func _ready():
	var args := OS.get_cmdline_user_args()
	var path := args[0].trim_prefix("--shots=")
	data = JSON.parse_string(FileAccess.get_file_as_string(path+"/slice.json"))
	var chairs := {}
	arranged = args.has("--mode=layout")
	if arranged: arrange(JSON.parse_string(FileAccess.get_file_as_string(args[-1])))
	straight = arranged or args.has("--mode=straight") or args.has("--mode=source-straight")
	if args.has("--mode=source") or args.has("--mode=source-straight"):
		source = preload("res://scenes/school/school_interior.tscn").instantiate()
		add_child(source)
		for d in source.doors:
			if d.pos.distance_to(Vector3(1.5,4.35,6))<0.01: leaf=d.leaf
		for rb in source.props:
			if rb.mass==4:
				chairs[rb]=rb
				rb.set_meta("tag","Chair")
		print("Source School, original compound colliders and room_at")
	else:
		rebuild(chairs)
		print("Reconstructed boxes ",data.boxes.size(),", straight=",straight)
	var col := CollisionShape3D.new()
	var cap := CapsuleShape3D.new()
	cap.height=1.74
	cap.radius=0.29
	col.shape=cap
	col.position.y=0.87
	actor.add_child(col)
	actor.collision_layer=8
	actor.collision_mask=1
	add_child(actor)
	print("Godot ",Engine.get_version_info().string," / ",ProjectSettings.get_setting("physics/3d/physics_engine"))
	await spawn(-5.28,9.04)
	verify(actor.is_on_floor() and absf(actor.position.y+1.59-5.94)<0.02,"TS-03 eye=%.5f" % (actor.position.y+1.59))
	await spawn(1.5,5)
	verify(leaf.collision_layer==512 and absf(rad_to_deg(data.door.angle)-105)<0.01,"TS-04 open ghost 105")
	await traverse(Vector3.BACK,6.52,"203")
	await traverse(Vector3.FORWARD,5.0,"Коридор 2 этажа")
	if arranged:
		for x in [1.22,1.5,1.78]:
			await spawn(x,5)
			await traverse(Vector3.BACK,12.8,"203")
			await traverse(Vector3.FORWARD,5,"Коридор 2 этажа")
	else:
		for i in 65:
			await get_tree().physics_frame
			step(Vector3.BACK)
		print("DIAGNOSTIC frozen chairs: ",actor.position)
		for i in actor.get_slide_collision_count():
			print("Contact: ",actor.get_slide_collision(i).get_collider().get_meta("tag"))
	await spawn(1.5,5)
	push=true
	await traverse(Vector3.BACK,7.2,"203")
	actor.velocity=Vector3.ZERO
	await traverse(Vector3.FORWARD,5.0,"Коридор 2 этажа")
	push=false
	print("Chairs moved: ",chairs.values().filter(func(c): return not c.freeze).size())
	if arranged: verify(chairs.values().all(func(c): return c.freeze),"TS-04 no chair displaced")
	if source or (straight and not arranged):
		print("Failures: ",failures)
		get_tree().quit(failures)
		return
	leaf.transform = pose(data.door.closed)
	leaf.collision_layer = 1
	await stop("Door",1.5,6.52,Vector3.FORWARD,-6.025)
	await stop("North",-2,6.49,Vector3.FORWARD,-6.08)
	await stop("West",-6.8,9,Vector3.LEFT,7.62)
	await stop("East",1.9,12.85,Vector3.RIGHT,2.82)
	await stop("South",-5.5,12.8,Vector3.BACK,13.62)
	await stop("Desk",-5.45,7.45,Vector3.RIGHT,-4.76)
	await stop("Cabinet",1.8,8.52,Vector3.RIGHT,2.325)
	print("Failures: ",failures)
	get_tree().quit(failures)
