extends "res://scripts/weapons/viewmodel_weapon.gd"
## Пулемёт: 12.5 выстр/с, 235 м/с, разброс растёт с очередью, перегрев вместо
## перезарядки (52 выстрела до перегрева, остывание .32/с, блокировка 2.2 с).
## Параметры из kvartal-12 (CFG в модуле MG).

const RATE := 12.5
const SPEED := 235.0
const BASE_SPREAD := 0.004
const MAX_SPREAD := 0.028
const SPREAD_PER_SHOT := 0.0016
const HEAT_PER_SHOT := 1.0 / 52.0
const COOL_RATE := 0.32
const OVERHEAT_TIME := 2.2
const RECOIL_PITCH := 0.0052
const SHELL_PORT := Vector3(0.05, 0.035, -0.28)   # окно выброса гильз справа на коробе

signal overheated
var heat := 0.0
var overheat := 0.0
var spread := 0.0
var since_shot := 9.0
var cooldown := 0.0
var shots := 0
var steam: CPUParticles3D
var barrel_mat: StandardMaterial3D

func _init() -> void:
	id = "mg"
	smoke_puff = 3
	hip_pos = Vector3(0.17, -0.165, -0.27)
	aim_pos = Vector3(0.0, -0.075, -0.25)

## Модель: Sketchfab «PKM Machine Gun» (Li Zheng, CC BY 4.0). Нет файла — прежняя процедурная.
const MODEL_PATH := "res://assets/weapons/mg/pkm.glb"
const MODEL_SCALE := 0.075
const MODEL_OFFSET := Vector3(-0.018, -0.045, -0.535)
var heat_overlay: StandardMaterial3D

func arms_config() -> Dictionary:
	return {"right": [Vector3(0.0, -0.08, -0.28), Vector3(0.12, -0.3, 0.12)], "left": [Vector3(0.0, -0.04, -0.52), Vector3(-0.24, -0.26, -0.2)]}

## Руки: Sketchfab «FPS AK-74m animations» (Cransh, CC BY 4.0) — берём только руки и ход анимаций,
## вместо АК на ту же кость ставим ПКМ (assets/weapons/mg/pkm.glb).
const FP_PATH := "res://assets/weapons/ak/fp_ak74m.glb"

func vm_config() -> Dictionary:
	return {
		"path": FP_PATH, "scale": 0.5, "yaw": PI, "origin_bone": "rif_0",
		"hip": Vector3(0.15, -0.15, -0.50), "aim": Vector3(0.02, -0.04, -0.62),
		"hide": ["Object_97", "Object_99"],
		"muzzle": Vector3(-0.045, 0.009, -0.455),
		"roles": {"idle": "Rig|AK_Idle", "walk": "Rig|AK_Walk", "run": "Rig|AK_Walk",
			"draw": "Rig|AK_Draw", "shot": "Rig|AK_Shot", "reload": "Rig|AK_Reload"},
		"loops": ["idle", "walk", "run"],
		"attach": {"path": MODEL_PATH, "bone": "Rif_059", "pos": Vector3(-0.045, -0.10, -0.04), "rot": Vector3(0, PI, 0), "scale": MODEL_SCALE},
	}

