extends StaticBody3D
## Мишень «игрок» в тестовой сцене: считает попадания полиции.
var hit_cb: Callable
func bullet_hit(info: Dictionary) -> bool:
	if info.get("source", "") == "police" and hit_cb.is_valid(): hit_cb.call()
	return false
