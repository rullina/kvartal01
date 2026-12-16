extends Node3D
## Пистолет Ярика (поток «Ярик»). Ярик — птица, поэтому ПМ лежит в правом «крыле».
## Сам выбирает цель (ППС, SWAT, при необходимости вертолёт), поворачивается, выставляет
## крыло, стреляет очередями одной рукой с отдачей, меняет магазин. Пули летят через Ballistics
## (source "yarik"), попадают в хитбоксы людей и убивают так же, как пули игрока.
## Подключение: YarikGun.attach(yarik) → узел-пистолет, yarik.gun. Подробности — README потока.

signal fired(target)
signal killed(target)
signal reloaded

const MODEL_PATH := "res://assets/weapons/pistol/pm.glb"
const DAMAGE := 36.0          # ППС (100 hp): 3 в корпус или 1 в голову; SWAT (300 hp, плита ×0.75): ~12
const SPEED := 330.0
const GRAVITY := 6.0
const DRAG := 0.08
const MAG := 8
const RELOAD_TIME := 1.45
const RANGE := 75.0
const MAX_YAW_ERR := 0.22

# --- настройки (меняются снаружи) ---
var enabled := true                    # сам ищет и бьёт цели
var target_groups: Array[String] = ["swat", "police"]
var accuracy := 1.0                    # 1 штатно, <1 мажет больше, >1 точнее
var pause_scale := 1.0                 # множитель пауз между очередями (<1 — стреляет чаще)
var needs_los := true                  # требовать прямую видимость (стёкла не мешают)
var forced_target: Node3D = null       # принудительная цель (например вертолёт)
var body_turn := true                  # true: разворачивает корпус на цель; false (бег): только крыло в секторе ±50°

var yarik: Node3D
var model: Node3D
var muzzle: Marker3D
var slide: Node3D
var slide_rest := Vector3.ZERO
var ammo := MAG
var target: Node3D = null
var kills := 0
var hits := 0
var shots := 0

var _cd := 0.0
var _burst := 0
var _rest := 0.4
var _scan_t := 0.0
var _no_target_t := 9.0
var _reload_t := 0.0
var _flash: Node3D
var _flash_light: OmniLight3D
var _flash_t := 0.0
var _smoke: CPUParticles3D
var _case: CPUParticles3D
var _slide_kick := 0.0
var _rng := RandomNumberGenerator.new()
static var _ftex: Texture2D

static func attach(y: Node3D) -> Node3D:
	var g: Node3D = (load("res://scripts/yarik/yarik_gun.gd") as GDScript).new()
	g.name = "YarikGun"
	y.add_child(g)
	g.yarik = y
	y.set("gun", g)
	g._mount()
	return g

func _ready() -> void:
	_rng.randomize()
	add_to_group("yarik_gun")
	if not Ballistics.hit_landed.is_connected(_on_hit):
		Ballistics.hit_landed.connect(_on_hit)

func _exit_tree() -> void:
	if Ballistics.hit_landed.is_connected(_on_hit): Ballistics.hit_landed.disconnect(_on_hit)

# ---------------------------------------------------------------- модель
## Крепит пистолет на «кисть» yarik.hand (конец правого крыла wings[1]): ствол вдоль крыла (−Y крыла).
func _mount() -> void:
	model = Node3D.new(); model.name = "Pistol"
	(yarik.get("hand") as Node3D).add_child(model)
	model.rotation = Vector3(-PI * 0.5, 0, PI)     # ствол из −Z модели в −Y крыла, верх пистолета вверх при вытянутом крыле
	_build_model()
	_build_fx()

func _build_model() -> void:
	if ResourceLoader.exists(MODEL_PATH):
		var scn := load(MODEL_PATH) as PackedScene
		var inst := scn.instantiate() as Node3D
		model.add_child(inst)
		for n in inst.find_children("*", "Node3D", true, false):
			var nm := n.name.to_lower()
			if "silen" in nm or "oboima" in nm or "bulet" in nm or "bot_spring" in nm:
				n.visible = false      # в файле лежат глушитель и патроны рядом с пистолетом
		_fit_glb(inst)
	else:
		_build_procedural()
	for mi in model.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON

## Подгонка модели Sketchfab «Pistol Makarov PM»: в файле ствол смотрит в +Z, пистолет лежит
## в точке (−0.085, 0.1, −0.03), длина 0.27 м (в 1.7 раза больше настоящего ПМ). Разворот на 180° вокруг Y,
## масштаб 0.7, хват (рукоять) в начале координат узла Pistol.
const GLB_SCALE := 0.95
const GLB_GRIP := Vector3(-0.085, 0.06, -0.10)      # центр рукояти в осях файла

