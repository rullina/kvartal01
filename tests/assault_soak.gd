extends "res://tests/integration.gd"
## Один сценарий и для исходной обороны, и для штурма. Не подменяет проверку баланса.
## Без рендера: godot --headless --fixed-fps 60 tests/assault_soak.tscn -- --nomouse --quality=1
## С рендером: godot --disable-vsync --audio-driver Dummy --resolution 960x540 tests/assault_soak.tscn -- --nomouse --quality=1 --wall

var battle: SchoolDefense
var sim := 0.0
var since_wave := 0.0
var next_clear := 0.0
var wave_count := 0
var battles := 0
var shots := {"police": 0, "yarik": 0}
var frames_ms := PackedFloat64Array()
var draws := 0
var primitives := 0
var peak := 0
var last_usec := 0
var start_usec := 0
var duration := 300.0
var wall := false

func _ready() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg == "--wall": wall = true
		if arg.begins_with("--seconds="): duration = float(arg.get_slice("=", 1))
	if wall: Engine.max_physics_steps_per_frame = 60
	await _start_world()
	story.rifle_item.hide()
	story._set_phase("school")
	district.sky.freeze = true
	district.sky.set_time(0.11)
	player.give_weapon("ak", preload("res://scripts/weapons/ak.gd").new())
	player.invulnerable = true
	yarik_combat.gun._rng.seed = 872
	Ballistics.discharged.connect(func(_p, source):
		if shots.has(source): shots[source] += 1)
	print("[soak] adapter=", RenderingServer.get_video_adapter_name(), " display=", DisplayServer.get_name(),
		" size=", get_viewport().size, " quality=", quality.level, " wall=", wall)
	_begin()
	await wait_frames(30)
	start_usec = Time.get_ticks_usec()
	last_usec = start_usec
	get_tree().process_frame.connect(_measure)
	var report := 30.0
	while sim < duration or (wall and _elapsed() < duration):
		await get_tree().physics_frame
		var dt := get_physics_process_delta_time()
		sim += dt
		since_wave += dt
		if not battle.active:
			battle.stop()
			battle.queue_free()
			_begin()
		# Дадим каждой волне повоевать. Затем тест снимает по одному бойцу,
		# чтобы не измерять пять минут ожидания единственного застрявшего NPC.
		if sim >= next_clear and since_wave >= 35.0:
			next_clear = sim + 1.5
			for unit in get_tree().get_nodes_in_group("swat"):
				if unit.alive:
					unit.apply_fire(1000.0)
					break
		if sim >= report:
			print("[soak] t=%.1f wall=%.1f waves=%d shots=%s nodes=%d" % [
				sim, _elapsed(), wave_count, str(shots), get_tree().get_node_count()])
			report += 30.0
	get_tree().process_frame.disconnect(_measure)
	var seconds := _elapsed()
	var n := frames_ms.size()
	frames_ms.sort()
	check(n > 0 and frames_ms[0] > 0, "timed frames")
	check(player.global_position.is_finite() and player.position.y > 3.5, "player on second floor")
	if duration >= 300.0:
		check(wave_count >= 6 and shots.police > 0, "multiple waves with incoming fire")
		check(shots.yarik > 0, "Yarik participated")
	var rate := "updates_s" if DisplayServer.get_name() == "headless" else "fps"
	print("[soak] sim=%.2f wall=%.2f frames=%d %s=%.3f median_ms=%.2f p95_ms=%.2f p99_ms=%.2f worst_ms=%.2f draws=%.0f primitives=%.0f peak_nodes=%d battles=%d waves=%d shots=%s failures=%d" % [
		sim, seconds, n, rate, n / seconds, _percentile(0.5), _percentile(0.95), _percentile(0.99), _percentile(1.0),
		float(draws) / max(1, n), float(primitives) / max(1, n), peak, battles, wave_count, str(shots), failures])
	battle.stop()
	await wait_frames(2)
	get_tree().quit(failures)

func _elapsed() -> float:
	return (Time.get_ticks_usec() - start_usec) / 1000000.0

func _percentile(fraction: float) -> float:
	return frames_ms[ceili(fraction * frames_ms.size()) - 1] if not frames_ms.is_empty() else 0.0

func _measure() -> void:
	var now := Time.get_ticks_usec()
	frames_ms.append((now - last_usec) / 1000.0)
	last_usec = now
	draws += int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
	primitives += int(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
	peak = maxi(peak, get_tree().get_node_count())

func _begin() -> void:
	battles += 1
	since_wave = 0.0
	player.reset_to(Transform3D(Basis(), SchoolDefense.PLAYER_SPOT), 0.0, -0.03)
	yarik.global_position = SchoolDefense.YARIK_SPOT
	yarik.visible = true
	yarik.look_target = null
	battle = SchoolDefense.new()
	add_child(battle)
	battle.wave_started.connect(func(_wave):
		wave_count += 1
		since_wave = 0.0)
	battle.begin(self)
