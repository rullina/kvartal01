extends Node3D
## Одиночный труп на ровном полу: не взлетает и не подпрыгивает (регресс сборки 28: make_room поднимал стоящего на 1.8 м,
## потому что исключения собственных костей терялись). godot --headless --fixed-fps 60 res://tests/bounce.tscn
const BodyManager := preload("res://scripts/actors/body_manager.gd")
var failures := 0

func _ready() -> void:
	seed(7)
	var sb := StaticBody3D.new(); sb.collision_layer = 1
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(60, 0.5, 60); cs.shape = sh; sb.add_child(cs)
	sb.position = Vector3(0, -0.25, 0); add_child(sb)
	await get_tree().physics_frame
	var mode := ""
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--mode="): mode = a.substr(7)
	if mode == "nomgr": BodyManager.enabled = false
	for sc in ["bullet", "defA", "defB", "defC"]:
		for k in 3:
			await _one(sc, k)
	print("[bounce] failures=", failures)
	get_tree().quit(failures)

func _one(sc: String, k: int) -> void:
	var a = load("res://scenes/actors/actor.tscn").instantiate()
	a.position = Vector3(k * 6.0 - 6.0, 0, 0)
	a.configure("swat")
	add_child(a)
	await get_tree().create_timer(0.4, false).timeout
	var dir := Vector3(0.1, 0.15, -1.0).normalized()
	var hb: PhysicalBone3D = a.hitboxes[2]
	a._die(dir, 50.0, hb, hb.global_position)
	await get_tree().physics_frame
	if sc != "bullet":
		var imp := Vector3.ZERO
		if sc == "defA": imp = -Vector3(0,0,1) * 20.0 + Vector3(0, 7.0, 0)
		elif sc == "defB": imp = Vector3(0, 25, 0) + Vector3(0, 0, -60)
		elif sc == "defC": imp = Vector3(10, 14.0, -10)
		a.hitboxes[0].apply_central_impulse(imp)
		a.hitboxes[2].apply_impulse(imp * 0.4, Vector3(0.05, 0, 0))
	var maxy := 0.0; var bounces := 0; var prev_vy := 0.0; var landed := false
	var t := 0.0
	while t < 5.0:
		await get_tree().physics_frame
		t += get_physics_process_delta_time()
		var p: PhysicalBone3D = a.hitboxes[0]
		maxy = maxf(maxy, p.global_position.y)
		var vy := p.linear_velocity.y
		if t > 0.3 and prev_vy < -1.0 and vy > 1.0: bounces += 1
		prev_vy = vy
	print("PROBE %s #%d maxY=%.2f bounces=%d" % [sc, k, maxy, bounces])
	if maxy > 1.4 or bounces > 0:
		failures += 1
		print("[check] FAIL corpse %s #%d flew/bounced (maxY %.2f, bounces %d)" % [sc, k, maxy, bounces])
	a.queue_free()