func _fit_glb(inst: Node3D) -> void:
	inst.scale = Vector3.ONE * GLB_SCALE
	inst.rotation = Vector3(0, PI, 0)
	inst.position = -(Basis(Vector3.UP, PI) * GLB_GRIP) * GLB_SCALE
	muzzle = Marker3D.new(); muzzle.name = "Muzzle"
	model.add_child(muzzle)
	muzzle.position = Vector3(0, 0.109, -0.198)
	slide = null

func _build_procedural() -> void:
	var steel := _mat(Color(0.06, 0.065, 0.07), 0.35, 0.85)
	var grip := _mat(Color(0.1, 0.07, 0.05), 0.7, 0.0)
	var frame := Node3D.new(); model.add_child(frame)
	_box(frame, Vector3(0.026, 0.03, 0.12), Vector3(0, 0.0, -0.06), steel)          # затвор-кожух
	slide = frame
	_box(model, Vector3(0.024, 0.026, 0.1), Vector3(0, -0.026, -0.05), steel)       # рамка
	_box(model, Vector3(0.028, 0.095, 0.045), Vector3(0, -0.07, 0.01), grip, Vector3(0.25, 0, 0))  # рукоять
	_box(model, Vector3(0.01, 0.008, 0.045), Vector3(0, -0.045, -0.07), steel)      # скоба
	_box(model, Vector3(0.006, 0.012, 0.008), Vector3(0, 0.02, -0.12), steel)       # мушка
	muzzle = Marker3D.new(); muzzle.name = "Muzzle"; model.add_child(muzzle)
	muzzle.position = Vector3(0, 0.0, -0.125)

static func _mat(c: Color, rough: float, metal: float) -> StandardMaterial3D:
	var m := StandardMaterial3D.new(); m.albedo_color = c; m.roughness = rough; m.metallic = metal
	return m

func _box(p: Node3D, size: Vector3, pos: Vector3, m: Material, rot := Vector3.ZERO) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size
	mi.mesh = bm; mi.material_override = m; mi.position = pos; mi.rotation = rot
	p.add_child(mi); return mi

func _build_fx() -> void:
	var fm := StandardMaterial3D.new()
	fm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	fm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	fm.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	fm.albedo_color = Color(1.0, 0.78, 0.4)
	fm.albedo_texture = _flash_tex()
	fm.cull_mode = BaseMaterial3D.CULL_DISABLED
	_flash = Node3D.new(); _flash.visible = false; muzzle.add_child(_flash)
	for r in [0.0, PI / 2]:
		var q := MeshInstance3D.new(); var qm := QuadMesh.new(); qm.size = Vector2(0.11, 0.26)
		q.mesh = qm; q.material_override = fm; q.rotation = Vector3(PI / 2, 0, r); q.position.z = -0.09
		q.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		_flash.add_child(q)
	_flash_light = OmniLight3D.new()
	_flash_light.light_color = Color(1.0, 0.72, 0.38); _flash_light.light_energy = 0.0
	_flash_light.omni_range = 6.0; _flash_light.shadow_enabled = false
	muzzle.add_child(_flash_light)
	# дымок
	_smoke = CPUParticles3D.new(); _smoke.one_shot = true; _smoke.emitting = false
	_smoke.amount = 5; _smoke.lifetime = 0.9; _smoke.explosiveness = 0.9
	_smoke.direction = Vector3(0, 0, -1); _smoke.spread = 25
	_smoke.initial_velocity_min = 0.3; _smoke.initial_velocity_max = 0.9
	_smoke.gravity = Vector3(0, 0.25, 0)
	var sm := QuadMesh.new(); sm.size = Vector2(0.1, 0.1)
	var smat := StandardMaterial3D.new()
	smat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	smat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	smat.vertex_color_use_as_albedo = true
	smat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	smat.albedo_color = Color(0.7, 0.7, 0.72, 0.35)
	sm.material = smat; _smoke.mesh = sm
	_smoke.scale_amount_min = 0.5; _smoke.scale_amount_max = 1.3
	var grad := Gradient.new()
	grad.set_color(0, Color(0.75, 0.75, 0.78, 0.4)); grad.set_color(1, Color(0.75, 0.75, 0.78, 0.0))
	_smoke.color_ramp = grad
	_smoke.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	muzzle.add_child(_smoke)
	# гильза: одна частица вбок-вверх
	_case = CPUParticles3D.new(); _case.one_shot = true; _case.emitting = false
	_case.amount = 1; _case.lifetime = 0.8; _case.explosiveness = 1.0
	_case.direction = Vector3(1, 1, 0.4); _case.spread = 18
	_case.initial_velocity_min = 2.0; _case.initial_velocity_max = 3.2
	_case.gravity = Vector3(0, -9.8, 0)
	_case.angular_velocity_min = 300; _case.angular_velocity_max = 700
	var cm := BoxMesh.new(); cm.size = Vector3(0.006, 0.006, 0.018)
	var cmat := _mat(Color(0.85, 0.65, 0.2), 0.3, 0.9); cm.material = cmat
	_case.mesh = cm
	_case.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	model.add_child(_case); _case.position = Vector3(0.012, 0.012, -0.04)

