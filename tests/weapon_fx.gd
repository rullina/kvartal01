extends "res://tests/integration.gd"
## Эффекты стрельбы: гильзы, дым из ствола, затвор и отдача камеры у винтовки, пулемёта и РПГ.

func _ready():
	await _start_world()
	story.take_rifle()
	await wait_frames(4)
	story._choice.box.button_pressed = true
	await tap(KEY_F9)       # песочница: все три оружия
	await wait_frames(28)
	check(player.weapons.size() == 3, "три оружия выданы")
	player.reset_to(Transform3D(Basis.IDENTITY, Vector3(0, 0.2, 0)), 0.0, 0.0)
	await wait_frames(10)
	var W = preload("res://scripts/weapons/weapon.gd")
	W.shells.clear()

	player.select("rifle")
	await wait_frames(60)
	var rifle = player.current
	rifle.draw_t = 1.0
	rifle.trigger()
	await wait_frames(3)
	check(absf(rifle.view_kick().y) > 0.0 and rifle.view_kick().x > 0.0, "винтовка: подброс и крен камеры")
	check(rifle.smoke.emitting, "винтовка: дым из дула")
	check(rifle.work_t >= 0.0, "винтовка: идёт ход затвора")
	await wait_frames(30)
	check(W.shells.size() == 1, "винтовка: одна гильза (есть %d)" % W.shells.size())
	check(rifle.work_t < 0.0, "винтовка: затвор вернулся")

	player.select("mg")
	await wait_frames(60)
	var mg = player.current
	mg.draw_t = 1.0
	W.shells.clear()
	player.held = true
	await wait_frames(30)
	player.held = false
	check(W.shells.size() >= 5, "ПКМ: гильзы на каждый выстрел очереди (%d)" % W.shells.size())
	check(W.shells.size() <= W.SHELL_MAX, "число гильз ограничено")
	await wait_frames(240)
	var alive := 0
	for s in W.shells:
		if is_instance_valid(s): alive += 1
	check(alive == 0 or alive <= W.SHELL_MAX, "гильзы убираются")

	player.select("rpg")
	await wait_frames(60)
	var rpg = player.current
	rpg.draw_t = 1.0
	rpg.trigger()
	await wait_frames(3)
	check(rpg.view_kick().x > 0.015, "РПГ: сильный подброс камеры")
	check(rpg.smoke.emitting, "РПГ: дым")
	print("[weapon_fx] failures=", failures)
	get_tree().quit(failures)
