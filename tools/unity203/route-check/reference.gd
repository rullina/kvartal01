extends SceneTree
## Godot reference, not an implementation of the Unity walk.
## Move only by pressing/releasing W and turning. Retry is tested AFTER 203.
const Store := preload("res://scripts/core/checkpoint_store.gd")
var game: Node
var player: Node3D
var events: Array[String] = []
var travel := 0.0
var max_step := 0.0
var max_rise := 0.0
var held := false
var failed := false

func _initialize() -> void:
	Store.slot_path = "user://route-check-%d-%d.save" % [OS.get_process_id(), Time.get_ticks_usec()]
	run.call_deferred()

func check(ok: bool, reason: String) -> void:
	if not ok:
		print("[probe] FAIL ", reason)
		failed = true

func key(code: Key, down: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.keycode = code
	event.pressed = down
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func press(code: Key) -> void:
	key(code, true)
	await process_frame
	key(code, false)
	await process_frame

func launch(resume: bool) -> bool:
	if resume:
		game.menu._return_to_title()
	else:
		change_scene_to_file("res://scenes/main_menu.tscn")
	await scene_changed
	await process_frame
	var button: Button = root.gui_get_focus_owner()
	if not button or button.text != ("Продолжить" if resume else "Новая игра"):
		check(false, "title focus")
		return false
	button.pressed.emit()
	for i in 900:
		await process_frame
		if current_scene and current_scene.get("route"):
			game = current_scene
			player = game.player
			game.route.reached.connect(func(id: String, _wave: int): events.append(id))
			for j in 6: await process_frame
			return true
	check(false, "loading timeout")
	return false

func walk(label: String, x: float, y: float, z: float) -> bool:
	var braking := false
	var settle := 0
	for i in 550:
		var pos := player.global_position
		if Vector2(x - pos.x, z - pos.z).length() < 0.345: braking = true
		var turn := wrapf(atan2(pos.x - x, pos.z - z) - player.yaw, -PI, PI)
		if not braking:
			player.yaw += clampf(turn, -0.1, 0.1)
		var down := not braking and absf(turn) < 0.12
		if down != held:
			key(KEY_W, down)
			held = down
		await physics_frame
		var now := player.global_position
		var step := Vector2(pos.x - now.x, pos.z - now.z).length()
		travel += step
		max_step = maxf(max_step, step)
		max_rise = maxf(max_rise, absf(pos.y - now.y))
		if braking:
			settle += 1
			if settle >= 32: break
	var feet := player.global_position
	var room: String = game.school.room_at(feet)
	var ok := settle == 32 and feet.distance_to(Vector3(x,y,z)) < 0.21 and max_step < 0.065 and max_rise < 0.21
	if label == "inside103": ok = ok and room.begins_with("103")
	if label == "inside203": ok = ok and room.begins_with("203")
	print("[probe] ", label, " feet=", feet, " room=", room, " events=", events)
	check(ok, label)
	return ok

func after_walk() -> void:
	var snapshot := Store.read()
	check(snapshot.get("id") == "stairs", "saved stairs")
	if failed: return
	await press(KEY_ESCAPE)
	check(paused and game.menu.screen == "pause", "pause")
	var before := player.global_position
	for i in 12: await process_frame
	check(player.global_position == before, "movement during pause")
	await press(KEY_B)
	for i in 6: await process_frame
	check(not paused and player.controls_enabled and player.global_position.distance_to(snapshot.position) < 0.55, "retry")
	if not await launch(true): return
	check(not paused and player.controls_enabled and game.route.opening.walking and
		player.global_position.distance_to(snapshot.position) < 0.55, "cold continue")
	print("[probe] retry / continue ", player.global_position, " saved=", snapshot.position)

func run() -> void:
	var args := OS.get_cmdline_user_args()
	var via := "--via103" in args
	var skip := "--skip-probe" in args
	root.get_node("Settings").reset_keys()
	if not await launch(false):
		finish()
		return
	var intro: Node = game.route.opening
	check(intro.running and not intro.stopped and not player.controls_enabled, "start")
	print("[probe] start skip=", skip, " via103=", via, " car=", intro.car.position)
	if skip:
		await press(KEY_SPACE)
		check(intro.stopped and not intro.walking and not player.controls_enabled, "park")
		await press(KEY_SPACE)
		check(not intro.walking and not player.controls_enabled, "early skip")
		for i in 54: await process_frame
		check(not intro.walking and intro.elapsed >= intro.DRIVE_TIME + 0.9, "delayed second press")
		await press(KEY_SPACE)
	else:
		for i in 550:
			if intro.walking: break
			await process_frame
		check(intro.elapsed >= intro.DRIVE_TIME + intro.REVEAL, "short automatic arrival")
	check(intro.walking and player.controls_enabled and root.get_camera_3d() == player.cam, "handover")
	check(events == ["yard"] and Store.read().get("id") == "yard", "yard slot")
	print("[probe] handover time=", intro.elapsed, " feet=", player.global_position)
	var path := [["entry",15,0.6,12.35], ["lobby",15,0.6,3.65]]
	if via:
		path.append_array([["outside103",1.5,0.6,3.65], ["inside103",1.5,0.6,5.60], ["back103",1.5,0.6,3.65]])
	path.append_array([["turn",10.05,0.6,3.65], ["foot",10.05,0.6,5.68], ["flight1",10.05,1.54,8.25],
		["landing",10.05,2.475,11.42], ["turn2",8.35,2.475,11.42], ["flight2",8.35,3.41,8.25],
		["upper",8.35,4.35,4.32], ["outside203",1.5,4.35,4.32], ["inside203",1.5,4.35,6.40]])
	for q in path:
		if not await walk(q[0],q[1],q[2],q[3]): break
	key(KEY_W, false)
	check(game.route.can_start_rollcall() and events == ["yard","stairs"], "arrival at 203")
	print("[probe] walk %.3f m maxXZ=%.4f maxY=%.4f" % [travel,max_step,max_rise])
	await after_walk()
	finish()

func finish() -> void:
	if FileAccess.file_exists(Store.slot_path):
		DirAccess.remove_absolute(ProjectSettings.globalize_path(Store.slot_path))
	print("[probe] ", "FAILED" if failed else "PASS")
	quit(1 if failed else 0)
