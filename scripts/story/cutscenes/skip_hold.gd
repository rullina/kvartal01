extends Control
## Общий жест для поездки, «Переклички» и постановочных кадров кампании.
## Нажатие до начала кадра и автоповтор не запускают отсчёт.

signal skipped
signal tapped

const HOLD_SECONDS := 0.85
var held := 0.0

func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	reset()
	visibility_changed.connect(reset)

func reset() -> void:
	held = 0.0
	set_process(false)
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		reset()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event is InputEventKey: return
	var code: Key = event.physical_keycode if event.physical_keycode else event.keycode
	if code != KEY_SPACE: return
	get_viewport().set_input_as_handled()
	if event.echo: return
	if event.pressed:
		set_process(true)
	elif is_processing():
		reset()
		tapped.emit()

func _process(dt: float) -> void:
	held += dt / Engine.time_scale
	queue_redraw()
	if held >= HOLD_SECONDS:
		reset()
		skipped.emit()

func _draw() -> void:
	var font := get_theme_default_font()
	var scale_ui := clampf(minf(size.y / 900.0, size.x / 1280.0), 0.72, 3.0)
	var px := roundi(18.0 * scale_ui)
	var prompt := "ПРОБЕЛ   Удерживать для пропуска"
	var w := font.get_string_size(prompt, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var rect := Rect2(size.x - w - 48 * scale_ui, 18 * scale_ui, w + 24 * scale_ui, 37 * scale_ui)
	draw_rect(rect, Color(0.03, 0.045, 0.06, 0.84))
	draw_string(font, rect.position + Vector2(12, 24) * scale_ui, prompt,
		HORIZONTAL_ALIGNMENT_LEFT, -1, px, Color("e9ecec"))
	var bar := Rect2(rect.position + Vector2.DOWN * rect.size.y, Vector2(rect.size.x, 3 * scale_ui))
	draw_rect(bar, Color(0.7, 0.74, 0.76, 0.36))
	bar.size.x *= clampf(held / HOLD_SECONDS, 0.0, 1.0)
	draw_rect(bar, Color("ffce82"))
