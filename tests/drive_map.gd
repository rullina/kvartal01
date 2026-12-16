extends SceneTree
## --arrival --noload --nomouse. Для видеопрогона дополнительно --drive-film.
const Car = preload("res://scripts/vehicles/drive/chassis.gd")
var errors := 0
var film := "--drive-film" in OS.get_cmdline_user_args()

func _initialize() -> void:
	run.call_deferred()

func check(ok: bool, what: String) -> void:
	if ok: return
	print("[check] FAIL ",what)
	errors += 1

func press(key: Key) -> void:
	for down in [true,false]:
		var event := InputEventKey.new()
		event.physical_keycode = key
		event.pressed = down
		Input.parse_input_event(event)
		await process_frame

func wall(at: Vector3) -> StaticBody3D:
	var block := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var bounds := BoxShape3D.new()
	bounds.size = Vector3(0.22,2.1,3.6)
	cs.shape = bounds
	block.add_child(cs)
	block.position = at
	root.add_child(block)
	return block

func run() -> void:
	change_scene_to_file("res://scenes/loading.tscn")
	var opening
	for i in 900:
		await process_frame
		if current_scene: opening = current_scene.get_node_or_null("Arrival")
		if opening and opening.running: break
	if not opening or not opening.running:
		quit(1)
		return
	var seat = opening.drive_seat
	var player = opening.game.player
	var car: Car = seat.car
	var skin = opening.car
	if not opening.walking: await press(KEY_SPACE)
	for i in 240:
		await physics_frame
		if opening.walking: break
	if not seat.driving:
		check(opening.walking and skin.lid.rotation.x < -1,"trunk")
		await press(KEY_E)
	for i in 50: await physics_frame
	print("[map] start ",car.position," patches=",car.ground.patches.size()," surfaces=",car.wheels[0].surface," ",car.wheels[2].surface)
	check(seat.driving and not player.controls_enabled and root.get_camera_3d()==seat.view.cam,"driver")
	check(car.contacts==4 and skin.get_parent()==car and not skin.find_children("*","StaticBody3D",true,false).size(),"single chassis")
	check(car.ground.sample(Vector3(0,0,46.5))==1 and car.ground.sample(Vector3(59,0,0))==3 and car.ground.sample(Vector3(90,0,86))==2,"district ground")
	if not film:
		await press(KEY_C)
		check(seat.view.inside,"cockpit")
		await press(KEY_C)
		var right := wall(car.position+Vector3(1.25,1,0))
		var left := wall(car.position+Vector3(-1.25,1,0))
		for i in 4: await physics_frame
		await press(KEY_E)
		for i in 4: await physics_frame
		check(seat.driving,"blocked doors")
		left.queue_free()
		for i in 4: await physics_frame
		await press(KEY_E)
		for i in 4: await physics_frame
		check(not seat.driving and player.controls_enabled and player.position.x<car.position.x and root.get_camera_3d()==player.cam,"opposite door")
		right.queue_free()
		await press(KEY_E)
		for i in 6: await physics_frame
		check(seat.driving,"re-entry")
	car.change_mode(Car.Mode.SCRIPT)
	for i in (480 if film else 550):
		var target := clampf((15-car.position.x)*0.30,-0.3,0.3)
		var steering := clampf((target-car.rotation.y)*3.6,-1,1)
		var stop := car.position.z>(38.0 if film else 42.0)
		car.command(0,0 if stop else 0.75,steering,stop)
		await physics_frame
		if i%90==0: print("[map] ",i," ",car.position," v=",car.speed)
		if film and i==50: seat.view.orbit(Vector2(-325,-40))
		if film and i==405: seat.view.toggle()
	check(car.position.z>38 and car.position.y>-0.25,"reverse through gate")
	if film:
		for i in 300:
			var target := clampf((car.position.x-15)*0.25,-0.25,0.25)
			car.command(0.66,0,clampf((car.rotation.y-target)*3.2,-1,1),false)
			await physics_frame
	else:
		await circuit(car)
		for i in 45: await physics_frame
		car.change_mode(Car.Mode.DRIVER)
		await press(KEY_E)
		for i in 15: await physics_frame
		check(not seat.driving and player.controls_enabled and player.collision_mask & 4 != 0,"walk after drive")
		# От двери идём вдоль кузова и заходим через порог реальной капсулой.
		player.set_physics_process(false)
		for i in 230:
			await physics_frame
			var delta_x: float = 15.0-player.position.x
			var lateral := clampf(delta_x*4,-2.5,2.5) if player.position.z<18.6 else 0.0
			player.velocity = Vector3(lateral,-1,-3.48)
			player.move_and_slide()
			if opening.entered: break
		print("[map] entrance ",player.position)
		check(opening.entered,"walk to A after lap")
		var patrol = load("res://scripts/vehicles/vehicle.gd").new()
		root.add_child(patrol)
		patrol.drive_path(PackedVector3Array([Vector3(-50,0,45),Vector3(-32,0,46)]))
		for i in 300:
			await physics_frame
			if patrol.stopped: break
		check(patrol.stopped and not patrol.unload_points().is_empty(),"UAZ route + seats")
		patrol.queue_free()
	print("[drive-map] failures=",errors)
	quit(int(errors>0))

