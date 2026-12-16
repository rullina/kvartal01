extends Node3D
## Игра целиком: квартал (поток «Карта») + игрок + толпа/полиция/техника/вертолёты + сценарий.
## Аргументы для проверки после `--`: --roof (старт на крыше), --give, --police, --wave2, --finale,
## --look=yaw,pitch, --aim, --fire=N, --weapon=mg, --k=0.6 (время суток), --log, --nomouse.

const DistrictScene := preload("res://scenes/district/district.tscn")
const PlayerScript := preload("res://scripts/player.gd")
const HudScript := preload("res://scripts/hud.gd")
const YarikScript := preload("res://scripts/story/yarik.gd")
const StoryScript := preload("res://scripts/story/story.gd")
const WorldLink := preload("res://scripts/story/world_link.gd")

var district: Node3D
var school: Node3D
const SCHOOL_SCENE := "res://scenes/school/school_interior.tscn"
var player: CharacterBody3D
var hud: Control
var ui: CanvasLayer
var yarik: Node3D
var story: Node
var link: Node
var sandbox: Node
var demo: Node
var episode: Node
var quality: Node
var menu: CanvasLayer
var chapter: Node
var route: Node
var yarik_combat := {}
var world_ready := false
signal ready_done

func _ready() -> void:
	Ballistics.clear()
	Engine.time_scale = 1.0
	district = DistrictScene.instantiate(); add_child(district)
	if ResourceLoader.exists(SCHOOL_SCENE):
		school = (load(SCHOOL_SCENE) as PackedScene).instantiate(); add_child(school)
		if district.has_method("hide_school_shell"): district.hide_school_shell()
		if district.has_method("install_beams"): district.install_beams(school)   # лучи в окнах школы (поток «свет»)
		var sky = district.get("sky")
	var args := OS.get_cmdline_user_args()
	player = PlayerScript.new(); add_child(player)
	var sp := _mk("RoofSpawn" if args.has("--roof") else "PlayerSpawn")
	var f := -sp.global_basis.z
	player.reset_to(Transform3D(Basis(), sp.global_position + Vector3(0, 0.05, 0)), atan2(-f.x, -f.z), -0.05)
	ui = CanvasLayer.new(); add_child(ui)
	hud = HudScript.new(); hud.player = player; hud.add_to_group("hud"); ui.add_child(hud)
	await get_tree().physics_frame
	await get_tree().physics_frame
	# прогрев решаем ДО story.setup: вступление Ярика должно прозвучать один раз, после плашки
	var warm: bool = get_tree().has_meta("loader") and get_tree().get_meta("loader")   # запущено из экрана загрузки
	get_tree().set_meta("warming", warm)
	if warm: player.controls_enabled = false
	sandbox = preload("res://scripts/sandbox.gd").new(); sandbox.name = "Sandbox"; sandbox.game = self; add_child(sandbox)
	_setup_scenario()
	Sfx.play("rain", -6.0, true)
	Sfx.play("wind", -14.0, true)
	if not args.has("--nomouse"):
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	demo = preload("res://scripts/school/demo.gd").new()
	add_child(demo)
	demo.setup(self)
	quality = preload("res://scripts/quality.gd").new(); quality.name = "Quality"
	add_child(quality)
	quality.setup(self)
	menu = preload("res://scripts/core/menu.gd").new()
	menu.game = self
	add_child(menu)
	world_ready = true
	ready_done.emit()
	_test_hooks(args)

func _setup_scenario() -> void:
	link = WorldLink.new(); link.name = "WorldLink"; add_child(link)
	if get_tree().get_meta("rollcall_opening",false):
		link.setup(district,0,0)
	else:
		link.setup(district,24,12)
	yarik = YarikScript.new(); add_child(yarik)
	story = StoryScript.new(); add_child(story)
	var spawn := _mk("PlayerSpawn").global_position
	var drop := _mk("YarikDrop").global_position
	var crate := drop + Vector3(2.6, 0, 3.6)
	if district.has_method("roof_height"):
		var h: float = district.roof_height(crate.x, crate.z)
		if h > -1e6: crate.y = h
	story.setup(player, hud, yarik, ui, {
		"RiflePickup": _mk("RiflePickup").global_position,
		"YarikStart": spawn + Vector3(-4.95, 0, 1.74),
		"YarikDrop": drop,
		"YarikPerch": _mk("YarikPerch").global_position,
		"CrateDrop": crate,
		"PoliceCutCamera": _mk("PoliceStop1").global_position + Vector3(0, 1.0, 0),
	})
	episode = preload("res://scripts/school/episode.gd").new(); episode.name = "Episode"
	add_child(episode)
	episode.setup(self)
	yarik_combat = preload("res://scripts/yarik/yarik_combat.gd").setup(self)

