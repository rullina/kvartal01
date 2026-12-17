extends Node3D
## Быстрая проверка обратной связи без загрузки района.
var failures := 0

func check(ok: bool, label: String) -> void:
	if not ok:
		failures += 1
		print("[check] FAIL ", label)

func frames(n: int) -> void:
	for i in n: await get_tree().process_frame

func _ready() -> void:
	Settings.shake = true
	var p := preload("res://scripts/player.gd").new()
	add_child(p)
	p.set_physics_process(false)
	var hud := preload("res://scripts/hud.gd").new()
	hud.player = p
	add_child(hud)
	await frames(2)
	var fx = hud.feedback
	check(not fx.edge.visible and not fx.heartbeat.playing, "здоровый игрок")
	p.damage(10, Vector3.FORWARD * 4)
	await frames(2)
	check(fx.arrows.visible and fx.edge.visible and fx.impacts.size() == 1, "стрелка и край")
	check(fx.screen_direction(fx.impacts[0].direction).is_equal_approx(Vector2.UP), "вперёд")
	p.yaw = PI / 2
	check(fx.screen_direction(fx.impacts[0].direction).is_equal_approx(Vector2.RIGHT), "после поворота")
	check(p.hurt_kick > 0 and p.hurt_kick <= 0.048, "краткий толчок")
	p.damage(10, Vector3.FORWARD * 6)
	p.damage(10, Vector3.BACK * 6)
	check(fx.impacts.size() == 2, "повтор одного направления")
	await frames(76)
	check(not fx.arrows.visible and not fx.edge.visible and p.hurt_kick < 0.0001, "полное затухание")
	Settings.shake = false
	p.damage(45)
	await frames(2)
	check(not fx.arrows.visible and p.hurt_kick == 0 and fx.edge.visible, "без выдуманного направления и тряски")
	check(fx.heartbeat.playing and fx.heartbeat.bus == "UI" and fx.critical > 0, "низкое здоровье")
	var before: float = fx._beat_time
	get_tree().paused = true
	await frames(20)
	check(fx._beat_time == before and fx.heartbeat.stream_paused, "звук и пульс на паузе")
	get_tree().paused = false
	p.hp = p.MAX_HP
	await frames(5)
	check(not fx.heartbeat.playing and fx.critical == 0, "прекращение пульса")
	p.apply_blast(Vector3(2, 0, 0), 1.0)
	check(fx.impacts.size() == 1 and p.hurt_kick == 0.0, "источник взрыва")
	p.damage(p.hp)
	await frames(2)
	check(not fx.heartbeat.playing and not fx.edge.visible and fx.impacts.is_empty(), "смерть убирает эффекты")
	hud.reset_feedback()
	check(not hud.downed_label.visible and hud.hurt == 0.0, "повтор убирает прежнее состояние")
	# В --fixed-fps игровое время идёт быстрее фонового аудиопотока.
	Sfx.reset_scene()
	for i in 8:
		OS.delay_msec(12)
		await get_tree().process_frame
	Settings.reset_keys()
	Settings.bind_key(KEY_B, KEY_N)
	Settings.changed.emit()
	check(hud.downed_label.text.contains(Settings.key_name(KEY_B)), "downed_label синхронизирован с клавишей B")
	Settings.reset_keys()
	Settings.colorblind = true
	Settings.changed.emit()
	check(hud._get_palette().hit.is_equal_approx(Color(0.0, 0.72, 1.0)), "hud кэширует палитру дальтонизма")
	check(fx._get_palette().damage.is_equal_approx(Color(1.0, 0.62, 0.0)), "damage кэширует палитру дальтонизма")
	Settings.colorblind = false
	Settings.changed.emit()
	if failures == 0: print("[check] OK feedback")
	print("[feedback] failures=", failures)
	get_tree().quit(failures)
