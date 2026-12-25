class_name SchoolDoorLeaf
extends StaticBody3D
## Створка двери кабинета в коридоре 2 этажа (ставится сценой забега). Дырявится от пуль, выбивается
## очередью или взрывом и улетает как RigidBody. Сначала закрыта. Игрок открывает и закрывает её клавишей E,
## бойцы и Ярик открывают на ходу (см. door_use.gd): створка плавно (разгон и торможение) поворачивается на петлях
## и откидывается от того, кто открыл.
const OPEN_ANGLE := deg_to_rad(105.0)
const SWING_TIME_OPEN := 0.8    # с на полный поворот на 105°
const SWING_TIME_CLOSE := 0.65
const GHOST_LAYER := 1 << 9     # слой распахнутой створки: ничего не толкает, но луч F её находит
var hp := 160.0
var knocked := false
var width := 1.0
var height := 2.15
var basis_w := Basis()
var mi: MeshInstance3D
var closed_xf := Transform3D()
var hinge := Vector3.ZERO       # мировая точка петель (край створки со стороны −X)
var angle := 0.0                # текущий угол поворота вокруг петель
var target := 0.0
var _from := 0.0                # угол в начале текущего движения
var _t := 1.0                   # прогресс движения 0..1 (1 — стоит)
var _dur := 0.7

## glass = true: полотно входной двери (рама и стекло); петли у −X локально, правую створку пары ставят с развёрнутым на 180° базисом.
static func make(pos: Vector3, b: Basis, w: float, h: float, glass := false) -> SchoolDoorLeaf:
	var d := SchoolDoorLeaf.new()
	d.width = w - 0.04; d.height = h - 0.03; d.basis_w = b
	d.collision_layer = 1; d.collision_mask = 0
	d.add_to_group("school_door")
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(d.width, d.height, 0.05); cs.shape = sh
	d.add_child(cs)
	if glass:
		d._glass_look()
	else:
		d.mi = MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = sh.size; d.mi.mesh = bm
		var m := StandardMaterial3D.new(); m.albedo_color = Color(0.72, 0.62, 0.48); m.roughness = 0.75
		d.mi.material_override = m
		d.add_child(d.mi)
		var knob := MeshInstance3D.new(); var kb := BoxMesh.new(); kb.size = Vector3(0.08, 0.04, 0.12); knob.mesh = kb
		var km := StandardMaterial3D.new(); km.albedo_color = Color(0.7, 0.7, 0.68); km.metallic = 0.8; knob.material_override = km
		knob.position = Vector3(d.width * 0.5 - 0.1, -0.1, 0.0)
		d.add_child(knob)
	d.transform = Transform3D(b, pos + Vector3(0, h * 0.5, 0))
	d.closed_xf = d.transform
	d.hinge = d.closed_xf * Vector3(-d.width * 0.5, 0.0, 0.0)
	return d

## Входная дверь: тёмная рама (низ глухой, верх и стойки) и стекло. Рама и ручка — MeshInstance3D детей, при выбивании летят вместе.
func _glass_look() -> void:
	var frame := StandardMaterial3D.new(); frame.albedo_color = Color(0.42, 0.5, 0.53); frame.metallic = 0.5; frame.roughness = 0.5
	var pane := StandardMaterial3D.new(); pane.albedo_color = Color(0.3, 0.38, 0.42, 0.18)
	pane.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; pane.roughness = 0.1; pane.cull_mode = BaseMaterial3D.CULL_DISABLED
	mi = _part(Vector3(width - 0.16, height * 0.54, 0.01), Vector3(0, height * 0.17, 0), pane)
	_part(Vector3(width, height * 0.4, 0.05), Vector3(0, -height * 0.3, 0), frame)
	_part(Vector3(width, height * 0.06, 0.05), Vector3(0, height * 0.47, 0), frame)
	_part(Vector3(0.08, height * 0.54, 0.05), Vector3(width * 0.5 - 0.04, height * 0.17, 0), frame)
	_part(Vector3(0.08, height * 0.54, 0.05), Vector3(-width * 0.5 + 0.04, height * 0.17, 0), frame)
	var bar := StandardMaterial3D.new(); bar.albedo_color = Color(0.75, 0.75, 0.72); bar.metallic = 0.8; bar.roughness = 0.3
	_part(Vector3(0.03, 0.35, 0.03), Vector3(width * 0.5 - 0.14, -0.1, 0.08), bar)

func _part(size: Vector3, at: Vector3, mat: Material) -> MeshInstance3D:
	var m := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size; m.mesh = bm
	m.material_override = mat; m.position = at
	add_child(m)
	return m

func _ready() -> void:
	DoorUse.ensure(get_tree())

func is_open() -> bool: return absf(target) > 0.01
func is_moving() -> bool: return _t < 1.0 or absf(angle - target) > 0.002

## Повернуть створку на петлях: transform = поворот вокруг вертикали через точку петель · закрытое положение.
func set_angle(a: float) -> void:
	angle = a
	var rot := Transform3D(Basis(Vector3.UP, a), hinge) * Transform3D(Basis.IDENTITY, -hinge)
	global_transform = rot * closed_xf

## Сразу открыть/закрыть без звука и анимации (начальное состояние при постройке школы).
func open_now(from: Vector3) -> void:
	var n := closed_xf.basis.z
	target = OPEN_ANGLE if n.dot(from - hinge) > 0.0 else -OPEN_ANGLE
	_t = 1.0
	set_angle(target)
	_update_layer()

func close_now() -> void:
	target = 0.0
	_t = 1.0
	set_angle(0.0)
	_update_layer()

