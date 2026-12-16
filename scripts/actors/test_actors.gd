extends Node3D
## Тест потока «Люди»: плоская площадка в координатах kvartal-12, ящики-укрытия,
## свои Marker3D с теми же именами, что даст карта. Толпа 24 + беглецы 12 + ППС 4 + SWAT 4.
## Управление: ПКМ+мышь — обзор, WASD/QE — полёт (Shift быстрее), ЛКМ — выстрел из винтовки,
## 1 — паника, 2 — открыть пролом, 3 — высадить полицию, 4 — взрыв у курсора, 5 — камера на крышу.
## Автотест: -- --auto --shots=/tmp/actors  (серия скриншотов и замер времени кадра, потом выход)

const Crowd := preload("res://scripts/actors/crowd.gd")
const PoliceAI := preload("res://scripts/actors/police_ai.gd")

const ROOF := Vector3(-6.4, 15.4, -22.0)   # PlayerSpawn из kvartal-12

var map: Node3D
var crowd: Node3D
var police: Node3D
var cam: Camera3D
var fake_player: StaticBody3D
var yaw := 0.0
var pitch := 0.0
var look := false
var player_hits := 0
var auto := false
var shots_dir := ""
var perf := {"n": 0, "proc": 0.0, "phys": 0.0, "fps": 0.0, "max_actors": 0}

func _ready() -> void:
	Ballistics.clear()
	_env()
	map = Node3D.new(); map.name = "TestMap"; add_child(map)
	_ground()
	_markers()
	_covers()
	_fake_player()
	_bake_nav()
	cam = Camera3D.new(); cam.far = 600; cam.fov = 60; add_child(cam)
	_cam_to(ROOF + Vector3(0, 1.6, 0), Vector3(-15, 0.5, -38))
	var ui := CanvasLayer.new(); add_child(ui)
	var hud := Label.new(); hud.name = "Hud"; hud.position = Vector2(12, 10)
	hud.add_theme_font_size_override("font_size", 18)
	hud.add_theme_color_override("font_outline_color", Color.BLACK)
	hud.add_theme_constant_override("outline_size", 6)
	ui.add_child(hud)
	await get_tree().physics_frame
	await get_tree().physics_frame
	crowd = Crowd.new(); crowd.name = "Crowd"; add_child(crowd)
	crowd.setup(map, 24, 12)
	police = PoliceAI.new(); police.name = "Police"; add_child(police)
	police.setup(map)
	var args := OS.get_cmdline_user_args()
	auto = args.has("--auto")
	for a in args:
		if a.begins_with("--shots="): shots_dir = a.substr(8)
	if auto: _autotest()
	elif args.has("--perf"): _perftest()

# ------------------------------------------------------------- мир-заглушка

func _env() -> void:
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.2, 0.26, 0.38)
	sky_mat.sky_horizon_color = Color(0.55, 0.5, 0.48)
	sky_mat.ground_horizon_color = Color(0.3, 0.3, 0.3)
	var sky := Sky.new(); sky.sky_material = sky_mat
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY; env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY; env.ambient_light_energy = 1.0
	env.tonemap_mode = Environment.TONE_MAPPER_AGX; env.tonemap_exposure = 1.2
	env.fog_enabled = true; env.fog_density = 0.002; env.fog_light_color = Color(0.5, 0.5, 0.55)
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sun := DirectionalLight3D.new()
	sun.light_color = Color(1.0, 0.92, 0.82); sun.light_energy = 1.4
	sun.shadow_enabled = true; sun.directional_shadow_max_distance = 120
	sun.rotation_degrees = Vector3(-38, -35, 0)
	add_child(sun)

func _mat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new(); m.albedo_color = c; m.roughness = 0.9; return m

func _box(size: Vector3, pos: Vector3, m: Material, parent: Node = null) -> StaticBody3D:
	var b := StaticBody3D.new()
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size; mi.mesh = bm
	mi.material_override = m; b.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = size; cs.shape = sh; b.add_child(cs)
	(parent if parent else map).add_child(b); b.global_position = pos
	return b

