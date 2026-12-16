extends Node3D

const Furniture := preload("res://scripts/school/furniture_physics.gd")
var failures := 0

func _check(ok: bool, label: String) -> void:
	print("[furniture] ", "OK " if ok else "FAIL ", label)
	if not ok: failures += 1

func _item(desk: bool, pos: Vector3) -> RigidBody3D:
	var item := RigidBody3D.new()
	item.freeze = true
	item.mass = 14.0 if desk else 4.0
	item.position = pos
	Furniture.configure(item, desk)
	add_child(item)
	return item

func _player(pos: Vector3) -> CharacterBody3D:
	var player := CharacterBody3D.new()
	player.collision_layer = 8
	player.collision_mask = 1
	var shape := CapsuleShape3D.new()
	shape.radius = 0.29
	shape.height = 1.74
	var cs := CollisionShape3D.new()
	cs.shape = shape
	cs.position.y = 0.87
	player.add_child(cs)
	player.position = pos
	add_child(player)
	return player

func _ray(item: RigidBody3D, start: Vector3, end: Vector3) -> bool:
	var query := PhysicsRayQueryParameters3D.create(item.to_global(start), item.to_global(end), 1)
	var result := get_world_3d().direct_space_state.intersect_ray(query)
	return result.get("collider") == item

func _ready() -> void:
	var floor_body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(32, 1, 32)
	cs.shape = box
	floor_body.add_child(cs)
	floor_body.position.y = -0.5
	add_child(floor_body)
	var chair := _item(false, Vector3(0, 0, -2))
	var desk := _item(true, Vector3(0, 0, 2))
	var still := _item(true, Vector3(0, 0, 6))
	var fallen := _item(true, Vector3(0, 0.26, -6))
	fallen.rotation.z = PI / 2
	var players := [_player(Vector3(-1, 0, -2)), _player(Vector3(-1, 0, 2))]
	for i in 4: await get_tree().physics_frame
	_check(not _ray(desk, Vector3(-1, 0.3, 0), Vector3(1, 0.3, 0)), "under desk")
	_check(_ray(desk, Vector3(0, 1, 0), Vector3(0, 0.65, 0)), "desk top")
	_check(not _ray(chair, Vector3(-1, 0.24, 0), Vector3(1, 0.24, 0)), "between chair legs")
	_check(_ray(chair, Vector3(-1, 0.72, 0), Vector3(1, 0.72, 0)), "chair back")
	_check(not _ray(fallen, Vector3(-0.24, 0.3, 0), Vector3(1, 0.3, 0)), "fallen desk opening")
	_check(_ray(fallen, Vector3(-1, 0.74, 0), Vector3(1, 0.74, 0)), "fallen desk top")
	var wish := Vector3.RIGHT * 3.48
	for i in 32:
		for player: CharacterBody3D in players:
			player.velocity = wish + Vector3.DOWN * 0.2
			player.move_and_slide()
			Furniture.push(player, wish, 1.0 / 60.0)
		await get_tree().physics_frame
	print("[furniture] chair x=",chair.position.x," desk x=",desk.position.x)
	_check(not chair.freeze and chair.position.x > 0.08, "chair push")
	_check(not desk.freeze and desk.position.x > 0.04, "desk push")
	_check(chair.position.x > desk.position.x, "lighter chair moves further")
	_check(still.freeze and still.position.x == 0, "untouched furniture")
	for i in 240: await get_tree().physics_frame
	for prop in [chair, desk]:
		_check(prop.position.y > -0.1 and prop.linear_velocity.length() < 0.05, "settles on floor")
	print("[furniture] failures=", failures)
	get_tree().quit(1 if failures else 0)
