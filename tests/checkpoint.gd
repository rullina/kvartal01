extends "res://tests/integration.gd"
const Store := preload("res://scripts/core/checkpoint_store.gd")
const Snapshot := preload("res://scripts/core/snapshot.gd")

func _ready() -> void:
	await _start_world()
	Store.slot_path = "user://test-checkpoint-%d.save" % OS.get_process_id()
	var snap := Snapshot.new(self)
	var stats := {"seconds": 12.5, "distance": 5.0, "damage": 27.0, "deaths": 1}
	sandbox.activate(true)
	player.hp = 73.0
	player.select("pm")
	player.current.ammo.mag = 4
	player.current.ammo.reserve = 11
	player.weapons.ak.ammo.mag = 13
	var leaf: SchoolDoorLeaf = school.door_leaves[0]
	leaf.close_now()
	leaf.hp = 85
	var outside: SchoolDoorLeaf = school.entry_leaves[0]
	outside.open_now(outside.hinge - outside.basis_w.z)
	var h = school.hatch
	var start: Transform3D = h.lid_pivot.transform
	var data := snap.capture("stairs", 0, stats)
	check(Store.write(data) == OK, "write")
	var saved := Store.read()
	check(saved == data and not saved.is_empty(), "read back all fields")
	if saved.is_empty():
		get_tree().quit(1)
		return
	stats.deaths = 2
	check(saved.stats.deaths == 1, "independent stats")
	leaf.knock_out()
	outside.knock_out()
	h.open(0.6)
	h.lid_pivot.hide()
	h.lid_body.collision_layer = 0
	h.lid_pivot.position.y += 3.0
	await wait_frames(3)
	player.hp = 2
	player.current.ammo.mag = 1
	sandbox.give_extra()
	player.select("rifle")
	player.global_position += Vector3.RIGHT * 8.0
	snap.restore_player(saved)
	check(player.hp == 73 and player.global_position == data.position and player.controls_enabled, "position, health")
	check(player.weapons.size() == 2 and player.current.id == "pm" and player.current.ammo.mag == 4 and player.current.ammo.reserve == 11 and player.weapons.ak.ammo.mag == 13, "inventory")
	snap.restore_school(saved)
	await wait_frames(48)
	leaf = school.door_leaves[0]
	outside = school.entry_leaves[0]
	check(not leaf.is_open() and leaf.hp == 85 and leaf.collision_layer == 1 and leaf.is_in_group("school_door"), "restore knocked leaf")
	check(outside.is_open() and outside.target < 0 and outside.collision_layer == SchoolDoorLeaf.GHOST_LAYER, "glass door")
	check(get_tree().get_nodes_in_group("door_debris").is_empty(), "no duplicate leaves")
	check(not h.is_open and h.lid_pivot.visible and h.lid_pivot.transform == start and h.lid_body.collision_layer == 1, "cancel motion and restore lid")
	leaf.knock_out()
	await wait_frames(2)
	h.open(0.1)
	h.lid_pivot.hide()
	var broken := snap.capture("stairs", 0, stats)
	check(Store.write(broken) == OK, "replace existing slot")
	snap.restore_school(saved)
	snap.restore_school(Store.read())
	check(not is_instance_valid(school.door_leaves[0]) and not h.lid_pivot.visible and h.lid_body.collision_layer == 0, "saved broken door and lost lid")
	var invalid := saved.duplicate(true)
	invalid.hp = NAN
	check(Store.write(invalid) == ERR_INVALID_DATA and Store.read() == broken, "bad update keeps old slot")
	var file := FileAccess.open(Store.slot_path, FileAccess.READ_WRITE)
	file.seek(36)
	var original := file.get_8()
	file.seek(36)
	file.store_8(original ^ 1)
	file.close()
	check(Store.read().is_empty(), "reject damaged slot")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(Store.slot_path))
	print("[checkpoint] failures=", failures)
	get_tree().quit(failures)
