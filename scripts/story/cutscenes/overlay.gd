extends Control
## Субтитры и цель живут отдельно от одноразовых сообщений HUD.
## В постановочных кадрах прячем только HUD, речь остаётся видна.

var skip := preload("res://scripts/story/cutscenes/skip_hold.gd").new()
var objective := "":
	set(value):
		objective = value
		queue_redraw()
var prompt := "":
	set(value):
		prompt = value
		queue_redraw()
var speaker := ""
var text := ""
var _left := 0.0

func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	skip.hide()
	add_child(skip)
	skip.visibility_changed.connect(queue_redraw)
	set_process(false)

func subtitle(who: String, line: String, seconds: float) -> void:
	speaker = who
	text = line
	_left = seconds
	set_process(seconds > 0.0)
	queue_redraw()

func _process(dt: float) -> void:
	_left -= dt
	if _left <= 0.0: subtitle("", "", 0.0)

func _draw() -> void:
	var font := get_theme_default_font()
	var unit := clampf(minf(size.y / 900.0, size.x / 1280.0), 0.72, 3.0)
	var small := roundi(unit * 19.0)
	var amber := Color("ffcf87")
	var ink := Color(0.018, 0.029, 0.04, 0.89)
	var center := HORIZONTAL_ALIGNMENT_CENTER
	if skip.visible:
		var bar := Vector2(size.x, size.y * 0.043)
		draw_rect(Rect2(Vector2.ZERO, bar), Color.BLACK)
		draw_rect(Rect2(Vector2(0, size.y - bar.y), bar), Color.BLACK)
	elif objective != "":
		var label := "ЦЕЛЬ   /   " + objective
		var width := minf(size.x - 56, font.get_string_size(label, center, -1, small).x)
		var block := font.get_multiline_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, width, small)
		var plate := Rect2(Vector2(16, maxf(60, 58 * unit)), block + Vector2(24, 12) * unit)
		draw_rect(plate, ink)
		draw_rect(Rect2(plate.position, Vector2(3 * unit, plate.size.y)), amber)
		draw_multiline_string(font, plate.position + Vector2(12, 6) * unit + Vector2.DOWN * font.get_ascent(small),
			label, HORIZONTAL_ALIGNMENT_LEFT, width, small, -1, Color.WHITE)
	if prompt != "":
		var extent := font.get_string_size(prompt, center, -1, small) + Vector2(28, 10) * unit
		draw_rect(Rect2(Vector2(size.x * 0.5, size.y * 0.65 - 7 * unit) - extent * 0.5, extent), ink)
		draw_string(font, Vector2(0, size.y * 0.65), prompt, center, size.x, small, amber)
	if text.is_empty(): return
	var normal := roundi(26 * unit)
	var width := minf(size.x * 0.86, unit * 1030)
	var lines := font.get_multiline_string_size(text, center, width, normal)
	var h := lines.y + 48 * unit
	var y := size.y - h - maxf(68 * unit, 66 if not skip.visible else 0)
	var w := maxf(lines.x, font.get_string_size(speaker, center, -1, small).x) + 50 * unit
	draw_rect(Rect2((size.x - w) * 0.5, y, w, h), ink)
	draw_string(font, Vector2(0, y + 25 * unit), speaker.to_upper(), center, size.x, small, amber)
	draw_multiline_string(font, Vector2((size.x - width) * 0.5, y + 32 * unit + font.get_ascent(normal)),
		text, center, width, normal, -1, Color.WHITE)
