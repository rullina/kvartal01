extends "res://tests/integration.gd"
## Патроны и перезарядка АК и ПМ: магазин, запас, клавиша R, автоперезарядка, щелчок без патронов, отмена при смене оружия.

func fire_once(w) -> void:
	w.trigger()
	await wait_frames(14)

func reload_done(w, limit := 900) -> bool:
	for i in limit:
		if not w.ammo.reloading(): return true
		await get_tree().physics_frame
	return false

func _ready():
	await _start_world()
	story.take_rifle()
	await wait_frames(4)
	story._choice.box.button_pressed = true
	await tap(KEY_F9)
	await wait_frames(28)
	sandbox.infinite_ammo = false
	player.reset_to(Transform3D(Basis.IDENTITY, Vector3(0, 0.2, 0)), 0.0, 0.0)
	await wait_frames(10)

	sandbox._pick("ak", sandbox.AK)
	sandbox._pick("pm", sandbox.PM)
	await wait_frames(60)
	player.select("ak")
	await wait_frames(60)
	var ak = player.current
	ak.draw_t = 1.0
	check(ak.ammo.mag == 30 and ak.ammo.reserve == 240, "АК: магазин 30, запас 240")
	player.held = true
	await wait_frames(20)
	player.held = false
	var shot: int = 30 - ak.ammo.mag
	check(shot >= 3 and shot <= 14, "АК: очередь тратит патроны (%d)" % shot)
	await tap(KEY_R)
	check(ak.ammo.reloading(), "АК: R начинает перезарядку")
	var mag_before: int = ak.ammo.mag
	ak.trigger()
	await wait_frames(10)
	check(ak.ammo.mag == mag_before, "АК: во время перезарядки не стреляет")
	check(await reload_done(ak), "АК: перезарядка заканчивается")
	check(ak.ammo.mag == 30 and ak.ammo.reserve == 240 - shot, "АК: магазин полный, запас уменьшился на %d" % shot)

	ak.ammo.mag = 0
	ak.ammo.reserve = 20
	ak.cooldown = 0.0
	ak.trigger()
	await wait_frames(4)
	check(ak.ammo.reloading(), "АК: пустой магазин сам перезаряжается")
	check(await reload_done(ak), "АК: автоперезарядка закончилась")
	check(ak.ammo.mag == 20 and ak.ammo.reserve == 0, "АК: в магазин легло, сколько было в запасе")
	ak.ammo.mag = 0
	ak.cooldown = 0.0
	ak.trigger()
	await wait_frames(20)
	check(ak.ammo.mag == 0 and not ak.ammo.reloading(), "АК: без патронов выстрела нет, перезарядки нет")
	await tap(KEY_R)
	check(not ak.ammo.reloading(), "АК: R без запаса ничего не делает")

	ak.ammo.mag = 10; ak.ammo.reserve = 50
	ak.reload()
	await wait_frames(6)
	check(ak.ammo.reloading(), "АК: перезарядка запущена")
	player.select("pm")
	check(not ak.ammo.reloading() and ak.ammo.mag == 10, "АК: смена оружия отменяет перезарядку, патроны на месте")

	await wait_frames(60)
	var pm = player.current
	pm.draw_t = 1.0
	check(pm.ammo.mag == 8 and pm.ammo.reserve == 40, "ПМ: магазин 8, запас 40")
	for i in 3:
		pm.delay = 0.0
		await fire_once(pm)
	check(pm.ammo.mag == 5, "ПМ: один патрон на нажатие (%d)" % pm.ammo.mag)
	await tap(KEY_R)
	check(pm.ammo.reloading(), "ПМ: R начинает перезарядку")
	check(await reload_done(pm), "ПМ: перезарядка заканчивается")
	check(pm.ammo.mag == 8 and pm.ammo.reserve == 37, "ПМ: магазин полный, запас 37")
	check(pm.ammo_text() == "8 / 37", "ПМ: надпись для HUD")
	print("[ammo] failures=", failures)
	get_tree().quit(failures)