func _ground() -> void:
	_box(Vector3(220, 1, 220), Vector3(-10, -0.5, -40), _mat(Color(0.33, 0.35, 0.3)))
	# дом (из него задняя дверь), крыша с «игроком»
	_box(Vector3(40, 15.4, 12), Vector3(-6, 7.7, -5), _mat(Color(0.55, 0.5, 0.45)))
	# забор с проломом у Breach
	var fence := _mat(Color(0.3, 0.32, 0.34))
	_box(Vector3(60, 2.2, 0.2), Vector3(-58.6, 1.1, -57.4), fence)
	_box(Vector3(60, 2.2, 0.2), Vector3(8.2, 1.1, -57.4), fence)

func _marker(n: String, p: Vector3) -> Marker3D:
	var m := Marker3D.new(); m.name = n; map.add_child(m); m.global_position = p; return m

func _markers() -> void:
	_marker("PlayerSpawn", ROOF)
	_marker("CrowdCenter", Vector3(-16, 0, -36))
	_marker("Breach", Vector3(-25.2, 0, -57.4))
	_marker("BackDoor", Vector3(-23, 0, -11.6))
	_marker("PoliceEntry", Vector3(40, 0, -30))
	for i in 4: _marker("PoliceStop%d" % (i + 1), Vector3(18 + i * 2.5, 0, -28 - i * 1.5))
	_marker("SwatEntry", Vector3(40, 0, -48))
	for i in 4: _marker("SwatStop%d" % (i + 1), Vector3(20 + i * 2.5, 0, -46 + i * 1.2))

func _covers() -> void:
	var m := _mat(Color(0.42, 0.36, 0.28))
	var spots := [Vector3(10, 0, -26), Vector3(4, 0, -31), Vector3(12, 0, -36), Vector3(2, 0, -42),
		Vector3(9, 0, -46), Vector3(-3, 0, -36), Vector3(16, 0, -41), Vector3(-6, 0, -45),
		Vector3(6, 0, -52), Vector3(-10, 0, -50), Vector3(18, 0, -31), Vector3(0, 0, -25)]
	for p in spots:
		var b := _box(Vector3(1.6, 1.15, 1.2), p + Vector3(0, 0.575, 0), m)
		b.add_to_group("cover"); b.set_meta("cover_radius", 0.9)

func _fake_player() -> void:
	# aim_point: у фейкового игрока — грудь на высоте 1.3 м
	# Ballistics пропускает узел группы "player" — сам игрок без формы, мишень-туловище отдельно.
	fake_player = StaticBody3D.new(); fake_player.name = "FakePlayer"
	fake_player.add_to_group("player")
	add_child(fake_player); fake_player.global_position = ROOF
	var head := Node3D.new(); head.name = "Head"; head.position.y = 1.59
	fake_player.add_child(head)
	fake_player.set_meta("head", head)
	var torso := _box(Vector3(0.5, 1.7, 0.35), ROOF + Vector3(0, 0.85, 0), _mat(Color(0.8, 0.3, 0.2)), self)
	torso.set_script(load("res://scripts/actors/test_target.gd"))
	torso.hit_cb = func(): player_hits += 1

func _bake_nav() -> void:
	var region := NavigationRegion3D.new(); region.name = "Nav"
	var nm := NavigationMesh.new()
	nm.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nm.geometry_source_geometry_mode = NavigationMesh.SOURCE_GEOMETRY_ROOT_NODE_CHILDREN
	nm.agent_radius = 0.5; nm.agent_height = 1.75; nm.cell_size = 0.25; nm.cell_height = 0.25
	nm.agent_max_climb = 0.25
	region.navigation_mesh = nm
	add_child(region)
	remove_child(map); region.add_child(map)
	region.bake_navigation_mesh(false)

# ------------------------------------------------------------- управление

