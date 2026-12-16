class_name DoorUse
extends Node
## Взаимодействие с дверьми школы. Игрок: E открывает и закрывает створку, на которую смотрит. Бойцы и Ярик: закрытую
## створку на пути открывают сами (проверка раз в 0,12 с, см. _scan).
## Создаётся один раз при появлении первой створки (SchoolDoorLeaf._ready), в ядро ничего не добавлено.
const REACH := 2.2
const SCAN_STEP := 0.12
const WALKER_MIN_SPEED := 0.5
const AHEAD := 1.15             # за сколько метров до створки идущий начинает её открывать
var label: Label
var player: Node3D = null
var opened_by_npc := 0          # сколько раз дверь открыл не игрок (для тестов)
var _scan_t := 0.0
var _prev: Dictionary = {}      # instance_id -> прошлая позиция идущего

static func ensure(tree: SceneTree) -> void:
	if tree.root.has_node("DoorUse"): return
	var d := DoorUse.new()
	d.name = "DoorUse"
	tree.root.add_child.call_deferred(d)

func _ready() -> void:
	var layer := CanvasLayer.new(); layer.layer = 20; add_child(layer)
	label = Label.new()
	label.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	label.offset_top = -170; label.offset_left = -200; label.offset_right = 200
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.add_theme_font_size_override("font_size", 20)
	label.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.85))
	label.add_theme_constant_override("outline_size", 6)
	label.visible = false
	layer.add_child(label)

## Дверь, на которую смотрит игрок: луч от камеры, затем проверка, что попали в створку.
func target_door() -> SchoolDoorLeaf:
	var pl := get_tree().get_first_node_in_group("player")
	if pl == null or not ("cam" in pl) or not pl.controls_enabled or pl.is_downed: return null
	var cam: Camera3D = pl.cam
	var from := cam.global_position
	var q := PhysicsRayQueryParameters3D.create(from, from - cam.global_transform.basis.z * REACH, 1 | SchoolDoorLeaf.GHOST_LAYER)
	var hit := cam.get_world_3d().direct_space_state.intersect_ray(q)
	var c: Object = hit.get("collider")
	return c as SchoolDoorLeaf

func _process(dt: float) -> void:
	var d := target_door()
	label.visible = d != null
	if d: label.text = Settings.key_name(KEY_E) + " — %s дверь" % ("закрыть" if d.is_open() else "открыть")
	_scan_t += dt
	if _scan_t >= SCAN_STEP:
		_scan(_scan_t)
		_scan_t = 0.0

## Идущие: живые бойцы и толпа (группа actor) и Ярик. Скорость берём из смещения за шаг проверки.
func _walkers() -> Array[Node3D]:
	var out: Array[Node3D] = []
	for a in get_tree().get_nodes_in_group("actor"):
		if a.get("alive") == true and not (str(a.get("state")) in ["down", "dying", "knocked", "rising"]) and a.get("frozen") != true:
			out.append(a)
	var yl := get_tree().get_first_node_in_group("yarik_leader")
	if yl != null and yl.get("yarik") is Node3D and (yl.get("yarik") as Node3D).visible: out.append(yl.get("yarik"))
	return out

func _scan(dt: float) -> void:
	var closed: Array[SchoolDoorLeaf] = []
	for l in get_tree().get_nodes_in_group("school_door"):
		var leaf := l as SchoolDoorLeaf
		if leaf != null and not leaf.knocked and not leaf.is_open() and not leaf.is_moving(): closed.append(leaf)
	var now: Dictionary = {}
	for w in _walkers():
		var id := w.get_instance_id()
		var pos := w.global_position
		now[id] = pos
		if closed.is_empty() or not _prev.has(id): continue
		var v: Vector3 = (pos - (_prev[id] as Vector3)) / maxf(dt, 0.001)
		v.y = 0.0
		if v.length() < WALKER_MIN_SPEED or v.length() > 12.0: continue    # стоит или телепортировали
		for leaf in closed:
			if leaf.walker_ahead(pos, v, AHEAD) and leaf.open_for(pos):
				opened_by_npc += 1
	_prev = now

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed and not e.echo and Settings.code(e) == KEY_E:
		var d := target_door()
		if d == null: return
		var pl := get_tree().get_first_node_in_group("player") as Node3D
		d.toggle(pl.global_position)
		get_viewport().set_input_as_handled()
