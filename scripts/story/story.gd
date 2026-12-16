extends Node
## При rollcall сигнал со стадиона запускает продолжение без жертв среди жителей.
## Сценарий «Квартал 01» (этап 8). Порядок как в kvartal-12:
##  intro      — Ярик говорит вступление, винтовка лежит на крыше
##  choice     — подобрал винтовку (E) → карточка «УБИТЬ ИХ ВСЕХ» + запись choice
##  play       — толпа во дворе; 2 убитых мирных → прибытие полиции
##  police_cut — (убрана в сборке 20) полиция едет сразу, мегафон играет поверх игры
##  wave1      — 2 УАЗа ППС; через время/потери → wave2 (2 ППС + 2 броневика SWAT)
##  wave2      — когда прошло ≥8 с и SWAT живых ≤2 → finale
##  heli1      — вертолёт #1, Ярик улетает за укрытием, ставит его на крыше, реплика,
##               сбрасывает ящик с пулемётом; вертолёт падает на стадион
##  gap        — 5 с
##  heli2      — неуязвимый вертолёт #2, рассвет; люк на крыше открывается по E → школьный эпизод
##  school     — эпизод scripts/school/episode.gd (коридор → захват → камера → пролом)
## Части других потоков (толпа, полиция, техника, вертолёты, карта) подключаются через
## группы и has_method; без них работают отладочные клавиши F5–F8.

signal phase_changed(phase: String)

const CHOICE_PANEL := preload("res://scripts/story/choice_panel.gd")
const RIFLE := preload("res://scripts/weapons/rifle.gd")
const MG := preload("res://scripts/weapons/mg.gd")
const TRIGGER_COUNT := 2
const MIN_WAVE2_TIME := 8.0
const SWAT_LEFT := 2
var _swat_peak := 0
const HELI_GAP := 5.0
const YARIK_LINE := "Держи пулемёт! Из винтовки вертушку долго ковырять, а этим — по движку и по хвосту!"

var timeline := StoryTimeline.new()
var phase := "intro"
var phase_t := 0.0
var player: Node
var hud: Node
var yarik: Node3D
var ui: CanvasLayer
var rifle_item: Node3D
var crate: Node3D
var crate_state := "none"
var civilians_down := 0
var heli1: Node = null
var heli2: Node = null

## points: Dictionary с позициями (PlayerSpawn, RiflePickup, YarikPerch, YarikDrop ...).
func setup(p_player: Node, p_hud: Node, p_yarik: Node3D, p_ui: CanvasLayer, points: Dictionary) -> void:
	player = p_player; hud = p_hud; yarik = p_yarik; ui = p_ui
	_points = points
	timeline.name = "Timeline"
	add_child(timeline)
	timeline.setup(get_parent())
	rifle_item = Node3D.new(); get_parent().add_child(rifle_item)
	var r := RIFLE.new(); rifle_item.add_child(r)
	r.set_process(false); r.set_physics_process(false)
	rifle_item.position = points.get("RiflePickup", Vector3.ZERO) + Vector3(0, 0.06, 0)
	rifle_item.rotation = Vector3(0, 0.6, PI / 2)
	yarik.position = points.get("YarikStart", Vector3.ZERO)
	yarik.look_target = player.cam
	_set_phase("intro")
	# при прогреве (warmup.gd) вступление Ярика начнёт сам warmup после снятия плашки
	if not get_tree().has_meta("warming") or not get_tree().get_meta("warming"):
		get_tree().create_timer(0.8, false).timeout.connect(start_intro)
	get_tree().node_added.connect(_on_node_added)
	for a in get_tree().get_nodes_in_group("civilian"): _watch_actor(a)

var _intro_said := false
func start_intro() -> void:
	if phase == "intro" and not _intro_said and not timeline.active:
		_intro_said = true
		yarik.say("intro", "На войне нужно быть готовым убивать.")

var _points := {}
var _choice: Control

func clear_scenario() -> void:
	for n in [rifle_item, crate, _choice]:
		if is_instance_valid(n): n.free()

func enter_sandbox() -> void:
	timeline.cancel()
	var ep = _episode()
	if ep and ep.stage in ["run", "defense"]:
		if ep.stage == "run": ep.strafe.stop()
		else: ep.defense.stop()
		ep._stage("none")
	_set_phase("sandbox")
	set_process(false)
	set_process_unhandled_input(false)
	if is_instance_valid(_choice):
		_choice.hide()
		_choice.queue_free()
	if is_instance_valid(crate): crate.hide()


