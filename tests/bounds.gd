extends "res://tests/integration.gd"
## Края карты: лучи на уровне колен, груди и головы из точки спавна во все стороны.
## Ищем направления, где игрок мог бы уйти за карту (луч не встретил мировой коллизии).
## С крыши лучи выше парапета не считаются: края крыши открыты намеренно, там игрок просто спрыгнет.

func _ready():
	await _start_world()
	await wait_frames(10)
	var space := get_world_3d().direct_space_state
	var open := []
	var origins := {"spawn": _mk("PlayerSpawn").global_position}
	var minimal := 1e9
	for name in origins:
		var o: Vector3 = origins[name]
		for i in 72:
			var a := TAU * i / 72.0
			var d := Vector3(cos(a), 0, sin(a))
			for h in [0.3, 1.0, 1.7]:
				var from := Vector3(o.x, 0.0 + h, o.z) if name == "spawn" else Vector3(o.x, o.y + h, o.z)
				var hit := space.intersect_ray(PhysicsRayQueryParameters3D.create(from, from + d * 600.0, 1))
				if hit.is_empty():
					open.append("%s dir=%d° h=%.1f" % [name, i * 5, h])
	print("[bounds] open rays: ", open.size())
	for s in open.filter(func(x): return x.begins_with("spawn")).slice(0, 30): print("[bounds]   ", s)
	check(open.size() == 0, "map enclosed at ground level")
	print("[bounds] failures=", failures)
	get_tree().quit(failures)

