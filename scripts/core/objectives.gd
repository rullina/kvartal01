extends CanvasLayer
## Публичный API использует штатный Object.set(), без переопределения метода движка.
## Objectives.set("goal", {"text": "Найдите вход", "target": Vector3(...)})
## target может быть движущимся Node3D или отсутствовать. Пустой словарь снимает цель.
signal changed(text: String)
const UI := preload("res://scripts/core/ui.gd")
var goal: Dictionary = {}:
	set(value):
		if value == goal: return
		goal = value
		if not is_node_ready(): return
		caption.text = goal.get("text", "")
		visible = not caption.text.is_empty()
		panel.offset_top = 78 if goal.get("cinematic", false) else 30
		panel.reset_size()
		changed.emit(caption.text)
var panel: PanelContainer
var caption: Label
var marker: Control

func _ready() -> void:
	layer = 48
	hide()
	marker = Control.new()
	marker.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(marker)
	marker.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	marker.draw.connect(_draw_marker)
	panel = PanelContainer.new()
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	panel.position = Vector2(34, 30)
	var bg := UI.box(Color("0c171ed9"), 16, 10)
	bg.border_width_left = 3
	bg.border_color = UI.ACCENT
	panel.add_theme_stylebox_override("panel", bg)
	add_child(panel)
	var row := HBoxContainer.new()
	row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	panel.add_child(row)
	row.add_theme_constant_override("separation", 16)
	UI.label(row, "ЦЕЛЬ", 16, UI.ACCENT, 0.6, 2)
	caption = UI.label(row, "", 21, UI.PAPER, 0.3)

func _process(_dt: float) -> void:
	if visible: marker.queue_redraw()

func _draw_marker() -> void:
	if not Settings.marker or not goal.has("target"): return
	var camera := get_viewport().get_camera_3d()
	if not camera: return
	var target = goal.target
	var pos: Vector3
	if target is Vector3:
		pos = target
	elif is_instance_valid(target) and target is Node3D and target.is_inside_tree():
		pos = target.global_position
	else: return
	if not pos.is_finite(): return
	var distance := camera.global_position.distance_to(pos)
	if distance < 0.6: return
	var size := marker.size
	var center := size * 0.5
	var safe := Rect2(62, 116, size.x - 124, size.y - 262)
	var behind := camera.is_position_behind(pos)
	var point := center if behind else camera.unproject_position(pos)
	var edge := behind or not safe.has_point(point)
	var direction := Vector2.UP
	if edge:
		if behind:
			var local := camera.to_local(pos)
			direction = Vector2(1 if local.x >= 0.0 else -1, clampf(-local.y / distance, -0.5, 0.5))
		else:
			direction = point - center
		direction = direction.normalized()
		var half := safe.size * 0.5
		var k := minf(half.x / maxf(0.001, absf(direction.x)), half.y / maxf(0.001, absf(direction.y)))
		point = safe.get_center() + direction * k
	var shape := PackedVector2Array()
	if edge:
		for v in [Vector2(14, 0), Vector2(-8, -12), Vector2(-3, 0), Vector2(-8, 12), Vector2(14, 0)]:
			shape.append(point + v.rotated(direction.angle()))
	else:
		for v in [Vector2.UP, Vector2.RIGHT, Vector2.DOWN, Vector2.LEFT, Vector2.UP]:
			shape.append(point + v * 12)
	marker.draw_polyline(shape, Color("091218e6"), 6.0, true)
	marker.draw_polyline(shape, UI.ACCENT, 3.0, true)
	var text := "%d м" % maxi(1, roundi(distance))
	var at := point + Vector2(-50, 36)
	var font := marker.get_theme_default_font()
	marker.draw_string_outline(font, at, text, HORIZONTAL_ALIGNMENT_CENTER, 100, 17, 5, UI.INK)
	marker.draw_string(font, at, text, HORIZONTAL_ALIGNMENT_CENTER, 100, 17, UI.PAPER)
