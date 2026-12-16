extends RefCounted
## Общая типографика, цвета и фокус для экранов главы.
const INK := Color("0e171c")
const PAPER := Color("f4f1e7")
const MUTED := Color("b9c5ca")
const ACCENT := Color("ffc163")

static func box(tint: Color, x := 0, y := 0) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = tint
	s.content_margin_left = x
	s.content_margin_right = x
	s.content_margin_top = y
	s.content_margin_bottom = y
	return s

static func face(weight := 0.0, spacing := 0) -> FontVariation:
	var f := FontVariation.new()
	f.base_font = ThemeDB.fallback_font
	f.variation_embolden = weight
	f.spacing_glyph = spacing
	return f

static func label(parent: Node, caption: String, pixels := 22, tint := PAPER, weight := 0.0, spacing := 0) -> Label:
	var l := Label.new()
	l.text = caption
	l.add_theme_font_override("font", face(weight, spacing))
	l.add_theme_font_size_override("font_size", pixels)
	l.add_theme_color_override("font_color", tint)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l

static func button(parent: Node, caption: String, action: Callable, large := false) -> Button:
	var b := Button.new()
	b.text = caption
	b.custom_minimum_size.y = 61 if large else 44
	b.alignment = HORIZONTAL_ALIGNMENT_LEFT if large else HORIZONTAL_ALIGNMENT_CENTER
	b.add_theme_font_size_override("font_size", 27 if large else 19)
	b.add_theme_font_override("font", face(0.4))
	for state in ["normal", "disabled", "hover", "pressed", "hover_pressed", "focus"]:
		var on: bool = state in ["pressed", "hover_pressed", "hover", "focus"]
		var s := box(ACCENT if on else Color("15262ed6"), 22 if large else 14, 5)
		if state == "disabled": s.bg_color = Color("15262e80")
		if state == "focus":
			s.bg_color = Color.TRANSPARENT
			s.border_color = ACCENT
			s.set_border_width_all(2)
		if large:
			s.border_width_left = 4
			s.border_color = ACCENT if on else Color("55676d")
		b.add_theme_stylebox_override(state, s)
		var color := INK if on and state != "focus" else PAPER
		if state == "disabled": color = Color("849095")
		b.add_theme_color_override("font_" + state + "_color", color)
	b.add_theme_color_override("font_color", PAPER)
	b.pressed.connect(action)
	parent.add_child(b)
	return b

static func rule(parent: Node, tint := Color("ffffff32")) -> void:
	var line := ColorRect.new()
	line.custom_minimum_size.y = 1
	line.color = tint
	parent.add_child(line)

static func space(parent: Node, height: float) -> void:
	var gap := Control.new()
	gap.custom_minimum_size.y = height
	gap.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(gap)