## Закрытая и движущаяся створка твёрдая (слой 1). Распахнутая «призрак» (слой GHOST_LAYER): ИИ без навигации по школе
## ходит по прямой и застревал бы на ней, а игрок проходит вплотную к косяку.
func _update_layer() -> void:
	collision_layer = GHOST_LAYER if (is_open() and not is_moving()) else 1

## Открыть или закрыть. from — откуда открывают: створка уходит на противоположную сторону от него.
func toggle(from: Vector3) -> void:
	if knocked: return
	collision_layer = 1
	if is_open():
		_go(0.0, SWING_TIME_CLOSE)
		Sfx.play_at("door_creak", global_position, -2.0)
	else:
		var n := closed_xf.basis.z
		var side := n.dot(from - hinge)
		_go(OPEN_ANGLE if side > 0.0 else -OPEN_ANGLE, SWING_TIME_OPEN)
		Sfx.play_at("door_open", global_position, -3.0)

## Начать плавное движение к углу a; время пропорционально оставшемуся пути.
func _go(a: float, full_time: float) -> void:
	_from = angle
	target = a
	_t = 0.0
	_dur = maxf(0.2, full_time * absf(a - angle) / OPEN_ANGLE)

## Открыть, если закрыта (для тех, кто идёт сквозь дверь: бойцы, Ярик). Закрытую рукой игрока не трогаем.
func open_for(from: Vector3) -> bool:
	if knocked or is_open() or is_moving(): return false
	toggle(from)
	return true

## Идущий из точки pos со скоростью v (в плоскости) через ближайшие ahead метров упрётся в эту створку.
func walker_ahead(pos: Vector3, v: Vector3, ahead: float) -> bool:
	var l := to_local(pos)
	if l.y < -height * 0.5 - 0.6 or l.y > height * 0.5 - 0.3: return false   # ноги идущего на этом этаже
	if absf(l.z) > ahead or absf(l.x) > width * 0.5 + 0.3: return false
	var lv := global_transform.basis.inverse() * v
	return l.z * lv.z < -0.05      # движется к плоскости створки

## Чтобы закрывающейся дверью не сдвинуть и не заклинить игрока: пока он в её полосе, створка стоит.
func _blocked() -> bool:
	for p in get_tree().get_nodes_in_group("player"):
		var l := to_local((p as Node3D).global_position + Vector3(0, 0.9, 0))
		if absf(l.z) < 0.5 and absf(l.x) < width * 0.5 + 0.1 and absf(l.y) < height * 0.5 + 0.1:
			return true
	return false

func _physics_process(dt: float) -> void:
	if knocked or _t >= 1.0: return                 # стоит (угол может задать внешний код, например тест)
	if target == 0.0 and _blocked(): return
	_t = minf(1.0, _t + dt / _dur)
	var k := _t * _t * _t * (_t * (_t * 6.0 - 15.0) + 10.0)       # smootherstep: мягкий старт и остановка
	set_angle(lerpf(_from, target, k))
	if _t >= 1.0:
		set_angle(target)
		if target == 0.0: Sfx.play_at("door_shut", global_position, -2.0)
		_update_layer()

func bullet_hit(info: Dictionary) -> bool:
	if knocked: return false
	hp -= float(info.get("damage", 30.0))
	var pos: Vector3 = info.get("position", global_position)
	_chips(pos, 6)
	if hp <= 0.0: knock_out((info.get("velocity", Vector3.ZERO) as Vector3).normalized())
	return false      # дырку и искры рисует Ballistics

func _chips(pos: Vector3, n: int) -> void:
	var ps := CPUParticles3D.new()
	ps.one_shot = true; ps.amount = n; ps.lifetime = 0.8; ps.explosiveness = 1.0
	ps.direction = Vector3.UP; ps.spread = 90.0
	ps.initial_velocity_min = 1.0; ps.initial_velocity_max = 4.0
	ps.gravity = Vector3(0, -9.0, 0); ps.angular_velocity_min = -500; ps.angular_velocity_max = 500
	var q := QuadMesh.new(); q.size = Vector2(0.07, 0.025)
	var m := StandardMaterial3D.new(); m.albedo_color = Color(0.75, 0.6, 0.4); m.cull_mode = BaseMaterial3D.CULL_DISABLED
	q.material = m; ps.mesh = q
	get_tree().current_scene.add_child(ps)
	ps.global_position = pos; ps.emitting = true
	get_tree().create_timer(1.2).timeout.connect(ps.queue_free)

## Выбить дверь: створка летит по dir (или по нормали к стене), падает в коридор.
func knock_out(dir := Vector3.ZERO) -> void:
	if knocked: return
	knocked = true
	set_physics_process(false)
	remove_from_group("school_door")
	if dir.length() < 0.1: dir = -basis_w.z * 1.0
	var rb := RigidBody3D.new(); rb.mass = 14.0; rb.collision_layer = 1; rb.collision_mask = 1
	rb.add_to_group("door_debris")
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(width, height, 0.05); cs.shape = sh; rb.add_child(cs)
	mi.reparent(rb)
	for c in get_children():
		if c is MeshInstance3D: c.reparent(rb)
	get_tree().current_scene.add_child(rb)
	rb.global_transform = global_transform
	rb.linear_velocity = Vector3(dir.x, 0.0, dir.z).normalized() * randf_range(5.0, 8.0) + Vector3(0, 1.5, 0)
	rb.angular_velocity = Vector3(randf_range(-2, 2), randf_range(-1, 1), randf_range(-3, 3))
	_chips(global_position, 24)
	Sfx.play_at("fence", global_position, 2.0)
	VehFx.shake(get_tree(), 0.15)
	get_tree().create_timer(40.0, false).timeout.connect(rb.queue_free)
	queue_free()
