extends "res://tests/integration.gd"
## Тело игрока: ноги и тень. Анимации по движению, присед, лёжа, скрытие в люке.

func _ready():
	await _start_world()
	story.take_rifle()
	await wait_frames(4)
	story._choice.box.button_pressed = true
	await tap(KEY_F9)
	await wait_frames(28)
	var body = player.get_node_or_null("Body")
	check(body != null and body.view != null and body.shade != null, "у игрока есть тело")
	if body == null or body.view == null:
		get_tree().quit(1); return
	# тень отбрасывает только полный экземпляр, видимый без верха не отбрасывает
	var casts_view := false
	var casts_shade := false
	for mi in body.view.skel.find_children("*", "MeshInstance3D", true, false):
		if (mi as MeshInstance3D).cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF: casts_view = true
	for mi in body.shade.skel.find_children("*", "MeshInstance3D", true, false):
		if (mi as MeshInstance3D).cast_shadow == GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY: casts_shade = true
	check(not casts_view and casts_shade, "тень даёт отдельный экземпляр")
	# выбор клипа
	check(body.pick(Vector3.ZERO, 0, 0, true)[0] == "idle", "стоит: idle")
	check(body.pick(Vector3(0, 0, -1.4), 0, 0, true)[0] == "walk_forward", "шаг вперёд")
	check(body.pick(Vector3(2.0, 0, 0), 0, 0, true)[0] == "walk_right", "шаг вправо")
	check(body.pick(Vector3(0, 0, 1.4), 0, 0, true)[0] == "walk_backward", "шаг назад")
	check(body.pick(Vector3(0, 0, -3.5), 0, 0, true)[0] == "run_forward", "бег вперёд")
	check(body.pick(Vector3(0, 0, -6.0), 0, 0, true)[0] == "sprint", "спринт")
	check(body.pick(Vector3(0, 0, -2.0), 1, 0, true)[0] == "crouch_walk", "присед идёт")
	check(body.pick(Vector3.ZERO, 1, 0, true)[0] == "crouch_idle", "присед стоит")
	# в игре: держим W, анимация переключается на движение
	player.reset_to(Transform3D(Basis.IDENTITY, Vector3(0, 0.2, 0)), 0.0, 0.0)
	await wait_frames(30)
	check(body._cur == "idle", "после остановки idle (%s)" % body._cur)
	key(KEY_W)
	await wait_frames(45)
	check(body._cur.begins_with("walk_") or body._cur.begins_with("run_") or body._cur == "sprint", "идём: клип движения (%s)" % body._cur)
	key(KEY_W, false)
	await wait_frames(60)
	# лёжа тело не в кадре, но тень лежит
	player.set_prone(true)
	await wait_frames(120)
	check(not body.view.model.get_parent().visible, "лёжа видимые ноги скрыты")
	check(absf(body.shade.model.get_parent().rotation.x) > 1.2, "лёжа тень лежит")
	player.set_prone(false)
	await wait_frames(120)
	check(body.view.model.get_parent().visible, "встал: ноги снова видны")
	player.inspecting = true
	await wait_frames(3)
	check(not body.visible, "в осмотре (люк, лестница) тело скрыто")
	player.inspecting = false
	print("[body] failures=", failures)
	get_tree().quit(failures)