func _cam_to(p: Vector3, look_at_p: Vector3) -> void:
	cam.global_position = p
	cam.look_at(look_at_p)
	yaw = cam.rotation.y; pitch = cam.rotation.x

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventMouseButton:
		if e.button_index == MOUSE_BUTTON_RIGHT: look = e.pressed
		elif e.button_index == MOUSE_BUTTON_LEFT and e.pressed: _rifle_shot(cam.project_ray_origin(e.position), cam.project_ray_normal(e.position))
	elif e is InputEventMouseMotion and look:
		yaw -= e.relative.x * 0.004; pitch = clamp(pitch - e.relative.y * 0.004, -1.5, 1.5)
		cam.rotation = Vector3(pitch, yaw, 0)
	elif e is InputEventKey and e.pressed and not e.echo:
		match e.physical_keycode:
			KEY_1: crowd.start_panic(ROOF)
			KEY_2: crowd.open_breach()
			KEY_3: _deploy()
			KEY_4: _blast_at_cursor()
			KEY_5: _cam_to(ROOF + Vector3(0, 1.6, 0), Vector3(-15, 0.5, -38))
			KEY_B: get_tree().reload_current_scene()

func _process(dt: float) -> void:
	var v := Vector3(
		float(Input.is_physical_key_pressed(KEY_D)) - float(Input.is_physical_key_pressed(KEY_A)),
		float(Input.is_physical_key_pressed(KEY_E)) - float(Input.is_physical_key_pressed(KEY_Q)),
		float(Input.is_physical_key_pressed(KEY_S)) - float(Input.is_physical_key_pressed(KEY_W)))
	if v.length() > 0:
		cam.global_position += cam.global_basis * v * dt * (24.0 if Input.is_physical_key_pressed(KEY_SHIFT) else 8.0)
	var alive := 0; var down := 0
	for a in get_tree().get_nodes_in_group("actor"):
		if a.alive: alive += 1
		else: down += 1
	perf.max_actors = max(perf.max_actors, alive + down)
	perf.n += 1
	perf.proc += Performance.get_monitor(Performance.TIME_PROCESS)
	perf.phys += Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS)
	var hud := get_node_or_null("CanvasLayer/Hud") as Label
	if hud == null: hud = find_child("Hud", true, false) as Label
	if hud:
		hud.text = "FPS %d   людей: %d живых, %d лежат   попаданий в «игрока»: %d\n1 паника  2 пролом  3 полиция  4 взрыв  ЛКМ выстрел  ПКМ обзор  WASD полёт" % [
			Engine.get_frames_per_second(), alive, down, player_hits]

func _rifle_shot(from: Vector3, dir: Vector3) -> void:
	Ballistics.fire(from, dir * 245.0, 3.8, 0.04, 100.0, "rifle", true)
	Sfx.play("report", -6.0)

func _deploy() -> void:
	police.start_wave(1)
	police.start_wave(2)

func _blast_at_cursor() -> void:
	var mp := get_viewport().get_mouse_position()
	var q := PhysicsRayQueryParameters3D.create(cam.project_ray_origin(mp), cam.project_ray_origin(mp) + cam.project_ray_normal(mp) * 300.0, 1)
	var r := get_world_3d().direct_space_state.intersect_ray(q)
	if r: _blast(r.position)

func _blast(p: Vector3) -> void:
	Sfx.play_at("boom", p, 0.0)
	for a in get_tree().get_nodes_in_group("actor"):
		if a.has_method("apply_blast"): a.apply_blast(p, 1.0)

# ------------------------------------------------------------- автотест

func _shoot_actor(a: Node, zone_y := 1.25) -> void:
	var from := ROOF + Vector3(0, 1.59, 0)
	var to: Vector3 = a.global_position + Vector3(0, zone_y, 0) + Vector3(a.velocity.x, 0, a.velocity.z) * 0.1
	_rifle_shot(from, (to - from).normalized())

func _wait(t: float) -> void:
	await get_tree().create_timer(t, false).timeout

func _snap(n: String) -> void:
	if shots_dir == "": return
	await RenderingServer.frame_post_draw
	var p := "%s/%s.png" % [shots_dir, n]
	get_viewport().get_texture().get_image().save_png(p)
	print("[shot] ", p)

