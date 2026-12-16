extends RefCounted
## Точки съёмки направления «Техника». Точки, которые меняют мир (вертолёт остаётся в кадре и дальше),
## ставь в конец файла: файлы идут по алфавиту, мир один на весь прогон. Формат — в AGENTS.md, раздел «Снимки».

func points(_g: Node) -> Array:
	return [
		{"id": "yard_heli", "title": "Двор с вертолётом, ночь", "k": 0.0,
		 "pos": Vector3(30, 3.2, 31), "look_at": Vector3(-5, 9, 14), "settle": 60,
		 "prep": func(game: Node) -> void:
			var h = game.link.spawn("police")
			h.invulnerable = true
			h.weapons_free = false
			h.global_position = Vector3(-5, 12, 14)
			h.vel = Vector3.ZERO   # approach() разогнал вертолёт, а он должен висеть на месте
			h.hover_at(Vector3(-5, 12, 14))},
	]
