extends RefCounted
## Точки съёмки направления «Свет»: лучи в окнах школы ночью и утром. Формат — в AGENTS.md, раздел «Снимки».

func points(g: Node) -> Array:
	var F2: float = g.school.F2
	return [
		{"id": "beams_night", "title": "Окна класса, ночь", "k": 0.0,
		 "pos": Vector3(-12.0, F2 + 0.05, 8.0), "yaw": PI, "pitch": 0.0},
		{"id": "beams_morning", "title": "Окна класса, утро", "k": 0.85,
		 "pos": Vector3(-12.0, F2 + 0.05, 8.0), "yaw": PI, "pitch": 0.0},
	]