func build_model() -> void:
	if build_vm():
		barrel_mat = mat(Color(0.08, 0.08, 0.085), 0.35, 0.8)
		_finish_glb(vm.attached, model)
		return
	if ResourceLoader.exists(MODEL_PATH):
		_build_glb()
		return
	var steel := mat(Color(0.07, 0.075, 0.08), 0.4, 0.8)
	var black := mat(Color(0.03, 0.03, 0.03), 0.6, 0.2)
	var olive := mat(Color(0.16, 0.17, 0.12), 0.7)
	barrel_mat = mat(Color(0.08, 0.08, 0.085), 0.35, 0.8)
	barrel_mat.emission_enabled = true; barrel_mat.emission = Color(1.0, 0.25, 0.05)
	barrel_mat.emission_energy_multiplier = 0.0
	var g := Node3D.new(); model.add_child(g)
	g.position = Vector3(0, 0, -0.22); g.scale = Vector3.ONE * 0.85
	box(g, Vector3(0.07, 0.1, 0.42), Vector3(0, 0.0, 0.0), steel)              # короб
	box(g, Vector3(0.05, 0.12, 0.26), Vector3(0, -0.04, 0.32), black)          # приклад
	box(g, Vector3(0.035, 0.1, 0.05), Vector3(0, -0.1, 0.12), black, Vector3(-0.3, 0, 0))  # рукоять
	box(g, Vector3(0.11, 0.1, 0.12), Vector3(-0.08, -0.03, -0.02), olive)      # коробка с лентой
	box(g, Vector3(0.08, 0.05, 0.2), Vector3(0, 0.07, -0.02), steel)           # крышка
	cyl(g, 0.016, 0.7, Vector3(0, 0.0, -0.55), barrel_mat, 0.018)              # ствол
	cyl(g, 0.026, 0.1, Vector3(0, 0.0, -0.93), black)                          # пламегаситель
	box(g, Vector3(0.012, 0.05, 0.012), Vector3(0, 0.045, -0.85), steel)        # мушка
	box(g, Vector3(0.008, 0.18, 0.012), Vector3(0.03, -0.1, -0.7), steel, Vector3(0.4, 0, 0.15))   # сошки
	box(g, Vector3(0.008, 0.18, 0.012), Vector3(-0.03, -0.1, -0.7), steel, Vector3(0.4, 0, -0.15))
	muzzle = Node3D.new(); muzzle.position = Vector3(0, 0.0, -0.99); g.add_child(muzzle)
	steam = CPUParticles3D.new()
	steam.amount = 24; steam.lifetime = 1.2; steam.emitting = false
	steam.direction = Vector3.UP; steam.spread = 20; steam.initial_velocity_min = 0.2; steam.initial_velocity_max = 0.5
	steam.gravity = Vector3(0, 0.3, 0)
	var sm := StandardMaterial3D.new(); sm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	sm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; sm.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	sm.albedo_color = Color(0.8, 0.8, 0.8, 0.18); sm.vertex_color_use_as_albedo = true
	var q := QuadMesh.new(); q.size = Vector2(0.08, 0.08); q.material = sm
	steam.mesh = q
	steam.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX; steam.emission_box_extents = Vector3(0.01, 0.01, 0.3)
	steam.position = Vector3(0, 0.02, -0.55)
	steam.local_coords = false
	g.add_child(steam)

func _build_glb() -> void:
	barrel_mat = mat(Color(0.08, 0.08, 0.085), 0.35, 0.8)
	var g := Node3D.new(); model.add_child(g)
	var m: Node3D = (load(MODEL_PATH) as PackedScene).instantiate()
	m.scale = Vector3.ONE * MODEL_SCALE
	m.rotation.y = PI            # у модели ствол по +Z, у нас вперёд −Z
	m.position = MODEL_OFFSET
	g.add_child(m)
	_finish_glb(m, g)

