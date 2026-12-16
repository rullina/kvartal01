extends SceneTree
var failures := 0
func _initialize() -> void:
	run.call_deferred()
func check(condition: bool,label: String) -> void:
	if not condition: failures+=1
	print("[evac] ", "OK " if condition else "FAIL ",label)

func run() -> void:
	var school=load("res://scenes/school/school_interior.tscn").instantiate()
	root.add_child(school)
	var a=load("res://scripts/arrival/audience.gd").new()
	root.add_child(a)
	a.build(school,"203")
	await process_frame
	check(a.room_counts()=={"201":18,"202":29,"203":27},"74 adults in three rooms")
	check(a.seats.size()==27 and a.total_count()==74,"203 seating API")
	check(a.find_children("*","CollisionObject3D",true,false).is_empty() and get_nodes_in_group("civilian").is_empty(),"visual extras only")
	var sk: Skeleton3D = a.seats[2].sk
	var hand := sk.find_bone("Bip01 R Hand")
	var rest := sk.get_bone_global_pose(hand).origin
	a.ask_question()
	a.animate(0.65)
	var raised := sk.get_bone_global_pose(hand).origin
	check(a.seats[2].prefix=="crowd/f_" and raised.y>sk.get_bone_global_pose(a.seats[2].head).origin.y,"first-row woman raises hand")
	a.animate(2.6)
	check(sk.get_bone_global_pose(hand).origin.distance_to(rest)<0.025 and sk.get_bone_pose_rotation(hand).is_equal_approx(a._arm[2].base),"lowers hand while breathing")
	a.ask_question()
	a.animate(1.1)
	a.reset_scene()
	check(sk.get_bone_global_pose(hand).origin.is_equal_approx(rest),"reset during question")
	var seats: Array = []
	for person in a._all: seats.append(person.node.transform)
	a.evacuate()
	var doors := {}
	var escapes := 0
	var last_second := 0.0
	var bad_caps := 0
	for i in 541:
		a.animate(1.0/30)
		if i==125: check(a.moving_people().size()>=20,"moving subset for foley")
		var hall := 0
		var in_room := 0
		for person in a._all:
			if person.done: continue
			var p: Vector3=person.node.global_position
			if p.z>6.0 and p.x < 6.0: in_room+=1
			if p.z < 6.0: hall+=1
			if p.x < 6.0 and absf(p.z-6.0)<0.08:
				var offset: float = absf(p.x-a.ROOMS[person.number][0])
				if offset > 0.24: bad_caps+=1
				doors[person.node.get_instance_id()] = true
		if i%30==0: print("[evac] sec=",i/30," seated/room=",in_room," hall=",hall," downstairs=",a.escaped_count())
		if a.escaped_count()>escapes:
			last_second = float(i)/30.0
			escapes = a.escaped_count()
	check(doors.size()==74 and bad_caps==0,"all crossings inside doorframes")
	check(escapes==74,"all finished by 18 s, last %.2f"%last_second)
	a.reset_scene()
	var reset: bool = a.escaped_count()==0
	for i in a.total_count():
		var person:Dictionary = a._all[i]
		reset = reset and person.node.visible and seats[i].is_equal_approx(person.node.transform)
	check(reset,"reset poses and visibility")
	a.evacuate()
	a.animate(2.5)
	a.reset_scene()
	check(a.escaped_count()==0 and a.cue<0,"mid-scene reset")
	print("[evac] failures=", failures)
	quit(failures)
