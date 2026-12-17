extends Control
## HUD: прицел, оптика, оружие 1/2, шкала нагрева ствола, отметка попадания, сообщения.

var player: Node
var marker := 0.0
var marker_kind := "hit"   # "hit" | "head" | "kill": форма отметки, не только цвет
var msg_label: Label
var msg_t := 0.0
var info: Label
var weap: Label
var hint: Label
var hurt := 0.0
var feedback: Control
var hp_label: Label
var downed_label: Label
var captions: Label
var caption_time := 0.0
var checkpoint: Label
var _notice_time := 0.0
var _downed_default := ""
var _palette: Dictionary = {}

func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	msg_label = _label(22, Color(1, 0.92, 0.75)); msg_label.visible = false
	info = _label(21, Color(1, 0.91, 0.7))
	checkpoint = _label(18, Color.WHITE)
	checkpoint.horizontal_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	checkpoint.hide()
	captions = _label(24, Color.WHITE)
	captions.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	captions.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	captions.add_theme_stylebox_override("normal", preload("res://scripts/core/ui.gd").box(Color("070f14df"), 18, 8))
	captions.hide()
	hint = _label(20, Color(1, 0.9, 0.6)); hint.visible = false
	for text in [msg_label, hint]:
		text.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	weap = _label(17, Color(1, 1, 1, 0.9))
	Ballistics.hit_landed.connect(_on_hit)
	hp_label = _label(18, Color(1, 1, 1, 0.9))
	downed_label = _label(30, Color(1, 0.85, 0.8)); downed_label.visible = false
	downed_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_downed_default = _default_downed_text()
	downed_label.text = _downed_default
	_palette = Settings.feedback_palette()
	Settings.changed.connect(_sync_settings)
	if player:
		feedback = preload("res://scripts/core/damage.gd").new()
		feedback.player = player
		add_child(feedback)
		move_child(feedback, 0)
		player.damaged.connect(func(amount): hurt = minf(1.0, hurt + 0.25 + amount / 48.0))
		player.downed.connect(func(): downed_label.visible = true; Input.mouse_mode = Input.MOUSE_MODE_VISIBLE)

func _default_downed_text() -> String:
	return "ВАС ПОДСТРЕЛИЛИ\n%s — начать заново" % Settings.key_name(KEY_B)

func _get_palette() -> Dictionary:
	if _palette.is_empty(): _palette = Settings.feedback_palette()
	return _palette

func _sync_settings() -> void:
	_palette = Settings.feedback_palette()
	_sync_downed_text()

func _sync_downed_text() -> void:
	var next := _default_downed_text()
	if downed_label.text == _downed_default:
		downed_label.text = next
	_downed_default = next

func _label(size: int, c: Color) -> Label:
	var l := Label.new(); l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", c)
	l.add_theme_color_override("font_shadow_color", Color(0, 0, 0, 0.8))
	l.add_theme_constant_override("shadow_offset_x", 1); l.add_theme_constant_override("shadow_offset_y", 1)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(l); return l

func notify_checkpoint(title: String, failed := false) -> void:
	checkpoint.text = title if failed else "Контрольная точка   /   " + title
	checkpoint.add_theme_color_override("font_color", Color("ff9583") if failed else Color("ffe0a7"))
	_notice_time = 6.0 if failed else 3.2
	checkpoint.show()

func reset_feedback() -> void:
	downed_label.hide()
	feedback.reset()
	hurt = 0.0
	marker = 0.0
	show_hint("")
	message("", 0.0)
	subtitle("", 0.0)

func subtitle(t: String, duration: float) -> void:
	captions.text = t
	caption_time = duration

func message(t: String, dur := 1.6) -> void:
	msg_label.text = t; msg_label.visible = true; msg_t = dur

func show_hint(t: String) -> void:
	hint.text = t; hint.visible = t != ""

func _on_hit(i: Dictionary) -> void:
	if i.source in ["rifle", "mg"] and i.get("is_target", false):
		var kind := "kill" if i.get("killed", false) else ("head" if i.get("zone", "") == "head" else "hit")
		marker = 1.0
		marker_kind = kind
		if kind == "kill": marker = 1.6  # убийство держится дольше обычного попадания
		Sfx.hit_confirm(kind)

