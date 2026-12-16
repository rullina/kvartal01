extends "res://scripts/weapons/viewmodel_weapon.gd"
## Снайперская винтовка. Оптика до ~7.3x (lensZoom из kvartal-12), пуля 245 м/с,
## пауза между выстрелами 0.225 с, отдача поднимает ствол.

const SPEED := 245.0
const DELAY := 0.225
const SHELL_PORT := Vector3(0.03, 0.0, -0.18)
const VM_SHELL_PORT := Vector3(0.04, 0.07, -0.06)   # окно затвора у модели с руками
var delay := 0.0

func _init() -> void:
	id = "rifle"
	smoke_puff = 8
	hide_when_scoped = true

## Модель: Poly Haven «Bolt Action Rifle 7.62» (CC0, Mateusz Sadek). Если файла нет — из примитивов.
const MODEL_PATH := "res://assets/weapons/rifle/bolt_action_rifle_7_62_2k.gltf"

## Руки с оружием: Sketchfab «sniper animated» (DJMaesen, CC BY 4.0), см. credits/weapons.md.
const FP_PATH := "res://assets/weapons/rifle/fp_sniper.glb"

func vm_config() -> Dictionary:
	var all := "allanims"   # в паке одна дорожка 6.67 с: отрезки подобраны по движению кистей
	return {
		"path": FP_PATH, "scale": 0.01, "yaw": PI, "origin_bone": ["r_wrist", "l_wrist"],
		"hip": Vector3(0.22, -0.27, -0.55), "aim": Vector3(-0.02, -0.07, -0.30),
		"offset": Vector3(0.0, 0.0, 0.0), "muzzle": Vector3(0.003, 0.064, -0.97),
		"roles": {
			"idle": {"anim": all, "from": 4.93, "to": 6.0}, "walk": {"anim": all, "from": 4.93, "to": 6.0},
			"run": {"anim": all, "from": 4.93, "to": 6.0},
			"shot": {"anim": all, "from": 0.0, "to": 1.6}, "draw": {"anim": all, "from": 6.0, "to": 6.67},
			"reload": {"anim": all, "from": 1.6, "to": 3.2}, "reload_full": {"anim": all, "from": 3.2, "to": 4.93}},
		"loops": ["idle", "walk", "run"],
	}

func shot_speed() -> float: return 2.4

func arms_config() -> Dictionary:
	if vm: return {}
	return {"right": [Vector3(0.0, -0.07, 0.02), Vector3(0.13, -0.3, 0.3)], "left": [Vector3(0.0, -0.02, -0.48), Vector3(-0.22, -0.24, -0.15)]}

func build_model() -> void:
	if build_vm(): return
	if ResourceLoader.exists(MODEL_PATH):
		var g := Node3D.new(); model.add_child(g)
		var m: Node3D = (load(MODEL_PATH) as PackedScene).instantiate()
		m.rotation.y = PI / 2.0        # ствол модели смотрит в +X → у нас вперёд −Z
		m.position = Vector3(0, -0.035, -0.33)
		g.add_child(m)
		for mi in m.find_children("*", "MeshInstance3D", true, false):
			(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		muzzle = Node3D.new(); muzzle.position = Vector3(0, -0.01, -0.95); g.add_child(muzzle)
		return
	var wood := mat(Color(0.32, 0.2, 0.11), 0.55)
	var steel := mat(Color(0.08, 0.085, 0.09), 0.35, 0.8)
	var black := mat(Color(0.03, 0.03, 0.035), 0.5, 0.3)
	var g := Node3D.new(); model.add_child(g)
	g.position = Vector3(0, 0, -0.26); g.scale = Vector3.ONE * 0.9
	box(g, Vector3(0.045, 0.11, 0.36), Vector3(0, -0.035, 0.2), wood)          # приклад
	box(g, Vector3(0.04, 0.06, 0.12), Vector3(0, -0.08, 0.32), wood, Vector3(0.35, 0, 0))
	box(g, Vector3(0.05, 0.06, 0.34), Vector3(0, 0.0, -0.12), wood)            # ложе
	box(g, Vector3(0.042, 0.05, 0.22), Vector3(0, 0.035, -0.02), steel)        # ствольная коробка
	box(g, Vector3(0.03, 0.075, 0.05), Vector3(0, -0.055, 0.03), black)        # магазин
	box(g, Vector3(0.012, 0.04, 0.03), Vector3(0, -0.045, 0.1), steel)          # спуск
	cyl(g, 0.011, 0.62, Vector3(0, 0.035, -0.5), steel, 0.013)                  # ствол
	cyl(g, 0.018, 0.08, Vector3(0, 0.035, -0.82), black)                        # ДТК
	cyl(g, 0.019, 0.3, Vector3(0, 0.095, -0.03), black)                         # прицел
	cyl(g, 0.026, 0.06, Vector3(0, 0.095, -0.2), black, 0.019)
	cyl(g, 0.024, 0.05, Vector3(0, 0.095, 0.13), black, 0.019)
	box(g, Vector3(0.012, 0.03, 0.02), Vector3(0, 0.07, -0.1), steel)
	box(g, Vector3(0.012, 0.03, 0.02), Vector3(0, 0.07, 0.06), steel)
	muzzle = Node3D.new(); muzzle.position = Vector3(0, 0.035, -0.88); g.add_child(muzzle)

static func lens_zoom(a: float) -> float:
	var t: float = clamp((a - 0.36) / 0.64, 0.0, 1.0)
	var blend := t * t * (3.0 - 2.0 * t)
	return 1.0 + 0.32 * min(1.0, a / 0.48) + 6.68 * blend

func view_angle(z: float) -> float:
	return 360.0 / PI * atan(tan(deg_to_rad(31.0)) / lens_zoom(z))

func view_scale(z: float) -> float:
	return 1.0 / lens_zoom(z)

func scoped() -> bool:
	return player != null and player.zoom > 0.48

func trigger() -> void: _try_fire()
func hold() -> void: _try_fire()

func _physics_process(dt: float) -> void:
	delay -= dt

func _try_fire() -> void:
	if delay > 0.0 or draw_t < 0.6: return
	delay = DELAY
	var origin: Vector3 = player.cam.global_position
	var dir := aim_dir()
	Ballistics.fire(origin, dir * SPEED, 3.8, 0.04, 100.0, "rifle", false)
	kick = 1.48
	view_pitch_kick = 0.018 * (1.0 - 0.5 * player.crouch)
	player.pitch = clamp(player.pitch + 0.012, -1.46, 1.43)
	recoil_view(0.006, 0.012)
	flash()
	# затвор: рывок назад-вперёд, гильза вылетает на середине хода
	# у анимированных рук затвор передёргивается в самой анимации: гильза вылетает, когда он открыт
	if vm: start_work(DELAY * 0.95, Vector3.ZERO, Vector3.ZERO)
	else: start_work(DELAY * 0.95, Vector3(0.012, 0.0, 0.03), Vector3(0.05, 0.0, -0.3))
	var port := VM_SHELL_PORT if vm else SHELL_PORT
	get_tree().create_timer(0.3 if vm else DELAY * 0.4).timeout.connect(func(): if is_inside_tree(): eject_shell(port))
	Sfx.shot(player.cam.global_position, "rifle")
