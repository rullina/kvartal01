extends StaticBody3D
## Коллизия стены школы: пули (пулемёт, вертолёт) понемногу выбивают ячейки.

func bullet_hit(info: Dictionary) -> bool:
	var w: SchoolWall = get_meta("school_wall")
	if w: w.bullet(info)
	return false   # дырку-декаль и искры рисует Ballistics
