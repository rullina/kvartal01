extends "res://tests/integration.gd"
## Шаги игрока по покрытиям (свод 9.4): трава, металл и вода звучат иначе, школа и асфальт остаются на boot0/1.
## godot --headless --fixed-fps 60 --quit-after 3000 tests/footsteps.tscn -- --nomouse

const Footsteps := preload("res://scripts/sound/footsteps.gd")
const BASE := Vector3(0, 90, 0)

func _plate(kind: String, how: String) -> StaticBody3D:
	var f := StaticBody3D.new(); var cs := CollisionShape3D.new(); var b := BoxShape3D.new()
	b.size = Vector3(30, 1, 30); cs.shape = b; f.add_child(cs); add_child(f)
	f.global_position = BASE + Vector3(0, -0.5, 0)
	if how == "meta": f.set_meta("surface", kind)
	elif how == "group": f.add_to_group("surface_" + kind)
	else: f.name = kind
	return f

## Сколько шагов каждого сэмпла сыграно за секунды ходьбы по плите.
func _walk_clips(plate: StaticBody3D, frames: int) -> Dictionary:
	player.reset_to(Transform3D(Basis.IDENTITY, BASE + Vector3(0, 0.02, 0)), 0.0, 0.0)
	await wait_frames(20)
	var heard := {}
	var watch := func(n: Node):
		if n is AudioStreamPlayer:
			for k in Sfx.streams:
				if str(k).begins_with("step_") or str(k).begins_with("boot"):
					if Sfx.streams[k] == (n as AudioStreamPlayer).stream: heard[k] = heard.get(k, 0) + 1
	Sfx.child_entered_tree.connect(watch)
	key(KEY_W)
	await wait_frames(frames)
	key(KEY_W, false)
	Sfx.child_entered_tree.disconnect(watch)
	return heard

func _ready() -> void:
	await _start_world()
	player.controls_enabled = true
	# сэмплы есть и не тихие
	for kind in Footsteps.VARIANTS:
		for i in Footsteps.VARIANTS[kind]:
			var s = Sfx.streams.get("step_%s%d" % [kind, i])
			check(s != null and s.get_length() > 0.2, "загружен step_%s%d" % [kind, i])
	# соответствие типов поверхности
	check(Footsteps.kind_of("grass") == "grass" and Footsteps.kind_of("leaves") == "grass", "трава и листва")
	check(Footsteps.kind_of("metal") == "metal" and Footsteps.kind_of("roof") == "metal", "металл и крыша")
	check(Footsteps.kind_of("water") == "water", "вода")
	check(Footsteps.kind_of("wood") == "wood" and Footsteps.kind_of("parquet") == "wood", "дерево и паркет")
	check(Footsteps.kind_of("glass") == "glass" and Footsteps.kind_of("shards") == "glass", "стекло и осколки")
	check(Footsteps.kind_of("gravel") == "gravel" and Footsteps.kind_of("dirt") == "gravel", "гравий и земля")
	check(Footsteps.kind_of("asphalt") == "tile" and Footsteps.kind_of("") == "tile", "асфальт на записях boot")
	# два одинаковых подряд не выдаём
	var same := 0; var prev := ""
	for i in 200:
		var c := Footsteps.clip("grass")
		if c == prev: same += 1
		prev = c
		check(Sfx.streams.has(c), "клип %s существует" % c) if i < 4 else null
	check(same == 0, "подряд одинаковых шагов: %d" % same)
	check(Sfx.streams.has(Footsteps.clip("tile")), "запасной boot существует")
	# громкость: бег громче ходьбы, присед и лёжа тише
	check(Footsteps.volume_db(true, 0, 0) > Footsteps.volume_db(false, 0, 0), "бег громче ходьбы")
	check(Footsteps.volume_db(false, 1, 0) < Footsteps.volume_db(false, 0, 0), "присед тише")
	check(Footsteps.volume_db(false, 0, 1) < Footsteps.volume_db(false, 1, 0), "лёжа тише приседа")
	# покрытие под ногами и реальные шаги
	for case in [["metal", "meta", "metal"], ["grass", "group", "grass"], ["water", "meta", "water"], ["wood", "meta", "wood"], ["glass", "group", "glass"], ["gravel", "meta", "gravel"], ["asphalt", "meta", "tile"]]:
		var plate := _plate(case[0], case[1])
		await wait_frames(6)
		player.reset_to(Transform3D(Basis.IDENTITY, BASE + Vector3(0, 0.02, 0)), 0.0, 0.0)
		await wait_frames(10)
		check(Footsteps.ground(player) == case[2], "под ногами %s → %s" % [case[0], Footsteps.ground(player)])
		var heard := await _walk_clips(plate, 240)
		var want: String = "step_" + case[2] if case[2] != "tile" else "boot"
		var total := 0; var right := 0
		for k in heard:
			total += heard[k]
			if str(k).begins_with(want): right += heard[k]
		check(total >= 3 and right == total, "ходьба по %s: шагов %d, свои %d" % [case[0], total, right])
		plate.queue_free()
		await wait_frames(4)
	# школа: пол 203 озвучен записями, а не травой или металлом
	player.reset_to(Transform3D(Basis.IDENTITY, Vector3(-5.28, 4.45, 9.04)), 0.0, 0.0)
	await wait_frames(30)
	check(Footsteps.ground(player) == "tile", "пол школы: %s" % Footsteps.ground(player))
	print("[footsteps] failures=", failures)
	get_tree().quit(failures)
