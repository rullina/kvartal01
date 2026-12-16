extends Node
## Песочница (F9 в любой момент или ключ запуска -- --sandbox): без сюжета, все оружия, бесконечные патроны.
## 1 винтовка, 2 пулемёт (без перегрева), 3 РПГ, 4 АК и 5 ПМ (выдаются по первому нажатию). T — УАЗ в точку прицела, Y — волна полиции, U — толпа,
## H — вертолёт, B — заново.

const RPG := preload("res://scripts/weapons/rpg.gd")
const AK := preload("res://scripts/weapons/ak.gd")
const PM := preload("res://scripts/weapons/pm.gd")
const RIFLE := preload("res://scripts/weapons/rifle.gd")
const MG := preload("res://scripts/weapons/mg.gd")
var game: Node
var active := false
var infinite_ammo := false   # полная песочница (F9 вне игры): патроны не кончаются
var _uaz_i := 0

## start_kit — старт игры (свободное вступление): игрок получает только АК и ПМ, остальное (винтовка, ПКМ, РПГ) — по F9.
func activate(start_kit := false) -> void:
	if active: return
	active = true
	var story = game.story; var player = game.player
	story.enter_sandbox()
	player.invulnerable = true
	player.hp = player.MAX_HP
	player.is_downed = false
	game.hud.downed_label.hide()
	game.hud.hurt = 0.0
	game.hud.show_hint("")
	player.held = false
	player.aim = false
	if not player.slow: Engine.time_scale = 1.0
	if story.get("rifle_item"): story.rifle_item.visible = false
	if game.yarik: game.yarik.visible = false
	player.controls_enabled = true
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	infinite_ammo = not start_kit
	if start_kit:
		_pick("ak", AK)
		if not player.weapons.has("pm"): player.give_weapon("pm", PM.new())
		player.select("ak")
		return
	give_extra()
	player.select("rpg")
	game.hud.message("ПЕСОЧНИЦА: 1-5 оружие (3 РПГ, 4 АК, 5 ПМ). T — УАЗ, Y — полиция, U — толпа, H — вертолёт", 8.0)

## Винтовка, ПКМ и РПГ (в начале игры их нет, выдаются по F9).
func give_extra() -> void:
	var player = game.player
	if not player.weapons.has("rifle"): player.give_weapon("rifle", RIFLE.new())
	if not player.weapons.has("mg"): player.give_weapon("mg", MG.new())
	if not player.weapons.has("rpg"): player.give_weapon("rpg", RPG.new())

func _process(_dt: float) -> void:
	if not active: return
	game.hud.show_hint(Settings.key_name(KEY_E) + " — спуститься на второй этаж" if _near_hatch() else (game.demo.hint() if game.demo else ""))
	var mg = game.player.weapons.get("mg")
	if mg: mg.heat = 0.0; mg.overheat = 0.0
	if infinite_ammo:
		for id in ["ak", "pm"]:
			var w = game.player.weapons.get(id)
			if w: w.ammo.reserve = w.ammo.mag_size * 8


func _aim_point() -> Vector3:
	var cam: Camera3D = game.player.cam
	var a := cam.global_position; var b := a - cam.global_basis.z * 150.0
	var q := PhysicsRayQueryParameters3D.create(a, b, 1, [game.player.get_rid()])
	var hit := cam.get_world_3d().direct_space_state.intersect_ray(q)
	return hit.position if hit else b

func _unhandled_input(e: InputEvent) -> void:
	if not (e is InputEventKey and e.pressed and not e.echo): return
	if e.physical_keycode == KEY_F9:
		if active:
			give_extra()
			game.hud.message("ПЕСОЧНИЦА: 1 винтовка, 2 ПКМ, 3 РПГ, 4 АК, 5 ПМ", 4.0)
		else: activate()
		return
	if not active or game.player.in_hatch: return
	match Settings.code(e):
		KEY_E:
			if _near_hatch(): _descend()
		KEY_3: game.player.select("rpg")
		KEY_4: _pick("ak", AK)
		KEY_5: _pick("pm", PM)
		KEY_T: spawn_uaz()
		KEY_Y: game.link.start_wave(1)
		KEY_U: spawn_crowd()
		KEY_H: game.link.spawn("police")

## АК и ПМ выдаются при первом нажатии 4/5 (набор F9 остаётся из трёх оружий).
func _pick(id: String, script: GDScript) -> void:
	if not game.player.weapons.has(id): game.player.give_weapon(id, script.new())
	game.player.select(id)

func spawn_uaz() -> Node:
	var v := Vehicle.new(); v.configure("uaz", _uaz_i % 3); _uaz_i += 1
	game.link.add_child(v)
	var p: Vector3 = _aim_point(); var f: Vector3 = game.player.global_position - p
	v.park(p + Vector3(0, 0.1, 0), atan2(f.x, f.z))
	return v

func spawn_crowd() -> void:
	var c = game.link.get("crowd")
	if c and c.has_method("_spawn_runner"):
		for i in 8: c._spawn_runner(false)

func _near_hatch() -> bool:
	if not game.school or not game.player.controls_enabled or not game.player.is_on_floor(): return false
	var h: SchoolHatch = game.school.hatch
	var p: Vector3 = game.player.global_position
	# Подход со стороны стадиона. Западную сторону занимает открытая крышка.
	return not h.is_open and p.distance_to(h.top_point()) <= 0.9 and p.z < h.center.z - 0.76

var _descent: Tween

func cancel_descent() -> void:
	if _descent: _descent.kill()

func _descend() -> void:
	var h: SchoolHatch = game.school.hatch
	var p = game.player
	p.controls_enabled = false
	p.in_hatch = true
	p.held = false
	p.aim = false
	p.velocity = Vector3.ZERO
	p.bob = 0.0
	p._update_crouch(false, 1.0)
	var path := h.descend_path()
	var facing: float = p.yaw + wrapf(-PI * 0.5 - p.yaw, -PI, PI)
	var tw := create_tween().set_process_mode(Tween.TWEEN_PROCESS_PHYSICS)
	_descent = tw
	tw.set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	h.open(0.85)
	tw.tween_property(p, "global_position", h.top_point() + Vector3.UP * 0.04, 0.5)
	tw.parallel().tween_property(p, "yaw", facing, 0.7)
	tw.parallel().tween_property(p, "pitch", -0.8, 0.7)
	tw.tween_property(p, "global_position", path[0], 0.35)
	tw.tween_property(p, "global_position", path[1], 0.55)
	tw.tween_property(p, "global_position", path[3], 2.25)
	tw.parallel().tween_property(p, "pitch", -0.15, 1.75)
	tw.tween_property(p, "global_position", path[4] + Vector3.UP * 0.02, 0.45)
	tw.parallel().tween_property(p, "yaw", facing + PI, 0.45)
	await tw.finished
	h.close()
	p.in_hatch = false
	p.controls_enabled = not p.is_downed
