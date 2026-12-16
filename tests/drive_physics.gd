extends SceneTree
const Car = preload("res://scripts/vehicles/drive/chassis.gd")
const NIVA = preload("res://scripts/vehicles/drive/niva.tres")
const UAZ = preload("res://scripts/vehicles/drive/uaz.tres")
var errors := 0

func _initialize() -> void:
	run.call_deferred()

func check(ok: bool, what: String) -> void:
	if ok: return
	errors += 1
	print("[check] FAIL ",what)

func box(at: Vector3, size: Vector3, pitch := 0.0) -> StaticBody3D:
	var floor_body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var shape := BoxShape3D.new()
	shape.size = size
	cs.shape = shape
	floor_body.add_child(cs)
	floor_body.position = at
	floor_body.rotation.x = pitch
	root.add_child(floor_body)
	return floor_body

func spawn(at: Vector3, data := NIVA, parked := false) -> Car:
	var car := Car.new()
	car.configure(data)
	car.position = at
	root.add_child(car)
	if not parked: car.change_mode(Car.Mode.SCRIPT)
	return car

func run() -> void:
	box(Vector3(0,-0.5,0), Vector3(300,1,700))
	var a := spawn(Vector3.ZERO)
	var u := spawn(Vector3(20,0,0),UAZ)
	var cost := 0
	for i in 60: await physics_frame
	check(a.contacts==4 and absf(a.position.y)<0.01, "ride height")
	a.command(1,0,0,false)
	u.command(1,0,0,false)
	var ticks := 0
	while a.speed < 50/3.6 and ticks < 900:
		await physics_frame
		ticks += 1
		cost += a.cost_us
		if ticks == 90:
			var v := a.linear_velocity
			a.change_mode(Car.Mode.DRIVER)
			check(a.linear_velocity == v,"handover")
			a.command(1,0,0,false)
	print("[drive] 0-50 s=",ticks/60.0," mean solver us=",cost/float(ticks)," speed=",a.speed," UAZ=",u.speed)
	check(ticks < 900 and u.speed > 5 and a.gear >= 2, "acceleration")
	u.queue_free()
	var start := a.position
	a.command(0,1,0,false)
	for i in 300:
		await physics_frame
		if absf(a.speed)<0.15: break
	print("[drive] 50-0 m=",a.position.distance_to(start)," v=",a.speed)
	check(absf(a.speed)<0.15 and a.position.distance_to(start)<24,"stop")
	for i in 100: await physics_frame
	check(a.speed < -1 and a.gear == -1,"reverse")
	a.queue_free()
	a = spawn(Vector3(40,0,0))
	var radii := 0.0
	for i in 420:
		a.command(clampf((2.5-a.speed)*0.6,0,1),0,1,false)
		await physics_frame
		if i >= 300:
			radii += absf(a.speed)/maxf(0.01,absf(a.angular_velocity.y))
	var radius := radii/120
	print("[drive] turn radius m (rear axle approx)=",radius)
	check(radius > 3.0 and radius < 6.0,"turn")
	a.queue_free()
	box(Vector3(59.25,0.055,-5),Vector3(0.65,0.11,1.0))
	a = spawn(Vector3(60,0,0))
	a.linear_velocity = Vector3.FORWARD*5.5
	var peak := 0.0
	var last := 0
	var off := -1
	for i in 240:
		await physics_frame
		peak = maxf(peak,absf(a.rotation.z))
		if a.position.z < -7 and off < 0: off = i
		if a.angular_velocity.length()>0.03 or absf(a.linear_velocity.y)>0.025: last = i
	print("[drive] curb roll deg=",rad_to_deg(peak)," settled s=", (last-off)/60.0," pos=",a.position)
	check(peak>0.01 and peak<0.4 and off>=0 and last<220, "curb")
	a.queue_free()
	var slope := 0.14
	box(Vector3(80,10,0),Vector3(12,1,100),slope)
	a = spawn(Vector3(80,10,0)+Vector3.UP.rotated(Vector3.RIGHT,slope)*0.5)
	a.rotation.x = slope
	a.command(0,0,0,true)
	for i in 180: await physics_frame
	print("[drive] hill ",a.position," ",a.linear_velocity)
	check(absf(a.position.z)<0.18 and a.linear_velocity.length()<0.06, "hill hold")
	a.command(0,0,0,false)
	a.linear_velocity = Vector3.BACK.rotated(Vector3.RIGHT,slope)*3
	for i in 90: await physics_frame
	check(a.linear_velocity.z>3,"downhill")
	a.queue_free()
	await handling()
	await alignment()
	var fleet: Array[Car] = []
	for i in 64: fleet.append(spawn(Vector3(-10-i%8*5,0,10+floori(i/8.0)*6),NIVA,true))
	for car in fleet: check(car.freeze and not car.is_physics_processing(),"park")
	var then := Time.get_ticks_usec()
	for i in 300: await physics_frame
	print("[drive] 64 parked total scene us/tick=",(Time.get_ticks_usec()-then)/300.0)
	print("[drive] failures=",errors)
	quit(int(errors>0))

