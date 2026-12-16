extends "res://tests/integration.gd"
## Входные двери школы: закрыты, открываются, плавно закрываются, распахнутая пропускает луч на уровне пояса.

func _blocked(from: Vector3, to: Vector3) -> bool:
	var q := PhysicsRayQueryParameters3D.create(from, to, 1)
	return not school.get_world_3d().direct_space_state.intersect_ray(q).is_empty()

func _ready():
	await _start_world()
	var leaves: Array = school.entry_leaves
	check(leaves.size() >= 2, "входные створки есть (%d)" % leaves.size())
	var closed := leaves.filter(func(l): return is_instance_valid(l) and not l.is_open() and l.collision_layer == 1)
	check(closed.size() == leaves.size(), "все входные створки закрыты и твёрдые")
	var l: SchoolDoorLeaf = leaves[0]
	var centre := l.global_position
	var out := l.closed_xf.basis.z
	var from := centre + out * 1.5
	var to := centre - out * 1.5
	check(_blocked(from, to), "закрытая входная створка перекрывает луч")
	l.toggle(from)
	await wait_frames(90)
	check(l.is_open() and not l.is_moving() and l.angle != 0.0, "входная створка открылась")
	check(l.collision_layer == SchoolDoorLeaf.GHOST_LAYER, "распахнутая входная створка не твёрдая")
	check(not _blocked(from, to), "луч проходит через открытую входную створку")
	l.toggle(from)
	await wait_frames(90)
	check(not l.is_open() and _blocked(from, to), "закрылась и снова перекрывает проём")
	l.knock_out(-out)
	check(l.knocked, "входная створка выбивается")
	print("[entry_doors] failures=", failures)
	get_tree().quit(failures)
