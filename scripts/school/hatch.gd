class_name SchoolHatch
extends Node3D
## Люк с крыши западного крыла в коридор 2 этажа (у библиотеки).
## open(sec) / close(sec), сигнал opened. descend_path() — точки спуска для катсцены:
## край крыши у люка → над люком → по стремянке → пол коридора.

signal opened

const CENTER_XZ := Vector2(-18.95, -1.65)
const OPENING := Rect2(CENTER_XZ - Vector2(0.45, 0.45), Vector2(0.9, 0.9))

var lid_pivot: Node3D
var lid_body: StaticBody3D
var is_open := false
var _motion: Tween
var center := Vector3.ZERO     # центр проёма на уровне чердачного перекрытия
var roof_y := 9.02             # высота ската крыши над люком (kvartal-12: крыша x=−23, z=−4.5, h=8.5, r=1.64)
var curb_top := 9.4

func roof_height(x: float, z: float) -> float:
	var a := 5.52; var b := 7.02; var k := 4.6368
	var u: float = a - abs(x + 23.0); var v: float = b - abs(z + 4.5)
	if u < 0 or v < 0: return -INF
	return 8.5 + 1.64 * max(0.0, min(u / a, v / k))

func build(s: Node, bottom: Vector3) -> void:
	var kit: SchoolMeshKit = s.kit
	center = Vector3(bottom.x, s.TOP, bottom.z)
	roof_y = roof_height(bottom.x + 0.45, bottom.z)
	curb_top = roof_height(bottom.x - 0.45, bottom.z) + 0.3
	var steel := Color(0.3, 0.33, 0.34, 0.45)
	var rust := Color(0.45, 0.24, 0.15, 0.7)
	# шахта сквозь чердак и бортик над скатом
	var h0: float = s.C2
	var hh := curb_top - h0
	var x0 := bottom.x - 0.45; var x1 := bottom.x + 0.45; var z0 := bottom.z - 0.45; var z1 := bottom.z + 0.45
	var concrete := Color(0.62, 0.62, 0.6, 0.9)
	kit.box(Vector3(x0 - 0.06, h0 + hh * 0.5, bottom.z), Vector3(0.12, hh, 1.02), concrete)
	kit.box(Vector3(x1 + 0.06, h0 + hh * 0.5, bottom.z), Vector3(0.12, hh, 1.02), concrete)
	kit.box(Vector3(bottom.x, h0 + hh * 0.5, z0 - 0.06), Vector3(1.14, hh, 0.12), concrete)
	kit.box(Vector3(bottom.x, h0 + hh * 0.5, z1 + 0.06), Vector3(1.14, hh, 0.12), concrete)
	# оцинкованный фартук на бортике
	var trim := Color(0.55, 0.57, 0.58, 0.35)
	for side in [-1.0, 1.0]:
		kit.box(Vector3(bottom.x + side * 0.525, curb_top + 0.01, bottom.z), Vector3(0.15, 0.02, 1.2), trim)
		kit.box(Vector3(bottom.x, curb_top + 0.01, bottom.z + side * 0.525), Vector3(0.9, 0.02, 0.15), trim)
		s._solid(Vector3(bottom.x + side * 0.51, h0 + hh * 0.5, bottom.z), Vector3(0.12, hh, 1.02))
		s._solid(Vector3(bottom.x, h0 + hh * 0.5, bottom.z + side * 0.51), Vector3(1.14, hh, 0.12))
	# стремянка: стойки у восточной стены коридора, перекладины через 0.3 м
	var lx := x1 - 0.12
	var y_top := curb_top - 0.05
	for side in [-0.24, 0.24]:
		kit.box(Vector3(lx, (bottom.y + y_top) * 0.5, bottom.z + side), Vector3(0.05, y_top - bottom.y, 0.05), steel)
		kit.box(Vector3(lx + 0.18, bottom.y + 2.0, bottom.z + side), Vector3(0.36, 0.04, 0.04), steel)
	var y := bottom.y + 0.3
	while y < y_top - 0.1:
		kit.rod(Vector3(lx - 0.01, y, bottom.z - 0.24), Vector3(lx - 0.01, y, bottom.z + 0.24), 0.016, steel, 6)
		y += 0.3
	# табличка
	var lbl := Label3D.new(); lbl.text = "ВЫХОД НА КРЫШУ\nПОСТОРОННИМ ВХОД ВОСПРЕЩЁН"
	lbl.font_size = 40; lbl.pixel_size = 0.0022; lbl.modulate = Color(0.85, 0.15, 0.1)
	lbl.position = Vector3(x1 + 0.0 - 0.17 + 0.17 + 0.05, bottom.y + 1.75, bottom.z + 0.62) - Vector3(0.0, 0, 0)
	lbl.rotation.y = -PI / 2
	add_child(lbl)
	lbl.rotation.y = PI / 2
	lbl.global_position = Vector3(-20.9, bottom.y + 1.75, bottom.z)
	# крышка на петлях (западная кромка), коллизия когда закрыта
	lid_pivot = Node3D.new(); add_child(lid_pivot)
	lid_pivot.global_position = Vector3(x0 - 0.1, curb_top + 0.03, bottom.z)
	var lk := SchoolMeshKit.new()
	lk.box(Vector3(0.55, 0.0, 0), Vector3(1.1, 0.05, 1.12), rust)
	lk.box(Vector3(0.55, 0.035, 0), Vector3(0.9, 0.02, 0.06), Color(0.2, 0.2, 0.2, 0.4))
	lk.box(Vector3(0.95, 0.06, 0), Vector3(0.06, 0.06, 0.25), Color(0.2, 0.2, 0.2, 0.4))
	var mi := MeshInstance3D.new(); mi.mesh = lk.commit(s.props_mat); lid_pivot.add_child(mi)
	lid_body = StaticBody3D.new(); lid_body.collision_layer = 1; lid_body.collision_mask = 0
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(1.1, 0.06, 1.12)
	cs.shape = sh; cs.position = Vector3(0.55, 0, 0); lid_body.add_child(cs)
	lid_pivot.add_child(lid_body)

