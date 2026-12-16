extends "res://tests/integration.gd"
## Пролом перегородки у кабинета 203: после падения обломков игрок должен пройти через проём
## (капсула, шаг вперёд 3 м) хотя бы по одной линии, а сами обломки не должны улетать за пределы здания.

func _ready():
	await _start_world()
	await tap(KEY_F10)
	await wait_frames(30)
	var spot := Vector3(-4.35, 5.25, 6.0)
	var walls := 0
	for w in school.walls:
		if w.world_aabb().has_point(spot): walls += 1
	check(walls >= 1, "wall at breach point (%d)" % walls)
	school.blast(spot, 1.6, 20.0)
	await wait_frames(420)
	var pass_count := 0
	var xs := []
	for i in 14:
		var x := -5.6 + i * 0.25
		player.reset_to(Transform3D(Basis(), Vector3(x, 4.42, 4.9)), 0.0, 0.0)
		await wait_frames(3)
		if not player.test_move(player.global_transform, Vector3(0, 0, 2.2)):
			pass_count += 1
			xs.append(snappedf(x, 0.01))
	print("[breach] clear lines ", pass_count, " of 14 at x=", xs)
	check(pass_count >= 3, "passable breach (%d lines)" % pass_count)
	var far := 0
	var stuck_big := 0
	for c in get_tree().get_nodes_in_group("school_wall_chunk"):
		if c.global_position.distance_to(spot) > 12.0: far += 1
		if c.global_position.y < 3.0: stuck_big += 1
	print("[breach] chunks=", get_tree().get_nodes_in_group("school_wall_chunk").size(), " far=", far, " fell_through=", stuck_big)
	check(far == 0 and stuck_big == 0, "chunks stay inside")
	print("[breach] failures=", failures)
	get_tree().quit(failures)