## Перегрев, материалы, дуло и пар: общее для модели на столе и ПКМ в анимированных руках.
func _finish_glb(m: Node3D, g: Node3D) -> void:
	# перегрев: тёплая подсветка поверх корпуса, прозрачность растёт с нагревом
	heat_overlay = StandardMaterial3D.new()
	heat_overlay.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	heat_overlay.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	heat_overlay.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	heat_overlay.albedo_color = Color(1.0, 0.25, 0.05, 0.0)
	for mi in m.find_children("*", "MeshInstance3D", true, false):
		var inst := mi as MeshInstance3D
		inst.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		inst.material_overlay = heat_overlay
		# Материалы из spec-gloss конвертируются в почти чёрный металл: приглушаем металличность
		for i in inst.mesh.get_surface_count():
			var bm := inst.get_active_material(i) as BaseMaterial3D
			if bm:
				var d: BaseMaterial3D = bm.duplicate()
				d.metallic = minf(d.metallic, 0.25)
				d.roughness = maxf(d.roughness, 0.55)
				inst.set_surface_override_material(i, d)
	if muzzle == null:
		muzzle = Node3D.new(); muzzle.position = Vector3(0, 0.064, -0.95); g.add_child(muzzle)
	steam = CPUParticles3D.new()
	steam.amount = 24; steam.lifetime = 1.2; steam.emitting = false
	steam.direction = Vector3.UP; steam.spread = 20; steam.initial_velocity_min = 0.2; steam.initial_velocity_max = 0.5
	steam.gravity = Vector3(0, 0.3, 0)
	var sm := StandardMaterial3D.new(); sm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	sm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; sm.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	sm.albedo_color = Color(0.8, 0.8, 0.8, 0.18); sm.vertex_color_use_as_albedo = true
	var q := QuadMesh.new(); q.size = Vector2(0.08, 0.08); q.material = sm
	steam.mesh = q
	steam.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX; steam.emission_box_extents = Vector3(0.01, 0.01, 0.3)
	steam.position = Vector3(0, 0.09, -0.55)
	steam.local_coords = false
	g.add_child(steam)

func view_angle(z: float) -> float: return 62.0 - 14.0 * z

func trigger() -> void: pass  # очередь идёт в hold()

func hold() -> void:
	if overheat > 0.0 or draw_t < 0.75: return
	while cooldown <= 0.0:
		_fire_one()
		cooldown += 1.0 / RATE
		if overheat > 0.0: break

func _physics_process(dt: float) -> void:
	cooldown = max(cooldown - dt, -1.0 / RATE) if player and player.held else max(cooldown - dt, 0.0)
	since_shot += dt
	if not (player and player.held): spread = max(0.0, spread - dt * 0.08)
	var cool := COOL_RATE * (1.4 if overheat > 0.0 else 1.0) if since_shot > 0.25 else 0.0
	heat = max(0.0, heat - cool * dt)
	if overheat > 0.0:
		overheat -= dt
		if overheat <= 0.0: heat = min(heat, 0.55)
	barrel_mat.emission_energy_multiplier = max(0.0, heat - 0.45) * 5.0
	if heat_overlay: heat_overlay.albedo_color.a = clampf((heat - 0.45) * 0.5, 0.0, 0.3)
	steam.emitting = heat > 0.6 and visible

func _fire_one() -> void:
	var cr: float = player.crouch
	var sp: float = (BASE_SPREAD + spread) * (1.0 - 0.35 * cr) * (1.0 - 0.4 * player.zoom)
	var dir := aim_dir()
	var b: Basis = player.cam.global_transform.basis
	var a := randf() * TAU; var r: float = sqrt(randf()) * sp
	dir = (dir + b.x * cos(a) * r + b.y * sin(a) * r).normalized()
	shots += 1
	Ballistics.fire(player.cam.global_position + b.y * -0.05, dir * SPEED, 9.8, 0.13, 34.0, "mg", shots % 3 == 0)
	spread = min(MAX_SPREAD, spread + SPREAD_PER_SHOT)
	player.pitch = clamp(player.pitch + RECOIL_PITCH * (1.0 - 0.35 * cr) * randf_range(0.7, 1.3), -1.46, 1.43)
	player.yaw += randf_range(-1.0, 1.0) * 0.0018
	kick = min(1.2, kick + 0.45)
	recoil_view(0.0012, 0.0016 + 0.0018 * spread / MAX_SPREAD)
	flash()
	eject_shell(SHELL_PORT)
	Sfx.shot(player.cam.global_position, "mg")
	since_shot = 0.0
	heat = min(1.0, heat + HEAT_PER_SHOT)
	if heat >= 1.0:
		overheat = OVERHEAT_TIME
		overheated.emit()
		Sfx.play("water", -8.0)