## Удаляя старые контроллеры, отменяем их ожидания таймеров и сигналов.
## Карта, интерьер, игрок, HUD и меню всё время остаются в дереве.
func reset_scenario() -> void:
	episode.clear_scenario()
	story.clear_scenario()
	for node in [episode, story, yarik, link]: node.free()
	get_tree().set_meta("warming", true)
	_setup_scenario()
	get_tree().set_meta("warming", false)
	route.watch_scenario()

func prepare_chapter(opening: Node, saved := {}) -> void:
	route = preload("res://scripts/core/route.gd").new()
	add_child(route)
	route.setup(self, opening)
	chapter = preload("res://scripts/core/chapter.gd").new()
	add_child(chapter)
	chapter.setup(self, saved)
	move_child(menu, -1)

## Экран загрузки (loading.gd) вызывает, когда прогрев закончен: начинается игра.
func start_after_loading() -> void:
	player.controls_enabled = true
	if story: story.start_intro()
	if route: route.roof_ready()

func _process(delta: float) -> void:
	if school and district and district.get("sky") and district.sky.get("key_light"):
		# лучи в окнах школы: яркий объёмный свет только когда игрок внутри, снаружи он засвечивает туман
		var inside: bool = school.room_at(player.global_position) != ""
		var kl: DirectionalLight3D = district.sky.key_light
		kl.light_volumetric_fog_energy = move_toward(kl.light_volumetric_fog_energy, 2.4 if inside else 0.4, 4.0 * delta)
	# громкость дождя следует за силой дождя в sky_cycle (днём слабее, к вечеру сильнее)
	var sky = district.get("sky") if district else null
	if sky: Sfx.set_rain(0.0 if episode and episode.indoors() else clampf(sky.rain_k / 0.75, 0.0, 1.0))

func _mk(n: String) -> Node3D:
	var m: Node3D = district.marker(n) if district.has_method("marker") else null
	if m == null: m = district.find_child(n, true, false) as Node3D
	return m

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed and not e.echo:
		match Settings.code(e):
			KEY_B:
				if chapter: return
				Engine.time_scale = 1.0
				if story and story.get_meta("rollcall",false):
					get_tree().change_scene_to_file("res://scenes/loading.tscn")
				else:
					get_tree().reload_current_scene()

