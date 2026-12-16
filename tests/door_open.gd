extends Node3D
## Двери школы: открываются на петлях от того, кто открыл, и закрываются обратно; закрывающаяся дверь не двигается, пока игрок в проёме.

var failures := 0

## Идущий для проверки автооткрывания: те же поля, что читает DoorUse у актёра.
class Walker extends Node3D:
	var alive := true
	var state := "move"
	var frozen := false
	func _ready() -> void: add_to_group("actor")

func _check(ok: bool, label: String) -> void:
	print("[door_open] ", "OK " if ok else "FAIL ", label)
	if not ok: failures += 1

func _blocked(from: Vector3, to: Vector3) -> bool:
	var q := PhysicsRayQueryParameters3D.create(from, to, 1)
	return not get_world_3d().direct_space_state.intersect_ray(q).is_empty()

func _frames(n: int) -> void:
	for i in n: await get_tree().physics_frame

func _ready() -> void:
	var leaf := SchoolDoorLeaf.make(Vector3(0, 0, 0), Basis.IDENTITY, 1.0, 2.15)
	add_child(leaf)
	await _frames(3)
	var a := Vector3(0.0, 1.0, 2.0)
	var b := Vector3(0.0, 1.0, -2.0)
	_check(_blocked(a, b), "закрытая дверь перекрывает проём")
	_check(not leaf.is_open(), "сначала закрыта")
	leaf.toggle(a)                       # открывает тот, кто стоит на стороне +Z
	await _frames(120)
	_check(leaf.is_open() and not leaf.is_moving(), "дверь открылась и остановилась")
	_check(leaf.angle > 1.5, "угол открытия около 105°, а не %.2f" % leaf.angle)
	_check(not _blocked(a, b), "луч проходит через открытый проём")
	_check(leaf.collision_layer == SchoolDoorLeaf.GHOST_LAYER, "распахнутая створка не твёрдая (ИИ не застревает)")
	var q := PhysicsRayQueryParameters3D.create(Vector3(-0.3, 1.0, -0.46), Vector3(-0.7, 1.0, -0.46), 1 | SchoolDoorLeaf.GHOST_LAYER)
	_check(get_world_3d().direct_space_state.intersect_ray(q).get("collider") == leaf, "луч «F» находит распахнутую створку")
	_check(leaf.global_position.z < -0.3, "створка ушла от открывшего (z=%.2f)" % leaf.global_position.z)
	# игрок в полосе двери: закрытие ждёт
	var pl := Node3D.new(); pl.add_to_group("player"); add_child(pl)
	pl.global_position = Vector3(0.5, 0, 0)
	leaf.toggle(a)
	await _frames(120)
	_check(leaf.is_open() or leaf.is_moving(), "дверь не закрывается на игроке")
	pl.global_position = Vector3(0, 0, 5)
	await _frames(150)
	_check(not leaf.is_open() and not leaf.is_moving(), "дверь закрылась, когда проём свободен")
	_check(_blocked(a, b) and leaf.collision_layer == 1, "проём снова перекрыт, створка твёрдая")
	leaf.toggle(b)                       # с другой стороны уходит в обратную
	await _frames(120)
	_check(leaf.global_position.z > 0.3, "с другой стороны дверь ушла в +Z (z=%.2f)" % leaf.global_position.z)
	# плавность: пока створка движется, угол растёт без рывков (ускорение и торможение)
	leaf.toggle(b)                       # сейчас она открыта в +Z: закрываем
	await _frames(120)
	leaf.toggle(a)
	var prev := leaf.angle; var steps: Array[float] = []
	for i in 40:
		await get_tree().physics_frame
		steps.append(absf(leaf.angle - prev)); prev = leaf.angle
	_check(steps[0] < steps[12] and steps[12] > 0.02, "разгон: первый шаг %.4f меньше шага в разгоне %.4f" % [steps[0], steps[12]])
	await _frames(120)
	leaf.toggle(a)
	await _frames(120)
	_check(not leaf.is_open() and not leaf.is_moving(), "закрылась обратно")
	# идущий сквозь закрытую дверь открывает её сам
	var w := Walker.new(); add_child(w)
	w.global_position = Vector3(0, 0, 2.4)
	await _frames(20)
	for i in 60:                                  # идёт к двери вдоль −Z со скоростью 1,45 м/с
		w.global_position.z -= 1.45 / 60.0
		await get_tree().physics_frame
		if leaf.is_open(): break
	_check(leaf.is_open(), "идущий открыл закрытую дверь (z=%.2f)" % w.global_position.z)
	_check(w.global_position.z > 0.5, "открыл заранее, не дойдя до створки")
	await _frames(120)
	_check(leaf.global_position.z < -0.3, "створка ушла от идущего")
	w.queue_free()
	leaf.toggle(a)
	await _frames(120)
	# стоящий у двери её не открывает
	var st := Walker.new(); add_child(st); st.global_position = Vector3(0, 0, 0.6)
	await _frames(40)
	_check(not leaf.is_open(), "стоящий у двери её не открывает")
	st.queue_free()
	# выбитая дверь больше не крутится
	leaf.knock_out(Vector3(0, 0, 1))
	_check(leaf.knocked, "выбитая дверь помечена")
	print("[door_open] failures=", failures)
	get_tree().quit(1 if failures else 0)
