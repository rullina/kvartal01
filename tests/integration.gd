extends "res://scripts/game.gd"

var failures := 0

func check(ok: bool, what: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", what)

func wait_frames(n: int):
	for i in n: await get_tree().physics_frame

func key(code: Key, pressed := true):
	var ev := InputEventKey.new()
	ev.physical_keycode = code
	ev.pressed = pressed
	Input.parse_input_event(ev)

func tap(code: Key):
	key(code)
	await wait_frames(2)
	key(code,false)
	await wait_frames(2)

func _start_world():
	seed(1724)
	await super._ready()
	await wait_frames(6)

func _ready():
	await _start_world()
	if "--cut" in OS.get_cmdline_user_args():
		story.take_rifle()
		await wait_frames(4)
		story._choice.box.button_pressed = true
		await wait_frames(24)
		story.civilian_down(null)
		story.civilian_down(null)
		check(story.phase == "wave1" and player.controls_enabled, "police arrive at once, controls kept")
		await tap(KEY_F9)
		await wait_frames(328)
		check(story.phase == "sandbox" and player.controls_enabled, "cut timer cancelled")
		get_tree().quit(failures)
		return
	story.take_rifle()
	await wait_frames(4)
	story._choice.box.button_pressed = true
	await tap(KEY_F9)
	await wait_frames(28)
	check(story.phase == "sandbox" and player.controls_enabled and not is_instance_valid(story._choice), "F9 interrupts choice")
	await tap(KEY_F6)
	check(story.phase == "sandbox", "sandbox isolated")
	player.damage(120)
	check(not player.is_downed and player.hp == 100 and player.controls_enabled, "sandbox damage")
	check(player.weapons.size() == 3 and player.current.id == "rpg", "F9 equipment")
	var count := get_tree().get_nodes_in_group("actor").size()
	var reserve: int = link.crowd.runners_left
	await tap(KEY_U)
	check(get_tree().get_nodes_in_group("actor").size() >= count + 8 and link.crowd.runners_left == reserve, "U crowd")
	var breaker = school.breaker
	var ai = link.police
	var target = breaker.targets[0]
	var unit = ai.deploy("police", [Vector3(-40, 0.1, -39)])[0]
	var u = ai.units.back()
	ai._taken.erase(u.cover)
	u.cover = target.body
	ai._taken[u.cover] = u
	breaker._break(target,target.xf.origin,0.1)
	await wait_frames(4)
	check(not ai.covers.has(target.body) and u.cover != target.body and not ai._taken.has(target.body), "removed cover")
	unit.queue_free()
	await wait_frames(2)
	var hatch: SchoolHatch = school.hatch
	var world := get_world_3d().direct_space_state
	var top: Vector3 = hatch.center + Vector3.UP * 3
	var below: Vector3 = hatch.center - Vector3.UP * 2
	var hit := world.intersect_ray(PhysicsRayQueryParameters3D.create(top,below,1))
	check(hit.get("collider") == hatch.lid_body, "lid closed")
	var on_roof := 0
	var tested := 0
	for ix in range(20):
		for iz in range(26):
			var x := -27.87 + ix * 0.5
			var z := -10.8 + iz * 0.5
			if SchoolHatch.OPENING.has_point(Vector2(x,z)): continue
			var origin := Vector3(x,12,z)
			var floor_hit := world.intersect_ray(PhysicsRayQueryParameters3D.create(origin,Vector3(x,8.46,z),1))
			if floor_hit: on_roof += 1
			tested += 1
	check(on_roof == tested, "roof support %d/%d" % [on_roof,tested])
	player.reset_to(Transform3D(Basis(),hatch.top_point()+Vector3.UP*0.25),PI,0)
	await wait_frames(35)
	print("[hatch] entry ",player.global_position," target ",hatch.top_point())
	check(sandbox._near_hatch(), "entry prompt")
	await tap(KEY_E)
	check(player.in_hatch and not player.controls_enabled, "E descent")
	await wait_frames(60)
	var clear := 0
	for dx in [-0.38,0.0,0.38]:
		for dz in [-0.38,0.0,0.38]:
			var off := Vector3(dx,0,dz)
			hit = world.intersect_ray(PhysicsRayQueryParameters3D.create(top+off, below+off,1))
			if hit.is_empty(): clear += 1
			else: print("[hatch] blocked ",hit.position," ",hit.collider)
	check(clear == 9, "open shaft %d/9" % clear)
	var obstructed := 0
	var q := PhysicsShapeQueryParameters3D.new()
	q.shape = player.shape.shape
	q.collision_mask = 1
	for i in 250:
		if player.in_hatch and player.global_position.y < 9.1 and player.global_position.y > 4.42:
			q.transform = player.shape.global_transform
			if world.intersect_shape(q,1).size()>0:
				if obstructed == 0: print("[hatch] overlap ", player.global_position, world.intersect_shape(q,1))
				obstructed += 1
		await wait_frames(1)
	check(obstructed == 0, "capsule clear, blocked frames=%d" % obstructed)
	print("[hatch] exit ",player.global_position, " room=",school.room_at(player.global_position))
	check(player.is_on_floor() and absf(player.global_position.y-4.35) < 0.06 and player.controls_enabled and not hatch.is_open, "second floor")
	await tap(KEY_T)
	await tap(KEY_Y)
	await tap(KEY_H)
	await wait_frames(20)
	check(get_tree().get_nodes_in_group("vehicle").size()>=3 and get_tree().get_nodes_in_group("heli").size()>=1, "T/Y/H spawns")
	print("[integration] failures=",failures)
	get_tree().quit(failures)
