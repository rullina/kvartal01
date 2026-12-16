extends "res://tests/integration.gd"
## Пороги и обломки до 0,3 м проходятся автоматически (свод 5.3), выше нет.
## Игрок идёт вперёд (W) на уступ шириной во всю дорожку: считаем, прошёл ли он дальше.
## godot --headless --fixed-fps 60 --quit-after 4600 tests/step_up.tscn -- --nomouse

const BASE := Vector3(0, 80, 0)

func _floor() -> StaticBody3D:
	var f := StaticBody3D.new(); var cs := CollisionShape3D.new(); var b := BoxShape3D.new()
	b.size = Vector3(40, 1, 40); cs.shape = b; f.add_child(cs); add_child(f)
	f.global_position = BASE + Vector3(0, -0.5, 0)
	return f

func _step(h: float, depth := 2.0) -> StaticBody3D:
	var s := StaticBody3D.new(); var cs := CollisionShape3D.new(); var b := BoxShape3D.new()
	b.size = Vector3(10, h, depth); cs.shape = b; s.add_child(cs); add_child(s)
	s.global_position = BASE + Vector3(0, h * 0.5, -2.0 - depth * 0.5)
	return s

## Идёт к уступу высотой h; возвращает z и y игрока после 3 секунд.
func _walk(h: float, depth := 2.0, run := false) -> Vector2:
	var s := _step(h, depth)
	player.reset_to(Transform3D(Basis.IDENTITY, BASE + Vector3(0, 0.02, 0)), 0.0, 0.0)
	await wait_frames(20)
	key(KEY_W)
	if run: key(KEY_SHIFT)
	await wait_frames(180)
	key(KEY_W, false)
	if run: key(KEY_SHIFT, false)
	var res := Vector2(player.global_position.z - BASE.z, player.global_position.y - BASE.y)
	await wait_frames(20)
	s.queue_free()
	return res

func _ready() -> void:
	await _start_world()
	player.controls_enabled = true
	var floor_ := _floor()
	await wait_frames(10)
	var flat := await _walk(0.0)
	check(flat.x < -4.0, "ровный пол: идёт (z=%.2f)" % flat.x)
	# широкий уступ (площадка 20 м): игрок остаётся на его верху
	for h in [0.04, 0.12, 0.2, 0.28]:
		var r := await _walk(h, 20.0)
		check(r.x < -3.5 and absf(r.y - h) < 0.03, "уступ %.2f м пройден (z=%.2f, y=%.2f)" % [h, r.x, r.y])
	var rr := await _walk(0.28, 20.0, true)
	check(rr.x < -3.5 and absf(rr.y - 0.28) < 0.03, "бегом уступ 0,28 м пройден (z=%.2f, y=%.2f)" % [rr.x, rr.y])
	for h in [0.4, 0.7, 1.1]:
		var r := await _walk(h)
		check(r.x > -2.0 and r.y < 0.05, "стена %.2f м не пройдена (z=%.2f, y=%.2f)" % [h, r.x, r.y])
	# тонкий порог: игрок перешагнул и снова стоит на полу
	var low := await _walk(0.25, 0.1)
	check(low.x < -3.5 and absf(low.y) < 0.03, "тонкий порог 0,25 м: сошёл на пол (z=%.2f, y=%.2f)" % [low.x, low.y])
	# камера после подъёма возвращается на место
	await _walk(0.28, 20.0)
	check(absf(player.step_ease) < 0.001, "камера вернулась после подъёма (%.3f)" % player.step_ease)
	floor_.queue_free()
	print("[step_up] failures=", failures)
	get_tree().quit(failures)
