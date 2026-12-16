extends RefCounted
## Точки съёмки направления «Школа»: коридор 2 этажа и кабинет 203. Формат — в AGENTS.md, раздел «Снимки».

func points(g: Node) -> Array:
	var F2: float = g.school.F2
	return [
		{"id": "corridor_night", "title": "Коридор 2 этажа, ночь", "k": 0.0,
		 "pos": Vector3(-20.0, F2 + 0.05, 4.0), "yaw": -PI / 2},
		{"id": "corridor_morning", "title": "Коридор 2 этажа, утро", "k": 1.0,
		 "pos": Vector3(-20.0, F2 + 0.05, 4.0), "yaw": -PI / 2},
		{"id": "room_203", "title": "Кабинет 203", "k": 0.0,
		 "pos": Vector3(-5.28, 4.43, 9.04), "yaw": 0.65, "pitch": 0.055,
		 "prep": func(game: Node) -> void: game.school.set_lights(1.0)},
		{"id": "entrance_closed", "title": "Главный вход, двери закрыты", "k": 1.0,
		 "pos": Vector3(15.0, 1.7, 18.0), "look_at": Vector3(15.0, 1.4, 13.9), "fov": 60.0,
		 "prep": func(game: Node) -> void: game.school.set_lights(1.0)},
		# последней: открывает обе створки, мир после этого не нужен
		{"id": "entrance_open", "title": "Главный вход, двери открыты", "k": 1.0,
		 "pos": Vector3(15.0, 1.7, 18.0), "look_at": Vector3(15.0, 1.4, 13.9), "fov": 60.0,
		 "prep": func(game: Node) -> void:
			for l in game.school.get("entry_leaves") if game.school.get("entry_leaves") != null else []:
				if is_instance_valid(l) and l.global_position.distance_to(Vector3(15.0, 1.95, 13.9)) < 1.5:
					l.open_now(Vector3(15.0, 1.0, 18.0))},
	]