# Чистое управление педалями и рулём. Сглаживаем вершины у перекрёстков.
func circuit(car: Car) -> void:
	var path := Curve3D.new()
	for p in [Vector3(15,0,52),Vector3(15.8,0,49.2),Vector3(17.8,0,47.3),
			Vector3(21,0,46.9),Vector3(50,0,47.5),Vector3(54,0,46.9),
			Vector3(57,0,44.2),Vector3(58.7,0,40),Vector3(60.3,0,-56),
			Vector3(56.5,0,-65),Vector3(53,0,-68.2),Vector3(47,0,-69.2),
			Vector3(-90,0,-73.7),Vector3(-94,0,-72.5),Vector3(-97.5,0,-69.5),
			Vector3(-98.8,0,-65),Vector3(-101.3,0,36),Vector3(-100,0,40.5),
			Vector3(-97,0,43.5),Vector3(-92,0,44.6),Vector3(7,0,46.7),
			Vector3(11,0,45.7),Vector3(14,0,42.7),Vector3(15,0,39),Vector3(15,0,21)]:
		path.add_point(p)
	var length := path.get_baked_length()
	var seen := {}
	var distance := 0.0
	var report := 0
	for step in 6200:
		var at := car.global_position*Vector3(1,0,1)
		distance = maxf(distance,path.get_closest_offset(at))
		var remaining := length-distance
		var look := car.to_local(path.sample_baked(distance+4.4))
		var turn := atan2(look.x,-look.z)
		var ahead := car.to_local(path.sample_baked(distance+15))
		var bend := absf(atan2(ahead.x,-ahead.z))
		var target := lerpf(10,4.0,smoothstep(0.03,0.28,bend))
		if distance < 8: target = 3.6
		if remaining<14: target = minf(target,sqrt(remaining*4))
		var err := target-car.speed
		var steer := atan(2*car.spec.wheelbase*sin(turn)/maxf(1,look.length()))
		if remaining<0.65:
			car.command(0,1,0,true)
			if absf(car.speed)<0.1: break
		else:
			car.command(clampf(err*0.6,0,1),clampf(-err*0.35,0,1),
				steer*(1+0.009*car.speed*car.speed)/deg_to_rad(car.spec.max_steer),false)
		for wheel in car.wheels:
			seen[wheel.surface] = true
		if distance >= report or step%1000==0:
			print("[lap] ",step," ",at," v=",car.speed," m=",distance)
			report += 25
		await physics_frame
	print("[lap] finish ",car.position," m=",distance," surfaces=",seen)
	check(car.position.distance_to(Vector3(15,0,21))<1.8 and absf(car.speed)<0.4,"full circuit")