func _process(dt: float) -> void:
	dt /= Engine.time_scale
	marker = max(0.0, marker - dt * 4.4)
	hurt = max(0.0, hurt - dt * 1.4)
	msg_t -= dt
	if msg_t <= 0.0: msg_label.visible = false
	var vs := get_viewport_rect().size
	_notice_time -= dt
	checkpoint.visible = _notice_time > 0
	checkpoint.modulate.a = clampf(_notice_time * 2.5, 0.0, 1.0)
	checkpoint.size = Vector2(vs.x * 0.44, 32)
	checkpoint.position = Vector2(vs.x - checkpoint.size.x - 34, 42)
	caption_time -= dt
	captions.visible = Settings.subtitles and caption_time > 0.0
	for text in [msg_label, hint, captions]:
		text.size = Vector2(minf(1000.0, vs.x * 0.74), 0)
		text.position.x = (vs.x - text.size.x) * 0.5
	msg_label.position.y = vs.y * 0.67
	hint.position.y = vs.y * 0.6
	captions.position.y = vs.y - 112.0 - captions.size.y
	info.position = Vector2(16, 12)
	weap.position = Vector2(16, vs.y - 64)
	if player:
		var hpv := roundi(player.hp)
		hp_label.text = "♥ %d" % hpv
		var hp_pal := _get_palette()
		hp_label.add_theme_color_override("font_color", hp_pal.hp_low if hpv <= 25 else (hp_pal.hp_mid if hpv <= 50 else Color(1, 1, 1, 0.9)))
		hp_label.position = Vector2(16, vs.y - 96)
	downed_label.position = Vector2(vs.x / 2 - downed_label.size.x / 2, vs.y * 0.4)
	if player and player.weapons.size() > 0 and not player.inspecting:
		var t := ""
		for k in ["rifle", "mg", "rpg", "ak", "pm"]:
			if player.weapons.has(k):
				var slot: int = {"rifle": KEY_1, "mg": KEY_2, "rpg": KEY_3, "ak": KEY_4, "pm": KEY_5}[k]
				var name: String = Settings.key_name(slot) + " " + {"rifle": "Винтовка", "mg": "Пулемёт", "rpg": "РПГ", "ak": "АК", "pm": "ПМ"}[k]
				t += ("[%s]   " if player.current.id == k else " %s    ") % name
		weap.text = t
	else:
		weap.text = ""
	queue_redraw()

func _draw() -> void:
	var vs := get_viewport_rect().size
	if player == null or player.current == null or player.is_downed or player.inspecting: return
	var c := vs / 2.0
	var w = player.current
	if w.scoped():
		_draw_scope(vs, c)
	elif Settings.crosshair == 0:
		var gap: float = 15.0 + 8.0 * w.kick - player.zoom * 4.0
		if w.id == "mg": gap += w.spread * 400.0
		var col := Color(1, 1, 1, 0.85)
		for d in [Vector2.RIGHT, Vector2.LEFT, Vector2.UP, Vector2.DOWN]:
			draw_line(c + d * gap * 0.5, c + d * (gap * 0.5 + 9.0), Color(0, 0, 0, 0.5), 3.5)
			draw_line(c + d * gap * 0.5, c + d * (gap * 0.5 + 9.0), col, 1.6)
		draw_circle(c, 1.4, col)
	elif Settings.crosshair == 1:
		draw_circle(c, 2.8, Color(0, 0, 0, 0.55))
		draw_circle(c, 1.6, Color(1, 1, 1, 0.9))
	var pal := _get_palette()
	if marker > 0.0:
		var a := minf(marker, 1.0)
		var mc: Color = pal.hit; mc.a = a
		var diag := [Vector2(1, 1), Vector2(-1, 1), Vector2(1, -1), Vector2(-1, -1)]
		if marker_kind == "kill":
			# убийство: крупный белый крест с тёмной обводкой и жирной линией
			mc = pal.kill; mc.a = a
			for d in diag:
				draw_line(c + d * 8.0, c + d * 21.0, Color(0, 0, 0, a * 0.6), 5.4)
				draw_line(c + d * 8.0, c + d * 21.0, mc, 3.2)
		else:
			for d in diag:
				draw_line(c + d * 7.0, c + d * 15.0, mc, 2.2)
			if marker_kind == "head":
				# голова: к диагоналям добавлены короткие осевые чёрточки (форма звезды)
				mc = pal.head; mc.a = a
				for d in [Vector2.RIGHT, Vector2.LEFT, Vector2.UP, Vector2.DOWN]:
					draw_line(c + d * 9.0, c + d * 17.0, mc, 2.2)
	if w.has_method("ammo_text"):
		var ax := Vector2(vs.x - 236, vs.y - 54)
		var font := get_theme_default_font()
		var low: bool = w.ammo_low()
		draw_rect(Rect2(ax, Vector2(210, 30)), Color(0.04, 0.11, 0.17, 0.72))
		draw_string(font, ax + Vector2(10, 21), w.ammo_name(), HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color(1, 1, 1, 0.8))
		draw_string(font, ax + Vector2(60, 22), w.ammo_text(), HORIZONTAL_ALIGNMENT_RIGHT, 140, 18, pal.ammo_low if low else Color(1, 1, 1, 0.95))
	if w.id == "mg":
		var bx := Vector2(vs.x - 236, vs.y - 54)
		draw_rect(Rect2(bx, Vector2(210, 30)), Color(0.04, 0.11, 0.17, 0.72))
		draw_string(get_theme_default_font(), bx + Vector2(10, 21), "СТВОЛ", HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color(1, 1, 1, 0.8))
		var hot: bool = w.overheat > 0.0
		var fill: Color = pal.heat_hot if hot or w.heat > 0.8 else (pal.heat_cool as Color).lerp(pal.heat_hot, w.heat)
		if hot and int(Time.get_ticks_msec() / 125) % 2 == 0: fill.a = 0.45
		draw_rect(Rect2(bx + Vector2(70, 10), Vector2(128, 10)), Color(1, 1, 1, 0.15))
		draw_rect(Rect2(bx + Vector2(70, 10), Vector2(128 * w.heat, 10)), fill)