func _test_hooks(args: PackedStringArray) -> void:
	for a in args:
		if a == "--give":
			if args.has("--roof") or true:
				player.global_position = _mk("RiflePickup").global_position + Vector3(0.6, 0.1, 0)
			story.take_rifle()
			await get_tree().process_frame
			for c in ui.get_children():
				if c.has_signal("confirmed"): c.box.button_pressed = true
			await get_tree().create_timer(0.35).timeout
		elif a.begins_with("--look="):
			var p := a.substr(7).split(",")
			player.yaw = float(p[0]); player.pitch = float(p[1])
		elif a.begins_with("--lookat="):
			player.look_at_point(_mk(a.substr(9)).global_position + Vector3(0, 1.0, 0))
		elif a.begins_with("--k="):
			if district.get("sky"): district.sky.set_time(float(a.substr(4)))
		elif a == "--aim": player.aim = true
		elif a.begins_with("--fire="): _auto_fire(int(a.substr(7)))
		elif a.begins_with("--weapon="):
			if not player.weapons.has("mg"): story._drop_crate(); story.crate_state = "landed"; story.take_mg()
			player.select(a.substr(9))
		elif a == "--climb":
			var ev := InputEventKey.new(); ev.physical_keycode = KEY_W; ev.pressed = true
			Input.parse_input_event(ev)
			for i in 14:
				await get_tree().create_timer(0.5).timeout
				print("[climb] t=%.1f y=%.2f climbing=%s pos=%s" % [i * 0.5, player.global_position.y, player.climbing, player.global_position])
		elif a.begins_with("--at=") and school:   # телепорт к маркеру школы (Corridor2Window, GymCenter, ...)
			var m := school.find_child(a.substr(5), true, false) as Node3D
			if m: player.reset_to(Transform3D(Basis(), m.global_position + Vector3(0, 0.05, 0)), m.global_rotation.y, -0.05)
		elif a == "--falltest":
			await _fall_test()
		elif a == "--crash":   # после --finale: сбить первый вертолёт по-настоящему
			await get_tree().create_timer(14.0).timeout
			var h = story.get("heli1")
			print("[crash] heli1=", h)
			if h and h.has_method("_start_crash"): h._start_crash()
		elif a == "--sandbox": sandbox.activate()
		elif a == "--episode":   # кампания сразу у люка в фазе heli2
			story._set_phase("heli2")
			var h: SchoolHatch = school.hatch
			player.reset_to(Transform3D(Basis(), h.top_point() + Vector3.UP * 0.1), PI, 0.0)
		elif a == "--cell":   # только камера: машина въезжает через 3 с
			episode.enter_cell(); episode.begin_cell(true)
		elif a == "--school": demo.visit(203)
		elif a == "--computers": demo.visit(204)
		elif a == "--uaz": await get_tree().create_timer(0.5).timeout; sandbox.spawn_uaz(); sandbox.spawn_crowd()
		elif a == "--rpgtest":   # песочница: выстрел из РПГ в точку --lookat
			await get_tree().create_timer(1.0).timeout
			player.current.draw_t = 1.0; player.current.trigger()
		elif a == "--police": story.civilian_down(null); story.civilian_down(null)
		elif a == "--wave2": story.trigger_wave2()
		elif a == "--finale": story._set_phase("wave2"); story._begin_finale()
		elif a == "--stat":
			for i in 6:
				await get_tree().create_timer(3.0).timeout
				var alive := 0
				for ac in get_tree().get_nodes_in_group("actor"): if ac.alive: alive += 1
				print("[stat] t=%d actors=%d alive=%d vehicles=%d phase=%s" % [i * 3 + 3, get_tree().get_nodes_in_group("actor").size(), alive, get_tree().get_nodes_in_group("vehicle").size(), story.phase])
		elif a == "--log":
			Ballistics.hit_landed.connect(func(i): print("[hit] ", i.source, " ", i.get("zone", "-"), " ", i.collider))
			player.damaged.connect(func(am): print("[hp] -%d → %d" % [am, player.hp]))
			player.downed.connect(func(): print("[downed]"))

func _auto_fire(n: int) -> void:
	await get_tree().create_timer(0.8).timeout
	player.held = true
	await get_tree().create_timer(n / 12.5).timeout
	player.held = false

func _fall_test() -> void:
	var bad := 0
	var n := 0
	var air := 0
	var markers := district.get_node("Markers").find_children("*", "Marker3D", true, false)
	if school: markers.append_array(school.find_children("*", "Marker3D", true, false))
	for m in markers:
		if str(m.name).begins_with("HeliPath"):
			air += 1
			continue
		var p0: Vector3 = m.global_position
		player.reset_to(Transform3D(Basis(), p0 + Vector3(0, 0.3, 0)), 0.0, 0.0)
		# После телепорта is_on_floor ещё хранит результат предыдущего шага.
		# За старые 20 тиков даже в пустоте нельзя было упасть на 1,5 м.
		for k in 75:
			await get_tree().physics_frame
			if k > 2 and player.is_on_floor(): break
		n += 1
		if not player.is_on_floor() or player.global_position.y < p0.y - 1.5:
			bad += 1
			print("[fall] ", m.get_path(), " ", p0, " -> ", player.global_position)
	print("[falltest] ground=%d air_skipped=%d fell=%d" % [n, air, bad])
	get_tree().quit(1 if bad or not n else 0)
