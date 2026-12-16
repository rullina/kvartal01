extends SceneTree

var failures := 0

func _initialize() -> void:
	run.call_deferred()

func check(ok: bool, label: String) -> void:
	if not ok:
		failures += 1
		print("[check] FAIL ", label)

func run() -> void:
	change_scene_to_file("res://scenes/loading.tscn")
	var opening
	for i in 900:
		await process_frame
		if current_scene: opening = current_scene.get_node_or_null("Arrival")
		if opening and opening.running: break
	if not opening or not opening.running:
		print("[check] FAIL no opening")
		quit(1)
		return
	var game = opening.game
	var player = game.player
	check(not player.controls_enabled and root.get_camera_3d() == opening.cam, "drive")
	for i in 300:
		await process_frame
		if opening.walking: break
	check(opening.walking and player.controls_enabled and game.sandbox.active, "handover")
	check(root.get_camera_3d() == player.cam and game.ui.visible, "camera and HUD")
	check(player.weapons.has_all(["ak","pm"]) and not player.weapons.has("mg") and player.current.id == "ak", "inventory: в начале только АК и ПМ")
	var crowd = opening.audience
	var total: int = crowd.total_count()
	print("[cast] total=",total," rooms=",crowd.room_counts())
	check(total >= 155, "full classrooms")
	for code in ["101","102","103","201","202","203"]:
		check(crowd.room_counts()[code] >= 18, "filled "+code)
	seed(381)
	var regular := 0
	var small := 0
	var scales := {}
	var variants := {}
	var low := INF
	var high := -INF
	var wrists := INF
	for person in opening.audience._all:
		var sk: Skeleton3D = person.sk
		var chair: Vector3 = person.chair.global_position
		var pelvis := sk.to_global(sk.get_bone_global_pose(sk.find_bone("Bip01 Pelvis")).origin) - chair
		var head := sk.to_global(sk.get_bone_global_pose(person.head).origin) - chair
		var hit: PhysicalBone3D = person.body.hitboxes[3]
		var scale: float = person.stature
		check(is_equal_approx(person.node.scale.y,scale), "applied height")
		if is_equal_approx(scale,1.0):
			regular += 1
			check(not person.body.has_meta("age_years"), "original age unchanged")
		elif scale >= 0.70 and scale <= 0.80:
			small += 1
			check(person.body.get_meta("age_years", 0) == 18, "18 years old")
			var model_id: String = person.body.variant
			check(model_id in opening.audience.YOUNG_ADULTS, "young adult variant")
			variants[model_id] = variants.get(model_id,0) + 1
			scales[roundi(scale*100)] = true
		check(absf(pelvis.y - (0.4625 + 0.0915*scale)) < 0.012, "seated pelvis")
		check(hit.global_position.distance_to(chair+head) < 0.22, "head follows skeleton")
		low = minf(low,head.y)
		high = maxf(high,head.y)
		for side in ["L","R"]:
			var wrist := sk.to_global(sk.get_bone_global_pose(sk.find_bone("Bip01 "+side+" Hand")).origin) - chair
			wrists = minf(wrists,wrist.y)
	print("[variants] ",variants)
	check(variants.size()==10,"all young adult models")
	for count in variants.values(): check(absf(count-small/10.0) < 1.0,"balanced variants")
	print("[cast] regular=",regular," shorter=",small," steps=",scales.size())
	check(absf(regular-total/10.0) <= 0.6 and regular+small == total and scales.size() == 11,"height distribution")
	check(wrists > 0.755, "wrists above desks")
	print("[height] seated head ", low, " .. ", high, " min wrist ", wrists)
	# Проверяем реальное движение капсулы через ступени и порог без прыжка.
	player.set_physics_process(false)
	for i in 175:
		await physics_frame
		player.velocity = Vector3(0,-1.0,-3.48)
		player.move_and_slide()
		if player.global_position.z < 12.8: break
	await process_frame
	check(opening.entered and game.school.room_at(player.global_position) != "", "entrance")
	# Проверяем камеру игрока у каждого дверного проёма, включая нижний этаж.
	for code in ["101","102","103","201","202","203","204","Учительская"]:
		var room: Dictionary = game.school.room(code)
		var rect: Rect2 = room.rect
		player.global_position = Vector3(opening.audience.DOORS[code],room.y0,rect.position.y+0.3)
		player.look_at_point(Vector3(rect.get_center().x,room.y0+1.05,rect.get_center().y))
		await process_frame
		await physics_frame
		var seen := 0
		for person in opening.audience._all:
			if person.number != code: continue
			var sk: Skeleton3D = person.sk
			var point := sk.to_global(sk.get_bone_global_pose(person.head).origin)
			if not player.cam.is_position_in_frustum(point): continue
			var ray := PhysicsRayQueryParameters3D.create(player.cam.global_position,point,1)
			if not player.get_world_3d().direct_space_state.intersect_ray(ray).is_empty(): continue
			for mesh in sk.find_children("*","MeshInstance3D",true,false):
				if mesh.is_visible_in_tree() and mesh.mesh and (mesh.layers & player.cam.cull_mask):
					seen += 1
					break
		print("[visible] ",code," ",seen)
		check(seen > 0, "visible from " + code)
	# Один сигнал из 103 должен поднять оба этажа. Повтор не начинает отсчёт заново.
	var room103: Dictionary = game.school.room("103")
	player.global_position = Vector3(1.5,room103.y0,5.6)
	player.pitch = 1.2
	player.yaw = PI
	for i in 25: await process_frame
	check(crowd.observed_room.begins_with("103") and crowd.rooms_alerted.is_empty(),"quiet before alarm")
	player.current.trigger()
	for i in 22: await physics_frame
	check(crowd.rooms_alerted.keys()==["103"],"closest room first")
	crowd.hear_shot(player.global_position,"repeat")
	for i in 53: await physics_frame
	check(crowd.rooms_alerted.keys()==["103","102"],"neighbour second")
	var active := 0
	var moved := 0
	for person in crowd._all:
		if person.number != "103": continue
		var guest = person.body
		if not guest.seated and guest.alive: active += 1
		if guest.global_position.distance_to(person.chair.global_position) > 0.32: moved += 1
	print("[response] room=103 standing=",active," moving=",moved)
	check(active==crowd.room_counts()["103"] and moved > 0,"response in 103")
	player.global_position = Vector3(12.5,game.school.F1,9.0)
	for i in 470: await physics_frame
	print("[wave] ",crowd.rooms_alerted)
	check(crowd.rooms_alerted.size()==8 and crowd.wave.is_empty(),"building alarm")
	for code in ["201","202","203","204","Учительская"]:
		check(crowd.rooms_alerted.get(code,0.0) > crowd.rooms_alerted.get("101",INF)+1.4,"second floor pause "+code)
	for i in 450: await physics_frame
	var left := {}
	var falls := 0
	for person in opening.audience._all:
		var guest = person.body
		if not guest.alive: continue
		check(not guest.seated, "responds in " + person.number)
		falls += guest.falls
		if guest.global_position.z < game.school.room(person.number).rect.position.y:
			left[person.number] = left.get(person.number,0)+1
	print("[escape] ",left," falls=",falls)
	check(left.size()==8,"at least one exit from each room")
	await _test_crossing(opening)
	var effects = opening.audience.splatter
	player.global_position = Vector3(-2.0,game.school.F2,9.0)
	for i in 45:
		effects.burst(player.cam.global_position,Vector3.BACK)
		await physics_frame
	for i in 6: await physics_frame
	print("[effects] marks=",effects.marks.size()," ceilings=",effects.ceiling_hits," walls=",effects.wall_hits)
	check(effects.marks.size() == effects.MAX_MARKS and effects.pending.is_empty(),"mark pool")
	check(effects.ceiling_hits > 0 and effects.wall_hits > 0,"surface coverage")
	if failures == 0: print("[check] OK free roam")
	print("[free-roam] failures=",failures)
	quit(1 if failures else 0)

