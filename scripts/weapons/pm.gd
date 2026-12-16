extends "res://scripts/weapons/viewmodel_weapon.gd"
## ПМ: самозарядный пистолет, один выстрел на нажатие, 8 м/с² подскока, 330 м/с.
## Руки и модель: см. vm_config и credits/weapons.md.
## Без файла — пистолет из примитивов.

const SPEED := 330.0
const DELAY := 0.17
const SPREAD := 0.008
const SHELL_PORT := Vector3(0.02, 0.03, -0.05)

const Ammo := preload("res://scripts/weapons/ammo.gd")
const MAG := 8                                   # патронов в магазине ПМ (9×18)
const SPARE_MAGS := 5

var delay := 0.0
var ammo := Ammo.new(MAG, SPARE_MAGS)

func _init() -> void:
	id = "pm"
	smoke_puff = 3
	hip_pos = Vector3(0.14, -0.14, -0.32)
	aim_pos = Vector3(0.0, -0.08, -0.3)

## Руки из пака «FPS pistol animations» (Cransh, CC BY 4.0), оружие в руках — Sketchfab «Pistol Makarov PM»
## (assets/weapons/pistol/pm.glb, как у Ярикаа): родной XD пака скрыт, ПМ поставлен на кость оружия.
const FP_PATH := "res://assets/weapons/pistol/fp_pistol.glb"
const PM_PATH := "res://assets/weapons/pistol/pm.glb"
const PM_SCALE := 0.6                              # в файле ПМ в 1.7 раза больше настоящего
const PM_GRIP := Vector3(-0.085, 0.06, -0.10)      # центр рукояти в осях файла (как в yarik_gun.gd)

func vm_config() -> Dictionary:
	var grip_at := Vector3(0.04, -0.12, 0.145)       # где лежат ладони, в осях оружия
	var rot := Basis(Vector3.UP, PI)
	return {
		"path": FP_PATH, "scale": 1.0, "yaw": PI, "origin_bone": "rif_0",
		"hip": Vector3(0.03, -0.07, -0.42), "aim": Vector3(0.0, -0.03, -0.40),
		"hide_mesh": ["xd_frame"],
		"muzzle": grip_at + rot * Vector3(0.0, 0.115, -0.208) * PM_SCALE,
		"roles": {"idle": "Armature|FPS_Pistol_Idle", "walk": "Armature|FPS_Pistol_Walk", "run": "Armature|FPS_Pistol_Walk",
			"shot": "Armature|FPS_Pistol_Fire", "reload": "Armature|FPS_Pistol_Reload_easy", "reload_full": "Armature|FPS_Pistol_Reload_full"},
		"loops": ["idle", "walk", "run"],
		"attach": {"path": PM_PATH, "bone": "Rif_059", "rot": Vector3(0, PI, 0), "scale": PM_SCALE,
			"pos": grip_at - rot * PM_GRIP * PM_SCALE, "hide": ["silen", "oboima", "bulet", "bot_spring"]},
	}

func shot_speed() -> float: return 1.0

func arms_config() -> Dictionary:
	return {} if vm else {"right": [Vector3(0.0, -0.05, 0.05), Vector3(0.1, -0.3, 0.3)], "left": [Vector3(0.0, -0.06, 0.02), Vector3(-0.2, -0.3, 0.3)]}

func build_model() -> void:
	if build_vm(): return
	var steel := mat(Color(0.07, 0.075, 0.08), 0.4, 0.8)
	var g := Node3D.new(); model.add_child(g)
	box(g, Vector3(0.03, 0.04, 0.17), Vector3(0, 0.02, -0.08), steel)               # затвор
	box(g, Vector3(0.028, 0.09, 0.04), Vector3(0, -0.04, 0.0), steel, Vector3(-0.25, 0, 0))   # рукоять
	muzzle = Node3D.new(); muzzle.position = Vector3(0, 0.02, -0.18); g.add_child(muzzle)

func view_angle(z: float) -> float: return 62.0 - 10.0 * z

func trigger() -> void: _try_fire()

func _physics_process(dt: float) -> void:
	delay -= dt

func _process(dt: float) -> void:
	super(dt)
	if ammo.step(dt / Engine.time_scale): Sfx.play("metal", -14.0)   # магазин встал (звук-заглушка)

## R: сменить магазин. Пустой магазин — длинная анимация (затвор на спуск), иначе короткая.
func reload() -> void:
	if not ammo.can_reload() or draw_t < 0.6: return
	var role := "reload_full" if ammo.mag <= 0 and vm and vm.has_role("reload_full") else "reload"
	var len: float = vm.play_once(role) if vm else 0.0
	if len <= 0.0:
		len = 1.6
		start_work(len, Vector3(0.0, -0.1, 0.05), Vector3(0.6, 0.0, 0.3))
	ammo.start(len * 0.92)
	Sfx.play("metal", -18.0)

func on_holster() -> void:
	super()
	ammo.cancel()

func ammo_text() -> String: return ammo.text()
func ammo_low() -> bool: return ammo.low() or ammo.reloading()
func ammo_name() -> String: return "ПМ"

func _has_round() -> bool:
	if ammo.reloading(): return false
	if ammo.mag > 0: return true
	if ammo.reserve > 0: reload()
	else:
		delay = 0.4
		Sfx.play("metal", -24.0)
	return false

func _try_fire() -> void:
	if delay > 0.0 or draw_t < 0.6: return
	if not _has_round(): return
	ammo.take()
	delay = DELAY
	var b: Basis = player.cam.global_transform.basis
	var a := randf() * TAU; var r: float = sqrt(randf()) * SPREAD * (1.0 - 0.4 * player.zoom)
	var dir := (aim_dir() + b.x * cos(a) * r + b.y * sin(a) * r).normalized()
	Ballistics.fire(player.cam.global_position + b.y * -0.04, dir * SPEED, 9.8, 0.12, 30.0, "rifle", false)
	kick = 1.0
	player.pitch = clampf(player.pitch + 0.006, -1.46, 1.43)
	recoil_view(0.004, 0.008)
	flash()
	eject_shell(SHELL_PORT, 0.025, 0.0045)
	Sfx.shot(player.cam.global_position, "pistol")
