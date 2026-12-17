extends Node3D
const Actor := preload("res://scripts/actors/actor.gd")
const RocketboxJointMap := preload("res://tests/rocketbox_joint_map.gd")
var maxima := {}
var samples := {}
var actors := []
var errors := 0

func _ready():
	seed(728)
	var joint_map := RocketboxJointMap.new(Actor.RAG)
	var floor_body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(160,1,100)
	cs.shape = box
	floor_body.add_child(cs)
	floor_body.position.y = -0.5
	add_child(floor_body)
	for kind in Actor.MODELS:
		for variant in Actor.MODELS[kind]:
			var a := Actor.new()
			a.configure(kind, variant)
			a.position = Vector3((actors.size()-10)*5,0.02,0)
			add_child(a)
			actors.append(a)
			if a.hitboxes.size()!=14: errors+=1
			joint_map.check_model(variant, a.skel, a.hitboxes)
			a.skel.skeleton_updated.connect(_record.bind(a))
	print("[rocketbox_joint_map] models=", actors.size(), " failures=", joint_map.failures)
	errors += joint_map.failures
	for i in 25: await get_tree().physics_frame
	for a in actors:
		var h = a.hitboxes[2]
		a._knock(Vector3(0.15,0.1,-1).normalized(),32.0,h,h.global_position)
	for i in 310: await get_tree().physics_frame
	for a in actors:
		if a.state!="idle" or a.sim.is_simulating_physics(): errors+=1
		for hb in a.hitboxes:
			if hb.collision_layer != 2 or not hb.global_transform.is_finite(): errors+=1
	for stage in ["idle", "knocked", "rising"]:
		if samples.get(stage,0) == 0: errors+=1
		for segment in ["UpperArm","Forearm","Hand","Thigh","Calf","Foot"]:
			var limit := 0.05 if stage == "knocked" else (0.01 if segment == "Thigh" else 0.001)
			var peak = maxima.get(stage+" "+segment,[INF])[0]
			if not is_finite(peak) or peak > limit: errors+=1
	print("[joints] models=",actors.size()," errors=",errors," counts=",samples)
	for k in maxima: print(k," ", maxima[k])
	get_tree().quit(1 if errors else 0)

func _record(a):
	var sk: Skeleton3D = a.skel
	var state: String = a.state
	samples[state]=samples.get(state,0)+1
	for side in ["L","R"]:
		for segment in ["UpperArm","Forearm","Hand","Thigh","Calf","Foot"]:
			var i := sk.find_bone("Bip01 "+side+" "+segment)
			var v := sk.get_bone_pose_position(i)
			var rest := sk.get_bone_rest(i).origin
			var diff := absf(v.length()-rest.length())
			var key: String = state+" "+segment
			if not maxima.has(key) or maxima[key][0]<diff:
				maxima[key]=[diff,rest.length(),v.length(),a.variant,Engine.get_physics_frames()]
