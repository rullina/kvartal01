extends Node3D
## Этап 1: стрельбище на крыше. Ночная сцена из этапа 0 + бортик крыши,
## винтовка на крыше (E — взять), мишени во дворе и на крышах соседних домов.

const PlayerScript := preload("res://scripts/player.gd")
const HudScript := preload("res://scripts/hud.gd")
const TargetScript := preload("res://scripts/target.gd")
const RifleScript := preload("res://scripts/weapons/rifle.gd")
const MgScript := preload("res://scripts/weapons/mg.gd")
const YarikScript := preload("res://scripts/story/yarik.gd")
const StoryScript := preload("res://scripts/story/story.gd")
const WorldLink := preload("res://scripts/story/world_link.gd")

const ROOF_Y := 15.4
const SPAWN := Vector3(-6.4, ROOF_Y, -22.0)

var player: CharacterBody3D
var hud: Control
var yarik: Node3D
var story: Node
var map: Node3D
var nav: NavigationRegion3D
var link: Node
var ui: CanvasLayer
var targets: Array[Node3D] = []

func _ready() -> void:
	Ballistics.clear()
	_env()
	nav = NavigationRegion3D.new(); nav.name = "Nav"; add_child(nav)
	map = Node3D.new(); map.name = "Map"; nav.add_child(map)
	_world()
	_markers()
	_bake_nav()
	player = PlayerScript.new()
	add_child(player)
	player.reset_to(Transform3D(Basis(), SPAWN), 0.9, -0.25)
	ui = CanvasLayer.new(); add_child(ui)
	hud = HudScript.new(); hud.player = player; hud.add_to_group("hud"); ui.add_child(hud)
	_targets()
	await get_tree().physics_frame
	await get_tree().physics_frame
	link = WorldLink.new(); link.name = "WorldLink"; add_child(link)
	link.setup(map, 24, 12)
	yarik = YarikScript.new(); add_child(yarik)
	story = StoryScript.new(); add_child(story)
	story.setup(player, hud, yarik, ui, {
		"RiflePickup": SPAWN + Vector3(1.8, 0, 1.4),
		"YarikStart": SPAWN + Vector3(2.6, 0, 2.2),
		"YarikDrop": SPAWN + Vector3(3.5, 0, -4.0),
		"YarikPerch": SPAWN + Vector3(5.5, 0, -3.5),
		"CrateDrop": SPAWN + Vector3(2.0, 0, -1.5),
		"PoliceCutCamera": Vector3(-60, 0, -70),
	})
	Sfx.play("rain", -6.0, true)
	Sfx.play("wind", -14.0, true)
	var args := OS.get_cmdline_user_args()
	if not args.has("--nomouse"):
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	_test_hooks(args)

func _test_hooks(args: PackedStringArray) -> void:
	# Для проверки в облаке: --give, --weapon=mg, --look=yaw,pitch, --aim, --fire=N
	for a in args:
		if a == "--give":
			story.take_rifle()
			await get_tree().process_frame
			for c in ui.get_children():
				if c.has_signal("confirmed"): c.box.button_pressed = true
			await get_tree().create_timer(0.35).timeout
		elif a.begins_with("--weapon="):
			if not player.weapons.has("mg"): story._drop_crate(); story.crate_state = "landed"; story.take_mg()
			player.select(a.substr(9))
		elif a.begins_with("--look="):
			var p := a.substr(7).split(",")
			player.yaw = float(p[0]); player.pitch = float(p[1])
		elif a == "--aim": player.aim = true
		elif a.begins_with("--aimat="):
			var t: Node3D = targets[int(a.substr(8))]
			var d := (t.global_position + Vector3(0, 1.15, 0)) - (SPAWN + Vector3(0, 1.59, 0))
			player.yaw = atan2(-d.x, -d.z)
			player.pitch = atan2(d.y, Vector2(d.x, d.z).length()) + 0.003 * Vector2(d.x, d.z).length() / 30.0
		elif a == "--shooter": _test_shooter()
		elif a == "--talk": yarik.talking = 99.0
		elif a == "--mg": story._drop_crate(); story.crate.position.y = 0.0; story.crate_state = "landed"; story.take_mg()
		elif a == "--police": story.civilian_down(null); story.civilian_down(null)
		elif a == "--wave2": story.trigger_wave2()
		elif a == "--finale": story._set_phase("wave2"); story._begin_finale()
		elif a == "--fly": yarik.fly_to(SPAWN + Vector3(-10, 6, -10), 4.0)
		elif a == "--log":
			Ballistics.hit_landed.connect(func(i): print("[hit] ", i.source, " ", i.get("zone", "-"), " ", i.collider))
			player.damaged.connect(func(a): print("[hp] -%d → %d" % [a, player.hp]))
			player.downed.connect(func(): print("[downed]"))
		elif a.begins_with("--fire="):
			var n := int(a.substr(7))
			_auto_fire(n)