static func _flash_tex() -> Texture2D:
	if _ftex: return _ftex
	var s := 64
	var img := Image.create(s, s, false, Image.FORMAT_RGBA8)
	for y in s:
		for x in s:
			var p := Vector2((x + 0.5) / s * 2.0 - 1.0, (y + 0.5) / s * 2.0 - 1.0)
			var a: float = clamp(1.0 - (abs(p.x) * 2.2 + p.length() * 0.6), 0.0, 1.0)
			img.set_pixel(x, y, Color(1, 1, 1, a * a))
	_ftex = ImageTexture.create_from_image(img)
	return _ftex

# ---------------------------------------------------------------- публичный API
## Целиться в точку (без стрельбы): поворот корпуса и крыла.
func aim_at_point(p: Vector3, weight := 1.0) -> void:
	var d := p - _origin()
	_apply_aim(d, weight)

## Выстрел в точку/цель сейчас (если можно). Возвращает true, если выстрел произошёл.
func fire_at(p: Vector3, tgt: Node3D = null, vel := Vector3.ZERO) -> bool:
	if _reload_t > 0.0 or ammo <= 0: return false
	var d := p - _origin()
	_apply_aim(d, 1.0)
	_shoot(p, tgt, vel)
	return true

## Принудительно опустить пистолет (в кармане/у бедра).
func lower() -> void:
	forced_target = null; target = null
	_burst = 0

func is_aiming() -> bool: return target != null and is_instance_valid(target)

func is_reloading() -> bool: return _reload_t > 0.0

# ---------------------------------------------------------------- внутреннее
func _origin() -> Vector3:
	return muzzle.global_position if muzzle else yarik.global_position + Vector3(0, 0.74, 0)

## Корпус (если body_turn) и крыло наводятся на цель; крыло опережает корпус.
func _apply_aim(d: Vector3, weight: float) -> void:
	var flat := Vector2(d.x, d.z)
	if flat.length() > 0.05:
		var want := atan2(d.x, d.z)
		var off := wrapf(want - yarik.rotation.y, -PI, PI)
		if body_turn:
			yarik.target_yaw = want
			yarik.yaw_lock = true
		yarik.arm_yaw = lerp(yarik.arm_yaw, clamp(off, -0.9, 0.9), 0.5)
	var elev := atan2(d.y, max(flat.length(), 0.3))
	yarik.arm_elev = clamp(elev, -0.9, 1.0)
	yarik.arm_aim = move_toward(yarik.arm_aim, weight, get_physics_process_delta_time() * 6.0)

func _yaw_offset(d: Vector3) -> float:
	return abs(wrapf(atan2(d.x, d.z) - yarik.rotation.y, -PI, PI))

func _physics_process(dt: float) -> void:
	if yarik == null: return
	_cd = max(0.0, _cd - dt)
	_rest = max(0.0, _rest - dt)
	_scan_t -= dt
	# вспышка и затвор
	if _flash_t > 0.0:
		_flash_t -= dt
		if _flash_t <= 0.0:
			_flash.visible = false; _flash_light.light_energy = 0.0
	_slide_kick = max(0.0, _slide_kick - dt * 9.0)
	if slide: slide.position.z = slide_rest.z + 0.03 * _slide_kick
	# перезарядка
	if _reload_t > 0.0:
		_reload_t -= dt
		yarik.arm_elev = lerp(yarik.arm_elev, -1.1, min(1.0, dt * 8.0))
		yarik.arm_aim = move_toward(yarik.arm_aim, 0.8, dt * 6.0)
		if _reload_t <= 0.0:
			ammo = MAG; reloaded.emit()
			Sfx.play_at("pickup", yarik.global_position, -14.0)
		return
	if not enabled and forced_target == null:
		_relax(dt)
		return
	if _scan_t <= 0.0 or (target and not _valid(target)):
		_scan_t = 0.18
		target = _pick()
	if target == null:
		_no_target_t += dt
		_burst = 0
		_relax(dt)
		return
	_no_target_t = 0.0
	var tp := _target_point(target)
	var d := tp - _origin()
	_apply_aim(d, 1.0)
	var err := _yaw_offset(d)
	var lim := MAX_YAW_ERR if body_turn else 0.9
	if yarik.arm_aim < 0.9 or err > lim or _cd > 0.0 or _rest > 0.0: return
	if ammo <= 0:
		_reload_t = RELOAD_TIME; return
	if _burst <= 0: _burst = _rng.randi_range(2, 4)
	_shoot(tp, target, _target_velocity(target))
	_burst -= 1
	if _burst <= 0:
		_rest = _rng.randf_range(0.55, 1.5) * pause_scale
	else:
		_cd = _rng.randf_range(0.2, 0.36)