var max_impulse := 0.0

func handling() -> void:
	var a := spawn(Vector3.ZERO)
	for i in 30: await physics_frame
	a.linear_velocity = Vector3.FORWARD*8
	var roll := 0.0
	var dive := 0.0
	for i in 420:
		var steering := 0.58*sin(i*TAU/100)
		a.command(0.4 if i<270 else 0.0,0.6 if i>=270 and i<320 else 0.0,steering if i<310 else 0.0,false)
		await physics_frame
		roll = maxf(roll,absf(a.rotation.z))
		dive = minf(dive,a.rotation.x)
	print("[drive] slalom roll=",rad_to_deg(roll)," brake pitch=",rad_to_deg(dive))
	check(roll>0.03 and roll<0.24 and dive < -0.025,"load transfer")
	check(absf(a.rotation.z)<0.01 and absf(a.angular_velocity.y)<0.03,"recovery")
	a.queue_free()
	var fence := box(Vector3(35,1,-9),Vector3(20,2,0.08))
	fence.rotation.y = 0.56
	a = spawn(Vector3(35,0,0))
	a.impact.connect(func(_p: Vector3,_n: Vector3,hit: float,_slide: float):
		max_impulse = maxf(hit,max_impulse))
	a.linear_velocity = Vector3.FORWARD*10
	for i in 150: await physics_frame
	print("[drive] glancing impulse=",max_impulse," yaw=",rad_to_deg(a.rotation.y))
	check(max_impulse>1000 and a.position.z>-9 and absf(a.rotation.y)>0.1,"glancing hit")
	a.queue_free()
	fence.queue_free()
	a = spawn(Vector3(0,1.3,0))
	for i in 180: await physics_frame
	check(a.contacts==4 and absf(a.position.y)<0.02 and a.linear_velocity.length()<0.10,"landing")
	a.change_mode(Car.Mode.PARK)
	for i in 90: await physics_frame
	check(a.freeze and not a.is_physics_processing(),"parking after landing")
	a.queue_free()

func alignment() -> void:
	for direction in [-1.0, 1.0]:
		for speed in [1.39, 10.0]:
			var fence := box(Vector3(35,1,-9),Vector3(20,2,0.08))
			fence.rotation.y = -direction*0.56
			var a := spawn(Vector3(35,0,-5))
			a.linear_velocity = Vector3.FORWARD*speed
			for i in 200: await physics_frame
			var index := 0 if direction < 0 else 2
			var toe := a.wheels[index].toe
			print("[toe] side=",direction," v=",speed," angle=",rad_to_deg(toe))
			check(a.wheels[2-index].toe==0 and a.wheels[1].toe==0 and a.wheels[3].toe==0,"other wheels intact")
			fence.queue_free()
			if speed < 2:
				check(a.position.z < -6.0 and absf(a.speed)<0.2,"contact reached fence")
				check(toe==0,"parking contact")
			else:
				check(toe*direction<0 and absf(toe)<=deg_to_rad(a.spec.toe_limit_deg),"local damage")
				a.change_mode(Car.Mode.PARK)
				for i in 90: await physics_frame
				var start := a.global_transform
				a.change_mode(Car.Mode.DRIVER)
				check(a.wheels[index].toe==toe,"toe survives parking")
				a.command(0.7,0,0,false)
				for i in 180: await physics_frame
				var drift := (start.affine_inverse()*a.position).x
				print("[toe] drift m=",drift)
				check(drift*direction>0.12,"pull toward damaged corner")
			a.queue_free()
			await physics_frame