## Тестовый «стрелок» во дворе: очереди полицейскими пулями по игроку (66 м/с, урон 15).
func _test_shooter() -> void:
	var from := Vector3(-39.5, 16.6, -26)
	while is_inside_tree() and not player.is_downed:
		await get_tree().create_timer(1.2).timeout
		var to: Vector3 = player.global_position + Vector3(0, 1.2, 0)
		var d := (to - from)
		var t := d.length() / 66.0
		var v := d / t + Vector3(0, 0.5 * 3.6 * t, 0)
		Ballistics.fire(from, v, 3.6, 0.0, 15.0, "police", true)

func _auto_fire(n: int) -> void:
	await get_tree().create_timer(0.8).timeout
	player.held = true
	await get_tree().create_timer(n / 12.5).timeout
	player.held = false

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed and not e.echo:
		match e.physical_keycode:
			KEY_ESCAPE: Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
			KEY_B:
				Engine.time_scale = 1.0
				get_tree().reload_current_scene()


func _targets() -> void:
	var eye := SPAWN + Vector3(0, 1.59, 0)
	var spots := [
		Vector3(-14, 0, -18), Vector3(-24, 0, -30), Vector3(-33, 0, -8),
		Vector3(-45, 15.0, -30), Vector3(-20, 0, -55), Vector3(10, 27.0, -70),
		Vector3(-60, 0, -95), Vector3(-90, 0, -120),
	]
	for p in spots:
		var t := TargetScript.new()
		add_child(t)
		t.position = p
		targets.append(t)
		t.look_at(Vector3(eye.x, p.y, eye.z), Vector3.UP, true)
		t.setup("%d м" % roundi(eye.distance_to(p + Vector3(0, 1.1, 0))))

func _env() -> void:
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.05, 0.06, 0.1)
	sky_mat.sky_horizon_color = Color(0.22, 0.17, 0.16)
	sky_mat.ground_horizon_color = Color(0.05, 0.05, 0.06)
	sky_mat.ground_bottom_color = Color(0.01, 0.01, 0.015)
	var sky := Sky.new(); sky.sky_material = sky_mat
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	env.ambient_light_energy = 1.6
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.7
	env.ssao_enabled = true
	env.glow_enabled = true
	env.glow_intensity = 0.9
	env.fog_enabled = true
	env.fog_light_color = Color(0.12, 0.11, 0.12)
	env.fog_density = 0.003
	env.volumetric_fog_enabled = true
	env.volumetric_fog_density = 0.004
	env.volumetric_fog_albedo = Color(0.8, 0.8, 0.85)
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var moon := DirectionalLight3D.new()
	moon.light_color = Color(0.55, 0.62, 0.8)
	moon.light_energy = 0.9
	moon.shadow_enabled = true
	moon.directional_shadow_max_distance = 150
	moon.rotation_degrees = Vector3(-35, 30, 0)
	add_child(moon)

func _mat(c: Color, rough := 0.9) -> StandardMaterial3D:
	var m := StandardMaterial3D.new(); m.albedo_color = c; m.roughness = rough
	return m

func _box(size: Vector3, pos: Vector3, mat: Material) -> StaticBody3D:
	var body := StaticBody3D.new()
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size
	mi.mesh = bm; mi.material_override = mat; body.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = size
	cs.shape = sh; body.add_child(cs)
	body.position = pos; map.add_child(body)
	return body

