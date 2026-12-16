extends "res://scripts/weapons/viewmodel_weapon.gd"
## АК-74М: автомат, 10 выстр/с, 240 м/с, разброс растёт с очередью, отдача уводит ствол вверх.
## Руки и модель: Sketchfab «FPS AK-74m animations» (Cransh, CC BY 4.0), см. credits/weapons.md.
## Без файла — безрукий автомат из примитивов.

const RATE := 10.0
const SPEED := 240.0
const BASE_SPREAD := 0.006
const MAX_SPREAD := 0.03
const SPREAD_PER_SHOT := 0.0022
const RECOIL_PITCH := 0.0042
const FP_PATH := "res://assets/weapons/ak/fp_ak74m.glb"
const SHELL_PORT := Vector3(0.04, 0.0, -0.2)    # окно выброса гильз справа на ствольной коробке

const Ammo := preload("res://scripts/weapons/ammo.gd")
const MAG := 30                                  # патронов в магазине АК-74М (5,45×39)
const SPARE_MAGS := 8                            # запасных магазинов

var cooldown := 0.0
var spread := 0.0
var shots := 0
var ammo := Ammo.new(MAG, SPARE_MAGS)

func _init() -> void:
	id = "ak"
	smoke_puff = 4
	hip_pos = Vector3(0.2, -0.19, -0.3)
	aim_pos = Vector3(0.0, -0.095, -0.2)

func vm_config() -> Dictionary:
	return {
		"path": FP_PATH, "scale": 0.5, "yaw": PI, "origin_bone": "rif_0",
		"hip": Vector3(0.15, -0.15, -0.50), "aim": Vector3(0.04, -0.09, -0.50),
		"hide": ["Object_99"],     # запасной магазин из анимации перезарядки
		"muzzle": Vector3(0.0, -0.012, -0.9),
		"roles": {"idle": "Rig|AK_Idle", "walk": "Rig|AK_Walk", "run": "Rig|AK_Run",
			"draw": "Rig|AK_Draw", "shot": "Rig|AK_Shot", "reload": "Rig|AK_Reload", "reload_full": "Rig|AK_Reload_full"},
		"loops": ["idle", "walk", "run"],
	}

func shot_speed() -> float: return 1.6

func arms_config() -> Dictionary:
	return {} if vm else {"right": [Vector3(0.0, -0.08, 0.05), Vector3(0.12, -0.3, 0.3)], "left": [Vector3(0.0, -0.04, -0.4), Vector3(-0.22, -0.28, -0.1)]}

func build_model() -> void:
	if build_vm(): return
	var steel := mat(Color(0.07, 0.075, 0.08), 0.4, 0.8)
	var wood := mat(Color(0.32, 0.18, 0.08), 0.55)
	var g := Node3D.new(); model.add_child(g)
	box(g, Vector3(0.045, 0.07, 0.4), Vector3(0, 0, 0), steel)                       # ствольная коробка
	box(g, Vector3(0.04, 0.09, 0.26), Vector3(0, -0.03, 0.3), wood)                 # приклад
	box(g, Vector3(0.03, 0.09, 0.04), Vector3(0, -0.08, 0.1), wood, Vector3(-0.3, 0, 0))
	box(g, Vector3(0.04, 0.05, 0.22), Vector3(0, -0.01, -0.28), wood)               # цевьё
	box(g, Vector3(0.03, 0.15, 0.05), Vector3(0, -0.1, -0.12), steel, Vector3(0.25, 0, 0))   # магазин
	cyl(g, 0.011, 0.45, Vector3(0, 0.015, -0.62), steel)                             # ствол
	muzzle = Node3D.new(); muzzle.position = Vector3(0, 0.015, -0.86); g.add_child(muzzle)

func view_angle(z: float) -> float: return 62.0 - 14.0 * z

func trigger() -> void: _try_fire()
func hold() -> void: _try_fire()

func _process(dt: float) -> void:
	super(dt)
	if ammo.step(dt / Engine.time_scale): Sfx.play("metal", -14.0)   # магазин встал (звук-заглушка)

## R: сменить магазин. Пустой магазин — длинная анимация (затвор), иначе короткая.
func reload() -> void:
	if not ammo.can_reload() or draw_t < 0.75: return
	var role := "reload_full" if ammo.mag <= 0 and vm and vm.has_role("reload_full") else "reload"
	var len: float = vm.play_once(role) if vm else 0.0
	if len <= 0.0:
		len = 2.3
		start_work(len, Vector3(0.0, -0.12, 0.06), Vector3(0.5, 0.0, 0.3))   # без анимированных рук: модель уходит вниз
	ammo.start(len * 0.92)
	Sfx.play("metal", -18.0)

func on_holster() -> void:
	super()
	ammo.cancel()

func ammo_text() -> String: return ammo.text()
func ammo_low() -> bool: return ammo.low() or ammo.reloading()
func ammo_name() -> String: return "АК-74М"

## true — выстрел можно делать; пустой магазин сам запускает перезарядку, а без запаса щёлкает.
func _has_round() -> bool:
	if ammo.reloading(): return false
	if ammo.mag > 0: return true
	if ammo.reserve > 0: reload()
	elif cooldown <= 0.0:
		cooldown = 0.4
		Sfx.play("metal", -24.0)
	return false

func _physics_process(dt: float) -> void:
	cooldown = maxf(0.0, cooldown - dt)
	if not (player and player.held): spread = maxf(0.0, spread - dt * 0.1)

func _try_fire() -> void:
	if draw_t < 0.75: return
	while cooldown <= 0.0:
		if not _has_round(): break
		ammo.take()
		_fire_one()
		cooldown += 1.0 / RATE
		if not (player and player.held): break

func _fire_one() -> void:
	var cr: float = player.crouch
	var sp: float = (BASE_SPREAD + spread) * (1.0 - 0.35 * cr) * (1.0 - 0.45 * player.zoom)
	var b: Basis = player.cam.global_transform.basis
	var a := randf() * TAU; var r: float = sqrt(randf()) * sp
	var dir := (aim_dir() + b.x * cos(a) * r + b.y * sin(a) * r).normalized()
	shots += 1
	# источник "rifle": так пули игрока принимают урон по людям, постройкам и технике
	Ballistics.fire(player.cam.global_position + b.y * -0.05, dir * SPEED, 9.8, 0.1, 45.0, "rifle", shots % 4 == 0)
	spread = minf(MAX_SPREAD, spread + SPREAD_PER_SHOT)
	player.pitch = clampf(player.pitch + RECOIL_PITCH * (1.0 - 0.35 * cr) * randf_range(0.7, 1.3), -1.46, 1.43)
	player.yaw += randf_range(-1.0, 1.0) * 0.0014
	kick = minf(1.0, kick + 0.4)
	recoil_view(0.0010, 0.0014 + 0.0016 * spread / MAX_SPREAD)
	flash()
	eject_shell(SHELL_PORT, 0.039, 0.0055)
	Sfx.shot(player.cam.global_position, "mg")
