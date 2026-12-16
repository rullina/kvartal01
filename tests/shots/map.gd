extends RefCounted
## Точки съёмки направления «Карта»: крыша, стадион, двор. Описание формата — в AGENTS.md, раздел «Снимки».

func points(g: Node) -> Array:
	var roof: Node3D = g._mk("RoofSpawn")
	var f := -roof.global_basis.z
	return [
		{"id": "roof_night", "title": "Крыша, ночь", "k": 0.0,
		 "pos": roof.global_position + Vector3(0, 0.05, 0), "yaw": atan2(-f.x, -f.z), "pitch": -0.05},
		{"id": "stadium_night", "title": "Стадион, ночь", "k": 0.0,
		 "pos": Vector3(-2, 7.5, -8), "look_at": Vector3(-30, 0, -36)},
		{"id": "stadium_top_morning", "title": "Стадион сверху, утро", "k": 1.0,
		 "pos": Vector3(-33, 45, 2), "look_at": Vector3(-33, 0, -33)},
		{"id": "yard_morning", "title": "Двор, утро", "k": 1.0,
		 "pos": Vector3(30, 3.2, 31), "look_at": Vector3(-5, 4, 14)},
	]
