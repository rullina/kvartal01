extends "res://tests/integration.gd"
## Гора тел в настоящей школе: SWAT вбегают через вход в фойе и гибнут один за другим.
## Проверяет, что в мире с мебелью и лестницей тела замораживаются, никто не проваливается
## и не вылетает из здания. godot --headless --fixed-fps 60 tests/bodies_school.tscn -- --nomouse --n=40 [--nomanager]

const BodyManager := preload("res://scripts/actors/body_manager.gd")
var spawned: Array = []

func _ready():
	var n_total := 40
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--n="): n_total = int(a.substr(4))
		elif a == "--nomanager": BodyManager.enabled = false
	await _start_world()
	await wait_frames(30)
	seed(99)
	var entrance: Vector3 = school.get_node("SchoolEntrance").global_position
	var frame_ms := 0.0; var frames := 0; var peak := 0.0
	var last_us := Time.get_ticks_usec()
	for i in n_total:
		var a = load("res://scenes/actors/actor.tscn").instantiate()
		a.configure("swat")
		add_child(a)
		a.global_position = entrance + Vector3(randf_range(-0.4, 0.4), 0.05, 1.2)
		a.run_to(Vector3(randf_range(12.0, 19.0), entrance.y, randf_range(5.0, 10.0)))
		spawned.append(a)
		# каждые ~8 кадров очередной боец погибает
		for k in 8:
			await get_tree().physics_frame
			var us := Time.get_ticks_usec()
			var ms := (us - last_us) / 1000.0; last_us = us
			frame_ms += ms; frames += 1; peak = maxf(peak, ms)
		var victim = spawned[maxi(0, spawned.size() - 1 - int(randf_range(2, 6)))]
		if victim.alive:
			var hb: PhysicalBone3D = victim.hitboxes[randi() % victim.hitboxes.size()]
			victim._die(Vector3(randf_range(-0.4, 0.4), 0.2, -1.0).normalized(), randf_range(30.0, 60.0), hb, hb.global_position)
	for a in spawned:
		if a.alive:
			var hb: PhysicalBone3D = a.hitboxes[2]
			a._die(Vector3(0.0, 0.2, -1.0), 40.0, hb, hb.global_position)
	var t_wait := 0.0
	var settled_ms := 0.0
	var settled_n := 0
	while t_wait < 25.0:
		await wait_frames(30)
		t_wait += 0.5
		var us := Time.get_ticks_usec()
		var ms := (us - last_us) / 1000.0 / 30.0; last_us = us
		if t_wait > 20.0: settled_ms += ms; settled_n += 1
	var frozen := 0; var lost := 0; var outside := 0
	for a in spawned:
		if a.frozen: frozen += 1
		var p: Vector3 = (a.hitboxes[0] as Node3D).global_position
		if p.y < entrance.y - 0.5: lost += 1
		if p.x < -30.0 or p.x > 24.0 or p.z < -20.0 or p.z > 16.0: outside += 1
	print("[bodies_school] n=%d spawn_phase_frame_mean=%.2fms peak=%.1fms settled_frame=%.2fms frozen=%d lost=%d outside=%d" % [spawned.size(), frame_ms / frames, peak, settled_ms / maxi(settled_n, 1), frozen, lost, outside])
	if BodyManager.enabled:
		check(frozen == spawned.size(), "all school corpses frozen (%d of %d)" % [frozen, spawned.size()])
	check(lost == 0, "no corpse fell through the floor")
	check(outside == 0, "no corpse left the building area")
	if BodyManager.enabled and frozen > 0:
		await _check_debris()
	print("[bodies_school] failures=", failures)
	get_tree().quit(failures)

func _check_debris() -> void:
	# Роняем кусок на верхнюю кость кучи без взрыва, который сам будит тела.
	var top: Vector3 = spawned[0].hitboxes[0].global_position
	for a in spawned:
		for hb in a.hitboxes:
			if hb.global_position.y > top.y: top = hb.global_position
	var mgr = BodyManager.of(get_tree())
	var old_limit := BodyManager.wake_max
	var before: int = mgr.woke_n
	for limit in [0, 1]:
		BodyManager.wake_max = limit
		school.spawn_chunk([[top + Vector3.UP * 0.9, Vector3(0.4, 0.25, 0.4)]], Basis.IDENTITY, top, 0.0, false)
		var piece: RigidBody3D = school.debris.back()
		await wait_frames(40)
		check(mgr.woke_n - before == limit, "falling wall chunk wakes %d bodies with wake_max=%d" % [limit, limit])
		piece.queue_free()
		await wait_frames(2)
	BodyManager.wake_max = old_limit