func leave_sandbox() -> void:
	set_process(true)
	set_process_unhandled_input(true)
	rifle_item.show()
	_set_phase("intro")

func _set_phase(p: String) -> void:
	phase = p; phase_t = 0.0
	phase_changed.emit(p)
	print("[story] ", p)

func _process(dt: float) -> void:
	if timeline.active: return
	phase_t += dt
	hud.show_hint(_hint())
	match phase:
		"wave2":
			# SWAT ещё едут в фургонах → их 0, это не «перебиты». Ждём, пока высадятся (или 150 с на случай застревания).
			var alive := _swat_alive()
			_swat_peak = maxi(_swat_peak, alive)
			var deployed := _swat_peak >= SWAT_LEFT + 2 or phase_t > 150.0
			if phase_t > MIN_WAVE2_TIME and deployed and alive <= SWAT_LEFT and not player.is_downed:
				_begin_finale()
		"wave1":
			# вторая волна: как только первая перебита (не раньше 4 с), иначе не позже чем через 25 с
			if (phase_t > 4.0 and _wave1_cleared()) or phase_t > 25.0: trigger_wave2()
		"gap":
			if phase_t > HELI_GAP: _arrive_heli2()
	if crate_state == "falling":
		crate.position.y = max(_points.get("CrateDrop", Vector3.ZERO).y, crate.position.y - dt * 6.0)
		if crate.position.y <= _points.get("CrateDrop", Vector3.ZERO).y + 0.001:
			crate_state = "landed"; Sfx.play_at("fence", crate.position, -6.0)

func _hint() -> String:
	var ep = _episode()
	if ep:
		var eh: String = ep.hint()
		if eh != "": return eh
	if phase == "intro" and _near(rifle_item, 2.65): return Settings.key_name(KEY_E) + " — взять винтовку"
	if crate_state == "landed" and _near(crate, 2.4): return Settings.key_name(KEY_E) + " — взять пулемёт"
	return ""

func _episode() -> Node:
	return get_parent().get("episode") if get_parent() else null

func _near(n: Node3D, r: float) -> bool:
	return n != null and n.visible and player.global_position.distance_to(n.global_position) < r

func _unhandled_input(e: InputEvent) -> void:
	if timeline.active: return
	if not (e is InputEventKey and e.pressed and not e.echo): return
	match Settings.code(e):
		KEY_E:
			var ep = _episode()
			if ep and ep.try_use(): return
			if phase == "intro" and _near(rifle_item, 2.65): _start_handover()
			elif crate_state == "landed" and _near(crate, 2.4): take_mg()
		KEY_F5: civilian_down(null); civilian_down(null)   # отладка: сразу вызвать полицию
		KEY_F6: trigger_wave2()
		KEY_F7: _begin_finale()
		KEY_F8:
			if heli1: heli1.emit_signal("crashed")
			else: _on_heli1_crashed()

# ---------- винтовка и выбор ----------
var _handing := false
## Сборка 27: винтовку подаёт Ярик (видимая передача): берёт с крыши, подбегает, протягивает крыло.
func _start_handover() -> void:
	if _handing or phase != "intro": return
	var A = yarik.get_meta("actions", null)
	if A == null:
		take_rifle(); return
	_handing = true
	player.controls_enabled = false
	hud.show_hint("")
	A.hand_over(rifle_item, "rifle", take_rifle)
	await A.action_done
	_handing = false


func take_rifle() -> void:
	if phase != "intro": return
	rifle_item.visible = false
	Sfx.play("pickup", -2.0)
	if not player.weapons.has("rifle"): player.give_weapon("rifle", RIFLE.new())
	player.select("rifle")
	_set_phase("choice")
	player.controls_enabled = false
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	var rollcall := bool(get_meta("rollcall",false))
	if not rollcall:
		yarik.say("choice", "А ты боишься галочку, ёпта, нажать? Ты чё, вообще мудак, блядь? Ты мудак, блядь? Ты галочку испугался? Я знаю, тут есть люди, которые испугались, блядь, нажать галочку.")
	var panel := CHOICE_PANEL.new()
	panel.set_meta("rollcall",rollcall)
	_choice = panel
	ui.add_child(panel)
	panel.confirmed.connect(func():
		if phase != "choice": return
		player.controls_enabled = not player.is_downed
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
		_set_phase("play")
		# сборка 21: герой с Яриком «прокрались» на крышу: ложимся, Ярик командует
		player.set_prone(true)
		if rollcall:
			hud.subtitle("Стадион    Слышу вас. Всем семидесяти четырём найдём место.",3.4)
			get_tree().create_timer(3.65, false).timeout.connect(_radio_answered)
			return
		yarik.say("ready", "Ложись. Всё, давай, ведём огонь!", 3.6))

