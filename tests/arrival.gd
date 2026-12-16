extends SceneTree
## godot --headless --path . --fixed-fps 30 -s res://tests/arrival.gd -- --arrival --nomouse
var failures := 0

func _initialize() -> void:
	test.call_deferred()

func frames(n: int) -> void:
	for i in n: await process_frame

func check(condition: bool, label: String) -> void:
	if not condition: failures += 1
	print("[check] ", "OK " if condition else "FAIL ",label)

func key(code: int) -> void:
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.pressed = true
	Input.parse_input_event(e)
	await frames(2)
	e = InputEventKey.new()
	e.physical_keycode = code
	e.pressed = false
	Input.parse_input_event(e)
	await frames(2)

func test() -> void:
	change_scene_to_file("res://scenes/loading.tscn")
	var scene
	for i in 6800:
		await process_frame
		if current_scene: scene=current_scene.get_node_or_null("Arrival")
		if scene and scene.running: break
	check(scene!=null and scene.running,"arrival ready")
	if not scene or not scene.running: quit(1); return
	var game = scene.game
	check(root.get_camera_3d()==scene.cam and not game.ui.visible,"intro camera, HUD off")
	check(not game.player.controls_enabled and not game.story._intro_said,"roof input and voice deferred")
	check(scene.car.wheels.size()==4 and scene.cases.small.visible and scene.cases.large.visible,"car and static props")
	check(scene.audience.total_count()==74,"three rooms occupied")
	check(scene.audience.seats.size()==27,"all 27 chairs")
	var seated := true
	var covered := true
	var min_foot := 2.0
	var max_foot := -2.0
	var min_hand := 2.0
	var max_hand := -2.0
	var chairs := {}
	for s in scene.audience.seats:
		chairs[s.chair.get_instance_id()]=true
		var sk: Skeleton3D = s.sk
		var p: Vector3 = s.chair.global_position
		var pelvis: Vector3 = sk.to_global(sk.get_bone_global_pose(sk.find_bone("Bip01 Pelvis")).origin)-p
		seated = seated and absf(pelvis.y-0.554)<0.02 and absf(pelvis.x)<0.04
		for side in ["L","R"]:
			var leg: Vector3 = sk.to_global(sk.get_bone_global_pose(sk.find_bone("Bip01 "+side+" Foot")).origin)-p
			var hand: Vector3 = sk.to_global(sk.get_bone_global_pose(sk.find_bone("Bip01 "+side+" Hand")).origin)-p
			min_foot = minf(min_foot,leg.y)
			max_foot = maxf(max_foot,leg.y)
			min_hand = minf(min_hand,hand.y)
			max_hand = maxf(max_hand,hand.y)
			seated = seated and leg.x < -0.25 and hand.x < -0.21
		for mesh in sk.find_children("*","MeshInstance3D",true,false):
			for i in mesh.mesh.get_surface_count():
				var m = mesh.get_active_material(i)
				if not m or not m.albedo_texture: covered=false
	print("[pose] feet ",min_foot,"..",max_foot," wrists ",min_hand,"..",max_hand)
	check(chairs.size()==27 and seated,"pelvis, legs, arms and unique chairs")
	check(covered,"clothing and face textures")
	await frames(202)
	check(scene.state==scene.Beat.PARK and scene.car.position.is_equal_approx(scene.PARK),"natural stop")
	await key(KEY_E)
	await frames(34)
	check(scene.state==scene.Beat.BOOT and scene.car.lid.rotation.x < -1.6,"tailgate opened")
	await key(KEY_E)
	await frames(50)
	check(scene.cases.attached and scene.cases.small.position.distance_to(scene.cases.LEFT)>0.1,"wing lifts case")
	print("[arrival-test] grab offset ",scene.cases.grip_offset)
	await frames(45)
	check(scene.cases.palm.visible and scene.cases.palm.position.is_equal_approx(scene.cases.large.position),"glove holds handle")
	await frames(59)
	check(scene.state==scene.Beat.ROOM and scene.audience.visible and not scene.sky.rain.visible,"room cut")
	check(game.school.room_at(scene.cam.position).begins_with("203"),"inside existing room")
	await frames(115)
	await key(KEY_E)
	await frames(132)
	check(scene.audience._question>=0 and scene.speaker_started and not game.story._intro_said,"hand raised, original voice deferred")
	await frames(520)
	check(scene.state==scene.Beat.EVAC and scene.room_sound.is_processing(),"crowd sound and blackout")
	await key(KEY_R)
	check(scene.state==scene.Beat.DRIVE and not scene.audience.visible and scene.sky.rain.visible and not scene.room_sound.is_processing() and scene.audience.escaped_count()==0,"restart fully resets crowd")
	await key(KEY_SPACE)
	check(scene.state==scene.Beat.PARK,"skip drive")
	if "--skip-check" in OS.get_cmdline_user_args():
		await key(KEY_F2)
	else:
		await key(KEY_E)
		await frames(34)
		await key(KEY_E)
		await frames(269)
		await key(KEY_E)
		await frames(800)
		check(scene.state==scene.Beat.EVAC and scene.audience.moving_people().size()>=20,"corridor in motion")
		await frames(315)
		check(scene.state==scene.Beat.HATCH and scene.audience.escaped_count()==74 and not scene.audience.visible,"all left before climb")
		await key(KEY_E)
		await frames(86)
		check(scene.state==scene.Beat.CLIMB and game.school.hatch.lid_pivot.rotation.z > 1.3,"hatch animation")
		await frames(104)
		check(scene.state==scene.Beat.RADIO and scene.receiver.visible and not game.school.hatch.is_open,"roof radio")
		await key(KEY_E)
		await frames(113)
		check(scene.state==scene.Beat.LIVE and "Три" in scene.subtitle.text,"answer from stadium")
		await frames(128)
	await frames(60)
	check(not is_instance_valid(scene) and root.get_camera_3d()==game.player.cam,"roof camera")
	check(game.player.global_position.y>8.4 and game.yarik.global_position.y>8.4,"both characters on roof")
	check(game.link.crowd.people.is_empty() and game.link.crowd.runners_left==0,"evacuated courtyard")
	check(game.player.controls_enabled and game.ui.visible and game.story._intro_said and game.story.phase=="intro","roof controls and introduction")
	check(game.district.sky.rain.visible and not game.district.sky.freeze and game.is_processing(),"weather and update loop")
	check(game.story.get_meta("rollcall",false) and game.story.civilians_down==0,"broadcast branch")
	if "--check-radio" in OS.get_cmdline_user_args():
		game.story.take_rifle()
		await frames(3)
		check(game.story._choice.box.text=="ПРИНЯТЬ ВЫЗОВ","new prompt")
		await key(KEY_ENTER)
		await frames(135)
		check(game.story.phase=="wave1" and game.story.civilians_down==0,"radio advances story without casualties")
	print("[arrival-test] failures=",failures)
	quit(1 if failures else 0)