# Изолированный участок с настоящими физическими костями на отдельном полу.
func _test_crossing(opening: Node) -> void:
	var floor_node := StaticBody3D.new()
	var collider := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(20,1,20)
	collider.shape = box
	floor_node.add_child(collider)
	opening.add_child(floor_node)
	var center := Vector3(400,0,400)
	floor_node.global_position = center - Vector3.UP*0.5
	var group := []
	for seat in opening.audience._all:
		var g = seat.body
		if not g.alive or g.state in ["knocked","rising"]: continue
		g.set_physics_process(false)
		g.velocity = Vector3.ZERO
		g.model.position.y = 0.0
		g.global_position = center + Vector3.RIGHT*(group.size()*0.7-5.0)
		group.append(g)
		if group.size() == 10: break
	check(group.size()==10,"sample for crossing")
	if group.size() < 10: return
	var runner = group[0]
	var mgr = runner.BodyManager.of(self)
	var before: int = mgr.made_room_n
	var top := 0.0
	for i in range(1,10):
		var body = group[i]
		body.global_position = center
		await process_frame
		await physics_frame
		var hit: PhysicalBone3D = body.hitboxes[[3,2,6,12][i%4]]
		body.on_bullet(hit,{"velocity":Vector3.DOWN,"position":hit.global_position})
		check(not body.alive and body.sim.is_simulating_physics(),"single impact")
		check(hit.collision_layer == 16 and hit.collision_mask & 16 != 0,"stack collision")
		if i == 1:
			check(body.separate(body.hitboxes[6],Vector3.RIGHT),"split skin")
			check(not body.separate(body.hitboxes[6],Vector3.RIGHT),"no duplicate")
		for frame in 24: await physics_frame
	for i in 180: await physics_frame
	for i in range(1,10):
		var pelvis: Vector3 = group[i].hitboxes[0].global_position
		check(pelvis.is_finite() and pelvis.y > -0.1 and pelvis.y < 3.5,"stable pile")
		top = maxf(top,pelvis.y)
	print("[stack] lifts=",mgr.made_room_n-before," pelvis_top=",top)
	check(mgr.made_room_n>before and top>0.3,"vertical layers")
	runner.global_position = center+Vector3.LEFT*2.8
	runner.path = PackedVector3Array([center+Vector3.RIGHT*3.0])
	runner.waypoint = 0
	runner.cooldown = 2.5
	runner.set_physics_process(true)
	var peak := 0.0
	for i in 150:
		await physics_frame
		peak = maxf(peak,runner.model.position.y)
	print("[crossing] distance=",runner.global_position.x-center.x+2.8," step=",peak)
	check(peak>0.05 and runner.global_position.x>center.x+2.0,"cross pile during cooldown")
	runner.cooldown = 0
	runner._trip(Vector3.RIGHT*2)
	check(runner.state=="knocked" and runner.hitboxes[0].collision_mask & 16 != 0,"fall")
	for i in 330: await physics_frame
	check(runner.state!="knocked" and runner.collision_mask & 16 == 0,"recovery")

