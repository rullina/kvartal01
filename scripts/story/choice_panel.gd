extends Control
## Карточка «ЯРИК / [ ] УБИТЬ ИХ ВСЕХ» после подбора винтовки (как в kvartal-12).
## Подтверждение: клик по галочке, Пробел или Enter.

signal confirmed

var box: CheckBox

func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	var dim := ColorRect.new(); dim.color = Color(0, 0, 0, 0.45)
	dim.set_anchors_preset(Control.PRESET_FULL_RECT); add_child(dim)
	var card := PanelContainer.new()
	var sb := StyleBoxFlat.new(); sb.bg_color = Color(0.05, 0.11, 0.17, 0.94)
	sb.border_color = Color(1, 1, 1, 0.25); sb.set_border_width_all(1); sb.set_corner_radius_all(10)
	sb.content_margin_left = 36; sb.content_margin_right = 36; sb.content_margin_top = 24; sb.content_margin_bottom = 28
	card.add_theme_stylebox_override("panel", sb)
	card.set_anchors_preset(Control.PRESET_CENTER)
	add_child(card)
	var v := VBoxContainer.new(); v.add_theme_constant_override("separation", 18); card.add_child(v)
	var title := Label.new(); title.text = "ЯРИК"; title.add_theme_font_size_override("font_size", 34)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER; v.add_child(title)
	box = CheckBox.new(); box.text = "УБИТЬ ИХ ВСЕХ"; box.add_theme_font_size_override("font_size", 26)
	if get_meta("rollcall",false):
		title.text = "СТАДИОН   /   ВХОДЯЩИЙ"
		box.text = "ПРИНЯТЬ ВЫЗОВ"
	v.add_child(box)
	box.toggled.connect(func(on): if on: _done())
	await get_tree().process_frame
	card.position = (get_viewport_rect().size - card.size) / 2.0

func _unhandled_input(e: InputEvent) -> void:
	if visible and e is InputEventKey and e.pressed and not e.echo and Settings.code(e) in [KEY_SPACE, KEY_ENTER, KEY_KP_ENTER]:
		box.button_pressed = true
		get_viewport().set_input_as_handled()

func _done() -> void:
	await get_tree().create_timer(0.28, false).timeout
	confirmed.emit()
	queue_free()
