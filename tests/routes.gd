extends "res://tests/integration.gd"

func walk(start: Vector3, angle: float, ticks: int, expected_h: float, label: String) -> void:
	player.reset_to(Transform3D(Basis(), start+Vector3.UP*0.1),angle,0)
	await wait_frames(15)
	key(KEY_W)
	await wait_frames(ticks)
	key(KEY_W,false)
	await wait_frames(24)
	print("[route] ",label," ",start, " -> ",player.global_position)
	if label == "ladder":
		# С W игрок продолжает движение вверх по скату после выхода.
		expected_h = district.roof_height(player.global_position.x, player.global_position.z)
		check(not player.climbing and expected_h > 8.5, "ladder exit")
	check(player.is_on_floor() and absf(player.global_position.y-expected_h) < 0.12, label)

func _ready():
	seed(219)
	# Запускаем игру напрямую, без второго набора проверок.
	await _start_world()
	await walk(_mk("PlayerSpawn").global_position, PI/2, 392, _mk("RoofSpawn").global_position.y, "ladder")
	await walk(Vector3(10.05,0.6,5.4), PI, 101, 2.475, "main 1")
	await walk(Vector3(8.35,2.475,11.05), 0, 101, 4.35, "main 2")
	await walk(Vector3(-19.5,0.6,-6.7), PI/2, 109, 2.475, "back 1")
	await walk(Vector3(-25.5,2.475,-9.9), -PI/2, 109, 4.35, "back 2")
	player.reset_to(Transform3D(Basis(),Vector3(-24,0.1,-30)),0,0)
	await wait_frames(20)
	key(KEY_C)
	await wait_frames(42)
	check(player.crouch>0.98 and player.shape.shape.height < 1.18, "crouch capsule")
	var ceiling := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(2.0,0.1,2.0)
	cs.shape = box
	ceiling.add_child(cs)
	ceiling.position = player.global_position+Vector3.UP*1.4
	add_child(ceiling)
	await wait_frames(5)
	key(KEY_C,false)
	await wait_frames(30)
	check(player.crouch>0.98 and player.is_on_floor(), "clearance blocked")
	ceiling.queue_free()
	await wait_frames(45)
	check(player.crouch<0.01 and player.shape.shape.height > 1.73, "stand clear")
	get_tree().quit(failures)
