extends PhysicalBone3D
## Кость-хитбокс: пока человек жив — кинематика на слое 2 (следует анимации),
## после смерти — часть рэгдолла на слое 5. Пуля из Ballistics вызывает bullet_hit.

var actor: Node
var zone := "torso"

func bullet_hit(info: Dictionary) -> bool:
	if actor == null: return false
	info["zone"] = zone
	return actor.on_bullet(self, info)