## Шаблон экспорта Windows запускает игровую сцену даже с --script.
## Этот тест вызывается самой сценой по отдельному флагу после поездки.
static func verify_export(opening: Node) -> void:
	var tree := opening.get_tree()
	var player = opening.game.player
	var room: Dictionary = opening.game.school.room("103")
	player.reset_to(Transform3D(Basis(),Vector3(1.5,room.y0+0.03,5.6)),PI,1.2)
	for i in 30: await tree.process_frame
	player.current.trigger()
	for i in 90: await tree.physics_frame
	var active := 0
	var moving := 0
	for seat in opening.audience._all:
		if seat.number != "103": continue
		if not seat.body.seated: active += 1
		if seat.body.global_position.z < 5.0 or seat.body.waypoint > 0: moving += 1
	var other = opening.audience.seats[0].body
	var head: PhysicalBone3D = other.hitboxes[3]
	other.on_bullet(head,{"position":head.global_position,"velocity":Vector3.DOWN})
	for frame in 3: await tree.physics_frame
	var ragdoll: bool = not other.alive and other.sim.is_simulating_physics() and head.is_simulating_physics()
	print("[packed] room=103 standing=",active," moving=",moving," ragdoll=",ragdoll)
	for i in 420: await tree.physics_frame
	var rooms: int = opening.audience.rooms_alerted.size()
	print("[packed] rooms=",rooms," actors=",opening.audience.total_count())
	var ok: bool = active == opening.audience.room_counts()["103"] and moving > 0 and ragdoll and rooms == 8
	print("[packed] failures=",0 if ok else 1)
	tree.quit(0 if ok else 1)
