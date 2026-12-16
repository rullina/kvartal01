extends Area3D
## Хитбокс вертолёта (слой 3). Ballistics вызывает bullet_hit, передаём вертолёту с зоной.

var heli: Node
var zone := "body"

func bullet_hit(info: Dictionary) -> bool:
	info["zone"] = zone
	return heli.on_bullet(info) if heli else false