func _draw_scope(vs: Vector2, c: Vector2) -> void:
	var r: float = min(vs.x, vs.y) * 0.46
	# чёрная маска вокруг круга
	var pts := PackedVector2Array()
	var n := 96
	for i in n + 1:
		var a := TAU * i / n
		pts.append(c + Vector2(cos(a), sin(a)) * r)
	var outer := PackedVector2Array([Vector2(0, 0), Vector2(vs.x, 0), Vector2(vs.x, vs.y), Vector2(0, vs.y), Vector2(0, 0)])
	# рисуем 4 прямоугольника и кольцо-маску
	draw_rect(Rect2(0, 0, c.x - r, vs.y), Color.BLACK)
	draw_rect(Rect2(c.x + r, 0, vs.x - c.x - r, vs.y), Color.BLACK)
	draw_rect(Rect2(c.x - r, 0, 2 * r, c.y - r), Color.BLACK)
	draw_rect(Rect2(c.x - r, c.y + r, 2 * r, vs.y - c.y - r), Color.BLACK)
	for q in 4:  # углы между кругом и квадратом
		var poly := PackedVector2Array()
		var a0 := q * PI / 2
		var corner := c + Vector2(cos(a0 + PI / 4), sin(a0 + PI / 4)) * r * sqrt(2.0)
		poly.append(corner)
		for i in 25:
			var a := a0 + PI / 2 * i / 24
			poly.append(c + Vector2(cos(a), sin(a)) * r)
		draw_colored_polygon(poly, Color.BLACK)
	draw_arc(c, r, 0, TAU, 128, Color(0, 0, 0), 14.0)
	draw_arc(c, r * 0.985, 0, TAU, 128, Color(0.1, 0.1, 0.1, 0.6), 4.0)
	# сетка
	var lc := Color(0.02, 0.02, 0.02, 0.95)
	draw_line(c + Vector2(-r, 0), c + Vector2(-r * 0.12, 0), lc, 3.0)
	draw_line(c + Vector2(r * 0.12, 0), c + Vector2(r, 0), lc, 3.0)
	draw_line(c + Vector2(0, r * 0.12), c + Vector2(0, r), lc, 3.0)
	draw_line(c + Vector2(0, -r), c + Vector2(0, -r * 0.5), lc, 3.0)
	draw_line(c + Vector2(-r * 0.12, 0), c + Vector2(r * 0.12, 0), lc, 1.0)
	draw_line(c + Vector2(0, -r * 0.5), c + Vector2(0, r * 0.12), lc, 1.0)
	for i in range(1, 6):  # дальномерные метки вниз (поправка на падение пули)
		var y := c.y + r * 0.04 * i
		var hw := r * (0.03 if i % 2 == 0 else 0.018)
		draw_line(Vector2(c.x - hw, y), Vector2(c.x + hw, y), lc, 1.5)
	draw_circle(c, 1.6, _get_palette().scope_dot)
