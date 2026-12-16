extends "res://tests/integration.gd"
## Положение лёжа: Z ложит игрока (низкая капсула, глаза у земли, медленный ход), Z снова поднимает;
## под низким потолком встать нельзя.
func _ready():
	await _start_world()
	player.global_position = Vector3(0, 0, 0) if false else player.global_position
	await wait_frames(30)
	var h0: float = (player.shape.shape as CapsuleShape3D).height
	var eye0: float = player.head.position.y
	await tap(KEY_Z)
	await wait_frames(60)
	var cap := player.shape.shape as CapsuleShape3D
	check(player.prone > 0.99, "prone reached")
	check(cap.height < 0.7 and h0 > 1.6, "capsule low when prone (%.2f vs %.2f)" % [cap.height, h0])
	check(player.head.position.y < 0.5 and eye0 > 1.5, "eye near ground (%.2f)" % player.head.position.y)
	check(player.is_on_floor(), "still on floor")
	var arms = player.current.get("arms") if player.current else null
	print("[prone] weapon arms: ", arms)
	# встаём
	await tap(KEY_Z)
	await wait_frames(90)
	check(player.prone < 0.01 and (player.shape.shape as CapsuleShape3D).height > 1.6, "stood up")
	# встать из положения лёжа под потолком нельзя
	player.set_prone(true)
	await wait_frames(60)
	var ceil := StaticBody3D.new(); var cs := CollisionShape3D.new(); var bx := BoxShape3D.new(); bx.size = Vector3(4, 0.2, 4)
	cs.shape = bx; ceil.add_child(cs); add_child(ceil)
	ceil.global_position = player.global_position + Vector3(0, 0.9, 0)
	await wait_frames(5)
	player.set_prone(false)
	await wait_frames(90)
	check(player.prone > 0.3, "cannot stand under a low ceiling (prone=%.2f)" % player.prone)
	ceil.queue_free()
	await wait_frames(60)
	check(player.prone < 0.01, "stands after ceiling removed")
	print("[prone] failures=", failures)
	get_tree().quit(failures)