# ---------- толпа → полиция ----------
func _on_node_added(n: Node) -> void:
	if n.is_in_group("civilian"): _watch_actor(n)

func _watch_actor(a: Node) -> void:
	if a.has_signal("died") and not a.died.is_connected(civilian_down):
		a.died.connect(civilian_down)

func _radio_answered() -> void:
	if phase == "play": _police_cutscene()

func civilian_down(_actor) -> void:
	if phase == "sandbox": return
	civilians_down += 1
	_call_group("crowd_manager", "panic", [])
	if not get_meta("rollcall",false) and civilians_down >= TRIGGER_COUNT and phase == "play":
		_police_cutscene()

func _police_cutscene() -> void:
	# Сборка 20: без катсцены и паузы. Копы едут сразу, управление не отбирается.
	_set_phase("wave1")
	_call_group("police_manager", "start_wave", [1])
	Sfx.play("siren", -4.0)
	var mega := Sfx.get_stream("megaphone")
	if mega: Sfx.play("megaphone", 2.0)
	if get_meta("rollcall",false):
		hud.subtitle("Ярик    Слышишь сирены? Вот кто ещё нас слушал.",3.0)
	else:
		hud.subtitle("Мегафон: «Господа либералы…»", 3.0)

func _wave1_cleared() -> bool:
	var mgr := get_tree().get_first_node_in_group("police_manager")
	if mgr == null or not mgr.has_method("wave_alive"): return false
	var spawned: int = (mgr.wave_actors[1] as Array).size() if "wave_actors" in mgr else 0
	return spawned >= 2 and mgr.wave_alive(1) == 0

func trigger_wave2() -> void:
	if phase in ["choice", "sandbox", "wave2", "heli1", "gap", "heli2", "school"]: return
	_set_phase("wave2")
	_call_group("police_manager", "start_wave", [2])
	hud.message("ПОДКРЕПЛЕНИЕ: +2 ППС И 2 БРОНЕВИКА SWAT", 3.0)

func _swat_alive() -> int:
	var n := 0
	for a in get_tree().get_nodes_in_group("swat"):
		if a.get("alive") != false: n += 1
	return n

# ---------- финал ----------
func _begin_finale() -> void:
	if phase in ["choice", "sandbox", "heli1", "gap", "heli2", "school"]: return
	_set_phase("heli1")
	hud.message("Вертолёт!", 2.0)
	_lie_down_beat()
	heli1 = _spawn_heli("police")
	if heli1 and heli1.has_signal("crashed"): heli1.crashed.connect(_on_heli1_crashed)
	_yarik_cover_run()

## Бит 3 раскадровки v2: прожектор EC135 цепляет крышу, Ярик орёт «Ложись», игрок падает на живот,
## крошка бетона и тряска. Управление остаётся (встать можно, но под очередью опасно).
func _lie_down_beat() -> void:
	yarik.say("lie", "Сука, нас спалили! Ложись, блядь! Голову не поднимай, покрошат нахуй!", 4.2)
	player.set_prone(true)
	for i in 5:
		await get_tree().create_timer(0.7, false).timeout
		if phase != "heli1": return
		VehFx.shake(get_tree(), 0.22 + 0.04 * i)
		var ps := CPUParticles3D.new()
		ps.one_shot = true; ps.amount = 26; ps.lifetime = 1.0; ps.explosiveness = 1.0
		ps.direction = Vector3.UP; ps.spread = 70.0
		ps.initial_velocity_min = 1.5; ps.initial_velocity_max = 5.0; ps.gravity = Vector3(0, -9.0, 0)
		var q := QuadMesh.new(); q.size = Vector2(0.06, 0.05)
		var m := StandardMaterial3D.new(); m.albedo_color = Color(0.6, 0.6, 0.58); m.cull_mode = BaseMaterial3D.CULL_DISABLED
		q.material = m; ps.mesh = q
		get_parent().add_child(ps)
		var f := Vector3(-sin(player.yaw), 0, -cos(player.yaw))
		ps.global_position = player.global_position + f * randf_range(1.5, 3.5) + Vector3(randf_range(-2, 2), 0.3, 0)
		ps.emitting = true
		get_tree().create_timer(1.4, false).timeout.connect(ps.queue_free)

