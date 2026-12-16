extends Node3D

class TestSchool extends School:
	func _ready() -> void:
		_materials()

var failures := 0
var notices := 0

func check(ok: bool, label: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", label)

func _ready() -> void:
	seed(123)
	var school := TestSchool.new()
	add_child(school)
	var ground := StaticBody3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(50, 0.5, 50)
	var shape := CollisionShape3D.new()
	shape.shape = box
	ground.add_child(shape)
	ground.position.y = -0.25
	add_child(ground)
	var wall := SchoolWall.make(Vector2(1, 2), Vector2(1, 10), 0.0, 4.0, 0.16, [])
	wall.school = school
	school.add_child(wall)
	wall.cells_changed.connect(func(): notices += 1)
	var player := CharacterBody3D.new()
	player.collision_layer = 8
	player.collision_mask = 1
	var cap := CapsuleShape3D.new()
	cap.radius = 0.29
	cap.height = 1.74
	var cs := CollisionShape3D.new()
	cs.shape = cap
	cs.position.y = 0.87
	player.add_child(cs)
	add_child(player)
	player.position = Vector3(-0.5, 0.05, 6)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var action := Vector3(3,0,0)
	var point := Vector3(1,1,6)
	check(player.test_move(player.global_transform,action), "solid wall")
	check(wall.supports_point(point), "mount supported")
	wall.blast(point,1.8,3.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	check(not player.test_move(player.global_transform,action), "capsule through breach")
	check(not wall.supports_point(point) and notices == 1, "mount released once")
	player.position.z = 2.8
	check(player.test_move(player.global_transform,action), "side remains blocked")
	var panel := SchoolWall.make(Vector2(-10, -5), Vector2(10,-5),0.0,5.0,0.16,[])
	panel.school = school
	school.add_child(panel)
	# Задаём три оторванных участка, в том числе один длиннее лимита.
	panel.alive.fill(0)
	for c in [Vector2i(1,4),Vector2i(2,4),Vector2i(2,5),Vector2i(6,3),Vector2i(7,3)]:
		panel.alive[c.y * panel.nu + c.x] = 1
	for i in range(10,38): panel.alive[6 * panel.nu + i] = 1
	panel._drop_unsupported(Vector3(0,1,-4),5.0)
	panel._refresh(false)
	var chunks := get_tree().get_nodes_in_group("school_wall_chunk")
	check(chunks.size() == 8, "separate islands and bounded chunk size")
	var shapes := 0
	for part in chunks:
		shapes += part.find_children("*","CollisionShape3D",false,false).size()
		check(part.collision_layer == 17 and part.continuous_cd, "solid fragment")
	check(shapes == 9, "compound shape rectangles")
	await get_tree().physics_frame
	var from := Transform3D(Basis(), Vector3(-6.5,1.0,-6.5))
	check(player.test_move(from,Vector3(0,0,3)), "capsule against detached panel")
	for i in 125: await get_tree().physics_frame
	for part in chunks:
		check(part.global_transform.is_finite() and part.global_position.y < 1.25 and part.global_position.y > 0.0, "fall onto floor")
	print("[destruction] failures=",failures)
	get_tree().quit(1 if failures else 0)