func _world() -> void:
	var asphalt := _mat(Color(0.12, 0.12, 0.13), 0.3)
	var panel := _mat(Color(0.55, 0.54, 0.5))
	var roof := _mat(Color(0.16, 0.16, 0.16))
	var parapet := _mat(Color(0.45, 0.44, 0.41))
	_box(Vector3(500, 1, 500), Vector3(0, -0.5, 0), asphalt)
	_box(Vector3(14, 15, 60), Vector3(0, 7.5, 0), panel)       # наш дом
	_box(Vector3(14.4, 0.4, 60.4), Vector3(0, 15.2, 0), roof)  # крыша
	_box(Vector3(0.25, 0.55, 60.4), Vector3(-7.08, ROOF_Y + 0.27, 0), parapet)
	_box(Vector3(0.25, 0.55, 60.4), Vector3(7.08, ROOF_Y + 0.27, 0), parapet)
	_box(Vector3(14.4, 0.55, 0.25), Vector3(0, ROOF_Y + 0.27, -30.08), parapet)
	_box(Vector3(14.4, 0.55, 0.25), Vector3(0, ROOF_Y + 0.27, 30.08), parapet)
	_box(Vector3(2.2, 2.4, 2.6), Vector3(2.5, ROOF_Y + 1.2, -12), roof)  # выход на крышу
	_box(Vector3(60, 27, 12), Vector3(0, 13.5, -70), panel)
	_box(Vector3(12, 15, 50), Vector3(-45, 7.5, -20), panel)
	_box(Vector3(12, 15, 50), Vector3(45, 7.5, -25), panel)
	var win := _mat(Color(0.9, 0.7, 0.4)); win.emission_enabled = true
	win.emission = Color(1.0, 0.72, 0.4); win.emission_energy_multiplier = 2.0
	var rng := RandomNumberGenerator.new(); rng.seed = 7
	for i in 40:
		var x := rng.randi_range(-9, 9) * 3.0; var y := rng.randi_range(1, 8) * 3.0
		_box(Vector3(1.4, 1.5, 0.1), Vector3(x, y, -63.9), win)
	for i in 16:
		var z := rng.randi_range(-7, 7) * 3.0 - 20.0; var y := rng.randi_range(1, 4) * 3.0
		_box(Vector3(0.1, 1.5, 1.4), Vector3(-38.9, y, z), win)
	for z in [-40.0, -25.0, -10.0, -55.0]:
		_box(Vector3(0.2, 6, 0.2), Vector3(-15, 3, z), _mat(Color(0.2, 0.2, 0.2)))
		var l := OmniLight3D.new(); l.light_color = Color(1.0, 0.62, 0.3)
		l.light_energy = 8.0; l.omni_range = 24; l.shadow_enabled = true
		l.position = Vector3(-15, 6.2, z); map.add_child(l)
	for i in 6:  # машины-коробки во дворе — укрытия полиции
		var car := _box(Vector3(1.8, 1.4, 4.2), Vector3(-22 - (i % 2) * 6, 0.7, -12 - i * 7), _mat(Color(0.2, 0.22, 0.25), 0.4))
		car.add_to_group("cover"); car.set_meta("cover_radius", 1.4)
	var crate_m := _mat(Color(0.42, 0.36, 0.28))
	for p in [Vector3(-33, 0, -40), Vector3(-30, 0, -50), Vector3(-20, 0, -48), Vector3(-36, 0, -28), Vector3(-26, 0, -44), Vector3(-17, 0, -30)]:
		var b := _box(Vector3(1.6, 1.15, 1.2), p + Vector3(0, 0.575, 0), crate_m)
		b.add_to_group("cover"); b.set_meta("cover_radius", 0.9)

func _marker(n: String, p: Vector3) -> void:
	var m := Marker3D.new(); m.name = n; map.add_child(m); m.position = p

## Точки сценария на тестовом полигоне (настоящие даст поток «Карта»).
func _markers() -> void:
	_marker("CrowdCenter", Vector3(-24, 0, -36))
	_marker("Breach", Vector3(-36, 0, -60))
	_marker("BackDoor", Vector3(-8, 0, -10))
	_marker("PoliceEntry", Vector3(-62, 0, -58))
	_marker("SwatEntry", Vector3(-62, 0, -50))
	_marker("StadiumField", Vector3(-70, 0, -100))
	for i in 4:
		_marker("PoliceStop%d" % (i + 1), Vector3(-34 + i * 2.5, 0, -52 + i * 1.5))
		_marker("SwatStop%d" % (i + 1), Vector3(-36 + i * 2.5, 0, -46 + i * 1.2))

func _bake_nav() -> void:
	var nm := NavigationMesh.new()
	nm.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nm.geometry_source_geometry_mode = NavigationMesh.SOURCE_GEOMETRY_ROOT_NODE_CHILDREN
	nm.agent_radius = 0.5; nm.agent_height = 1.75; nm.cell_size = 0.25; nm.cell_height = 0.25
	nm.agent_max_climb = 0.25
	nm.filter_baking_aabb = AABB(Vector3(-100, -2, -130), Vector3(150, 8, 170))
	nav.navigation_mesh = nm
	nav.bake_navigation_mesh(false)