func _yarik_cover_run() -> void:
	var drop: Vector3 = _points.get("YarikDrop", yarik.global_position)
	var perch: Vector3 = _points.get("YarikPerch", drop + Vector3(2.2, 0, 0.5))
	yarik.look_target = null
	var away := drop + Vector3(-14, 15, -18)
	yarik.fly_to(away, 2.6)
	await yarik.arrived
	if phase == "sandbox": return
	yarik.visible = false
	await get_tree().create_timer(4.0, false).timeout
	if phase == "sandbox": return
	yarik.visible = true
	yarik.fly_to(drop + Vector3(0, 1.2, 0), 3.0)
	await yarik.arrived
	if phase == "sandbox": return
	_call_group("yarik_cover", "deploy", [])
	hud.message("Ярик установил укрытие на крыше · Присесть — " + Settings.key_name(KEY_C), 2.5)
	yarik.fly_to(perch, 1.2, drop.lerp(perch, 0.5) + Vector3(0, 1.0, 0))
	await yarik.arrived
	if phase == "sandbox": return
	yarik.look_target = player.cam
	yarik.say("mg_line", YARIK_LINE, 5.5)
	await get_tree().create_timer(1.2, false).timeout
	if phase == "sandbox": return
	_drop_crate()

func _drop_crate() -> void:
	if crate_state != "none": return
	var p: Vector3 = _points.get("CrateDrop", yarik.global_position + Vector3(2.6, 0, 3.6))
	crate = Node3D.new(); get_parent().add_child(crate)
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = Vector3(1.2, 0.45, 0.55)
	var m := StandardMaterial3D.new(); m.albedo_color = Color(0.22, 0.27, 0.16); m.roughness = 0.8
	mi.mesh = bm; mi.material_override = m; mi.position.y = 0.225; crate.add_child(mi)
	var glow := OmniLight3D.new(); glow.light_color = Color(1.0, 0.8, 0.35); glow.light_energy = 1.2
	glow.omni_range = 3.0; glow.position.y = 0.8; crate.add_child(glow)
	crate.position = p + Vector3(0, 3.2, 0)
	crate_state = "falling"

func take_mg() -> void:
	crate_state = "taken"; crate.visible = false
	Sfx.play("pickup", -2.0)
	var mg := MG.new()
	player.give_weapon("mg", mg)
	mg.overheated.connect(func(): hud.message("Ствол перегрет!"))
	player.select("mg")
	hud.message("%s — винтовка, %s — пулемёт" % [Settings.key_name(KEY_1), Settings.key_name(KEY_2)], 2.5)

func _on_heli1_crashed(_h = null) -> void:
	if phase != "heli1": return
	_set_phase("gap")
	# замедление на падение вертолёта (1.6 с реального времени, как в оригинале)
	Engine.time_scale = 0.25
	await get_tree().create_timer(1.6, false, false, true).timeout
	if not player.slow: Engine.time_scale = 1.0

func _arrive_heli2() -> void:
	_set_phase("heli2")
	heli2 = _spawn_heli("gunship")
	await get_tree().create_timer(2.5, false).timeout
	if phase != "heli2": return
	hud.message("Ещё один… бронированный", 2.5)
	_call_group("sky_cycle", "start_dawn", [])
	await get_tree().create_timer(3.2, false).timeout
	if phase == "heli2": hud.message("Люк на крыше ведёт в школу · подойди со стороны стадиона и нажми " + Settings.key_name(KEY_E), 4.5)

func _spawn_heli(kind: String) -> Node:
	var mgr := get_tree().get_first_node_in_group("heli_manager")
	if mgr and mgr.has_method("spawn"): return mgr.spawn(kind)
	return null

func _call_group(group: String, method: String, args: Array) -> void:
	for n in get_tree().get_nodes_in_group(group):
		if n.has_method(method): n.callv(method, args)