func _relax(dt: float) -> void:
	# нет цели: пистолет у бедра стволом вниз-вперёд, через пару секунд разворот снова свободный
	yarik.arm_elev = lerp(yarik.arm_elev, -0.85, min(1.0, dt * 4.0))
	var w := 0.55 if _no_target_t < 3.0 else 0.0
	yarik.arm_aim = move_toward(yarik.arm_aim, w, dt * 3.0)
	yarik.arm_yaw = lerp(yarik.arm_yaw, 0.0, min(1.0, dt * 6.0))
	if _no_target_t > 1.2 and body_turn: yarik.yaw_lock = false

func _valid(n: Node3D) -> bool:
	if not is_instance_valid(n): return false
	var a = n.get("alive")
	if a != null and not a: return false
	var st = n.get("state")
	if st != null and str(st) == "down": return false
	return n.global_position.distance_to(yarik.global_position) < RANGE * 1.15

func _target_point(n: Node3D) -> Vector3:
	if n.has_method("_aim_point"): return n.call("_aim_point", n)
	return n.global_position + Vector3(0, 1.1, 0)

func _target_velocity(n: Node3D) -> Vector3:
	var v = n.get("velocity")
	return v if v is Vector3 else Vector3.ZERO

func _pick() -> Node3D:
	if forced_target and is_instance_valid(forced_target): return forced_target
	var best: Node3D = null
	var best_d := RANGE
	var o := _origin()
	for g in target_groups:
		for n in get_tree().get_nodes_in_group(g):
			if not (n is Node3D) or not _valid(n): continue
			var d := (n as Node3D).global_position.distance_to(yarik.global_position)
			if d >= best_d: continue
			if needs_los and not _los(o, _target_point(n), n): continue
			best = n; best_d = d
	return best

## Прямая видимость: стёкла окон не мешают (пуля их выбьет), всё остальное закрывает.
func _los(from: Vector3, to: Vector3, tgt: Node3D) -> bool:
	var space := get_world_3d().direct_space_state
	var ex: Array[RID] = []
	var player := get_tree().get_first_node_in_group("player")
	if player is CollisionObject3D: ex.append((player as CollisionObject3D).get_rid())
	var a := from
	for i in 4:
		var q := PhysicsRayQueryParameters3D.create(a, to, 1)
		q.exclude = ex
		var r := space.intersect_ray(q)
		if r.is_empty() or (r.position as Vector3).distance_to(to) < 0.6: return true
		var c = r.collider
		if c is Node and (c.get_script() != null and "broken" in c and "shatter" in c):
			if c.get("broken"): ex.append((c as CollisionObject3D).get_rid())
			a = r.position + (to - a).normalized() * 0.05
			ex.append((c as CollisionObject3D).get_rid())
			continue
		return false
	return false

func _shoot(tp: Vector3, tgt: Node3D, tvel: Vector3) -> void:
	ammo -= 1; shots += 1
	var o := _origin()
	var dist := o.distance_to(tp)
	# упреждение на скорость цели, поправка на падение пули
	var tt := dist / SPEED
	var aim := tp + tvel * tt + Vector3(0, 0.5 * GRAVITY * tt * tt, 0)
	var dir := (aim - o).normalized()
	# разброс: растёт с дистанцией, в очереди хуже
	var sigma: float = (0.011 + dist * 0.00045) / max(accuracy, 0.2)
	if _burst > 0 and _burst < 3: sigma *= 1.25
	var perp := dir.cross(Vector3.UP)
	if perp.length() < 0.01: perp = Vector3.RIGHT
	perp = perp.normalized()
	var up := perp.cross(dir).normalized()
	dir = (dir + perp * _gauss() * sigma + up * _gauss() * sigma).normalized()
	Ballistics.fire(o, dir * SPEED, GRAVITY, DRAG, DAMAGE, "yarik", true)
	Sfx.shot(o, "pistol")
	yarik.recoil = 1.0
	_slide_kick = 1.0
	_flash.visible = true; _flash.rotation.z = _rng.randf() * TAU
	_flash_light.light_energy = 3.2; _flash_t = 0.055
	_smoke.restart(); _smoke.emitting = true
	_case.restart(); _case.emitting = true
	fired.emit(tgt)

func _gauss() -> float:
	return (_rng.randf() + _rng.randf() + _rng.randf() - 1.5) * 1.6

func _on_hit(info: Dictionary) -> void:
	if info.get("source", "") != "yarik": return
	var c = info.get("collider")
	if c is PhysicalBone3D and info.get("is_target", false):
		hits += 1
		var a = c.get("actor")
		if a and a.get("alive") == false:
			kills += 1; killed.emit(a)