func _move_lid() -> Tween:
	if _motion and _motion.is_valid(): _motion.kill()
	_motion = create_tween()
	return _motion

## Одна развязка при пропуске на любом кадре и после полного спуска.
func remove_lid() -> void:
	if _motion and _motion.is_valid(): _motion.kill()
	is_open = true
	lid_body.collision_layer = 0
	lid_pivot.hide()

func reset_lid(pivot: Transform3D, opened_now: bool, attached: bool) -> void:
	if _motion: _motion.kill()
	if lid_body.get_script(): lid_body.set_script(null)
	lid_pivot.transform = pivot
	is_open = opened_now
	if is_open: lid_pivot.rotation.z = deg_to_rad(105)
	lid_pivot.visible = attached
	lid_body.collision_layer = 1 if attached else 0

func open(sec := 1.2) -> void:
	if is_open: return
	is_open = true
	var tw := _move_lid()
	tw.tween_property(lid_pivot, "rotation:z", deg_to_rad(105), sec).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_callback(func(): opened.emit())
	if get_node_or_null("/root/Sfx"): get_node("/root/Sfx").play_at("metal", lid_pivot.global_position, -2.0)

func close(sec := 0.8) -> void:
	if not is_open: return
	is_open = false
	var tw := _move_lid()
	tw.tween_property(lid_pivot, "rotation:z", 0.0, sec).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	if get_node_or_null("/root/Sfx"): tw.tween_callback(func(): get_node("/root/Sfx").play_at("metal", lid_pivot.global_position, 0.0))

## Где встать на крыше рядом с люком (ноги).
func top_point() -> Vector3:
	# Вход сбоку, вне дуги западной петли.
	var z := center.z - 1.1
	return Vector3(center.x, roof_height(center.x, z), z)

## Точки спуска (ноги игрока): крыша → над проёмом → вниз по стремянке → пол коридора.
func descend_path() -> PackedVector3Array:
	var lx := center.x + 0.45 - 0.12 - 0.35
	return PackedVector3Array([
		Vector3(center.x, curb_top + 0.12, center.z - 1.1),
		Vector3(lx, curb_top + 0.12, center.z),
		Vector3(lx, curb_top - 1.0, center.z),
		Vector3(lx, 4.37, center.z),
		Vector3(center.x - 0.9, 4.35, center.z),
	])