func _autotest() -> void:
	DirAccess.make_dir_recursive_absolute(shots_dir)
	_cam_to(Vector3(-9, 2.2, -27), Vector3(-16, 1.0, -36))
	await _wait(1.5)
	await _snap("01_crowd")
	_cam_to(ROOF + Vector3(0.5, 1.7, -1.0), Vector3(-16, 0.5, -38))
	var civ := get_tree().get_nodes_in_group("civilian")
	for i in 3:
		_shoot_actor(civ[i * 5])
		await _wait(0.25)
	await _wait(1.2)
	await _snap("02_panic_roof")
	_cam_to(Vector3(-4, 3.0, -30), Vector3(-18, 0.5, -42))
	await _wait(1.5)
	await _snap("03_panic_ground")
	crowd.open_breach()
	_deploy()
	await _wait(3.0)
	_cam_to(Vector3(-22, 2.5, -48), Vector3(-25, 1.0, -58))
	await _wait(0.5)
	await _snap("04_breach")
	await _wait(5.0)
	var pp := get_tree().get_nodes_in_group("police")
	if pp.size() > 1:
		var o: Node3D = pp[1]
		_cam_to(o.global_position + Vector3(-2.2, 1.7, -1.4), o.global_position + Vector3(0, 1.1, 0))
		await _wait(0.4)
		await _snap("045_pps_close")
	_cam_to(Vector3(4, 2.4, -20), Vector3(14, 0.8, -40))
	await _wait(2.0)
	await _snap("05_police_cover")
	# по SWAT: попадание -> падает и встаёт
	var swat := get_tree().get_nodes_in_group("swat")
	if swat.size() > 0:
		var s: Node = swat[0]
		_cam_to(s.global_position + Vector3(3.0, 1.6, 3.5), s.global_position + Vector3(0, 0.8, 0))
		_shoot_actor(s, 1.3)
		await _wait(0.6)
		await _snap("06_swat_knocked")
		await _wait(2.2)
		await _snap("07_swat_rising")
		await _wait(1.0)
		await _snap("08_swat_up")
	var pol := get_tree().get_nodes_in_group("police")
	for p in pol:
		_shoot_actor(p, 1.2)
	await _wait(0.2)
	_blast(Vector3(14, 0.5, -38))
	await _wait(2.5)
	_cam_to(Vector3(4, 4.0, -26), Vector3(12, 0.3, -40))
	await _wait(0.3)
	await _snap("09_bodies")
	# замер: 4 с обычной работы
	perf = {"n": 0, "proc": 0.0, "phys": 0.0, "fps": 0.0, "max_actors": 0}
	_cam_to(ROOF + Vector3(0.5, 1.7, -1.0), Vector3(-16, 0.5, -38))
	var t0 := Time.get_ticks_usec(); var f0 := Engine.get_process_frames()
	await _wait(4.0)
	var frames := Engine.get_process_frames() - f0
	var wall := (Time.get_ticks_usec() - t0) / 1e6
	await _snap("10_overview")
	print("[perf] actors=%d frames=%d wall=%.1fs fps=%.1f  process=%.2fms physics=%.2fms (среднее на кадр, CPU)  player_hits=%d" % [
		perf.max_actors, frames, wall, frames / wall, perf.proc / max(1, perf.n) * 1000.0, perf.phys / max(1, perf.n) * 1000.0, player_hits])
	get_tree().quit()

func _perftest() -> void:
	# Нагрузочный замер без рендера: --headless ... -- --perf
	for i in 16:
		var a: Node = load("res://scenes/actors/actor.tscn").instantiate()
		a.configure("civilian"); crowd.add_child(a)
		a.global_position = Vector3(-16 + randf_range(-12, 12), 0.05, -36 + randf_range(-8, 8))
		crowd._track(a)
	crowd.start_panic(ROOF)
	_deploy()
	await _wait(3.0)
	var n := get_tree().get_nodes_in_group("actor").size()
	var t0 := Time.get_ticks_usec(); var f0 := Engine.get_physics_frames()
	var proc := 0.0; var phys := 0.0; var k := 0
	while Time.get_ticks_usec() - t0 < 6000000:
		await get_tree().process_frame
		proc += Performance.get_monitor(Performance.TIME_PROCESS)
		phys += Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS)
		k += 1
	print("[perf] actors=%d frames=%d fps=%.0f process=%.2fms physics=%.2fms" % [n, k, k / 6.0, proc / k * 1000.0, phys / k * 1000.0])
	get_tree().quit()
