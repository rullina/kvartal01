extends RefCounted
## Пожар в школе (направление «Школа»). Файл назван так, чтобы идти последним по алфавиту:
## огонь остаётся в мире после точек, и снимки других направлений его не должны видеть.
## Точки идут одним миром подряд и запускают огонь по нарастающей. Формат — в AGENTS.md, раздел «Снимки».

func points(_g: Node) -> Array:
	return [
		{"id": "fire_203_floor", "title": "Пожар 203, 8 с: пол и мебель", "k": 0.0,
		 "pos": Vector3(-6.9, 6.0, 7.2), "look_at": Vector3(-2.4, 5.0, 9.8), "fov": 75.0,
		 "prep": func(game: Node) -> void: await _burn(game, 40, true)},
		{"id": "fire_203_ceiling", "title": "Пожар 203, 20 с: потолок", "k": 0.0,
		 "pos": Vector3(-6.9, 5.7, 7.2), "look_at": Vector3(-2.4, 7.3, 9.8), "fov": 75.0,
		 "prep": func(game: Node) -> void: await _burn(game, 60, false)},
		{"id": "fire_203_door", "title": "Пожар 203 из коридора", "k": 0.0,
		 "pos": Vector3(2.2, 5.9, 3.0), "look_at": Vector3(0.2, 5.6, 9.8), "fov": 75.0,
		 "prep": func(game: Node) -> void: await _burn(game, 5, false)},
		{"id": "fire_window_out", "title": "Пожар 203, язык из окна снаружи, вечер", "k": 0.0,
		 "pos": Vector3(-5.0, 3.0, 25.0), "look_at": Vector3(-5.5, 6.4, 13.8), "fov": 65.0,
		 "prep": func(game: Node) -> void: await _burn(game, 40, false, true)},
		# Обрушение участка пола: камера смотрит на отверстие, которое prep находит сам.
		_collapse_point(),
	]

func _collapse_point() -> Dictionary:
	var point := {"id": "fire_203_collapse", "title": "Пожар 203, 45 с: провал пола", "k": 0.0,
		"pos": Vector3(-6.9, 6.0, 7.2), "look_at": Vector3(-2.4, 4.4, 9.8), "fov": 75.0}
	point["prep"] = func(game: Node) -> void:
		await _burn(game, 80, false)
		var holes: Dictionary = game.school.fire_floor.room_holes
		for room_name: String in holes:
			if room_name.begins_with("203"):
				var rect: Rect2 = holes[room_name]
				point["look_at"] = Vector3(rect.get_center().x, 4.4, rect.get_center().y)
	return point

## Запуск пожара в 203 без взрыва, как в --fire-demo. Игровое время огня идёт шагами по 0,2 с.
static func _burn(game: Node, steps: int, start: bool, window := false) -> void:
	var school: School = game.school
	var fire := school.get_node_or_null("Fire")
	if not fire or not fire.has_method("_step"):
		return
	# Точку можно снять и отдельно (--only): тогда огонь запускается сам.
	if start or (fire.grid.burning.is_empty() and fire.grid.warm.is_empty() and school.fire_floor.holes == 0):
		var room := school.room("203")
		var center: Vector2 = room.rect.get_center()
		fire._on_blast(Vector3(center.x, room.y0 + 0.6, center.y), 0.6, 0)
	if window:
		for win in school.windows:
			if (win.room as String).begins_with("203"):
				win.glass.shatter()
				break
	fire.set_physics_process(false)
	for i in steps:
		fire._step()
		if i % 10 == 9:
			await game.get_tree().physics_frame
	fire.set_physics_process(true)

