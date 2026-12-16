extends StaticBody3D
## Вешается на тела карты (лавки, ящики, заборы): передаёт попадания пуль в world_breaker.gd.

func bullet_hit(info: Dictionary) -> bool:
	var b: Node = get_meta("breaker", null)
	if b: b.on_bullet(self, info)
	return false
