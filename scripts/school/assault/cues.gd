extends Control
## Одна радиостанция на весь бой. Слова Ярика и важные предупреждения
## не зависят от занятости рации и коротких сообщений общего HUD.

const RADIO := {
	"go": "Группа! Вперёд!", "move": "Давай! Давай!", "cover": "Прикрой меня!",
	"pair": "Вместе! Пошли!", "side": "Захожу сбоку!", "hold": "Держать!",
	"contact": "Вижу его!", "window": "Окно! Вижу!", "back": "Назад! Назад!",
	"smoke": "Дымовую!", "flash": "Вспышка!", "wound": "Я ранен!",
	"down": "Наш упал!", "lost": "Одного потеряли!",
}
const INK := Color(0.025, 0.045, 0.06, 0.84)
const GOLD := Color("ffcc77")
const BLUE := Color("7ce6ff")
const ALERT := Color("ff966d")

var game: Node
var radio := AudioStreamPlayer3D.new()
var wave := 0
var objective := "Проберись в кабинет 203"
var subtitle := ""
var speaker := ""
var speech_left := 0.0
var priority := 0
var danger := ""
var source := Vector3.ZERO
var warning_left := 0.0
var hit_from := Vector3.ZERO
var hit_left := 0.0
var flash := 0.0
var _info_visible: bool
var _down_text: String
var _damaged := false

func setup(g: Node) -> void:
	game = g
	name = "AssaultCues"
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	# HUD рисует по get_viewport_rect(), его собственный размер может
	# оставаться нулевым. Размещаем на том же CanvasLayer, под затемнением.
	g.ui.add_child(self)
	g.ui.move_child(self, g.hud.get_index() + 1)
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	if g.school.room_at(g.player.global_position).begins_with("203"):
		objective = "Займи укрытие у двери"
	_info_visible = g.hud.info.visible
	_down_text = g.hud.downed_label.text
	g.hud.info.hide()
	g.hud.downed_label.text = "КОНТРОЛЬНАЯ ТОЧКА  /  ПОВТОР ВОЛНЫ"
	radio.bus = "Voice"
	radio.unit_size = 12.0
	radio.volume_db = -3.0
	radio.max_db = -3.0
	radio.panning_strength = 0.65
	add_child(radio)
	g.player.damaged.connect(_on_damage)
	Ballistics.hit_landed.connect(_on_impact)

func dismiss() -> void:
	game.hud.info.visible = _info_visible
	game.hud.downed_label.text = _down_text
	radio.stop()
	hide()
	queue_free()

func clear() -> void:
	radio.stop()
	flash = 0.0
	speech_left = 0.0
	warning_left = 0.0
	hit_left = 0.0
	queue_redraw()

func goal(n: int, line: String) -> void:
	wave = n
	objective = line
	queue_redraw()

func yarik(key: String, line: String, seconds := 2.8) -> void:
	radio.stop()
	speaker = "Ярик"
	subtitle = line
	speech_left = game.yarik.say(key, "", seconds)
	priority = 3
	queue_redraw()

func shout(key: String, point: Vector3, rank := 1) -> bool:
	if speech_left > 0.0 and priority >= rank: return false
	speaker = "Спецназ"
	subtitle = RADIO[key]
	speech_left = 1.75
	priority = rank
	radio.stop()
	radio.stream = Sfx.get_stream("assault_" + key)
	if radio.stream:
		radio.global_position = point
		radio.play()
	queue_redraw()
	return true

func warn(text: String, point: Vector3, seconds: float) -> void:
	danger = text
	source = point
	warning_left = seconds
	queue_redraw()

func _on_damage(_amount: float) -> void:
	_damaged = true

func _on_impact(info: Dictionary) -> void:
	if info.collider == game.player and _damaged and info.source == "police":
		hit_from = -info.velocity
		hit_left = 0.85
		_damaged = false

func _physics_process(_dt: float) -> void:
	_damaged = false

func _process(dt: float) -> void:
	if maxf(maxf(speech_left, warning_left), maxf(hit_left, flash)) <= 0.0: return
	speech_left -= dt
	warning_left -= dt
	hit_left -= dt
	# Полупрозрачный след. Даже в замедлении не держим его дольше полусекунды.
	flash = move_toward(flash, 0.0, dt / Engine.time_scale)
	queue_redraw()

func _draw() -> void:
	var k := clampf(size.y / 810.0, 0.85, 2.6)
	if flash > 0.0:
		draw_rect(Rect2(Vector2.ZERO, size), Color(1.0, 0.91, 0.72, flash))
	if game.player.is_downed: return
	var pos := Vector2(23, 23) * k
	var width := minf(340.0 * k, size.x - pos.x * 2)
	draw_rect(Rect2(pos, Vector2(width, 63 * k)), INK)
	draw_rect(Rect2(pos, Vector2(3, 63) * k), GOLD)
	var heading := "ОБОРОНА 203" + ("    /    ВОЛНА %d ИЗ 3" % wave if wave > 0 else "")
	_text(heading, pos + Vector2(15, 24) * k, 15 * k, GOLD, width - 22 * k)
	_text(objective, pos + Vector2(15, 49) * k, 18 * k, Color.WHITE, width - 22 * k)
	if speech_left > 0.0:
		var color := BLUE if speaker == "Ярик" else GOLD
		_caption(speaker + "   " + subtitle, size.y - 117 * k, 20 * k, color)
	if warning_left > 0.0:
		_caption(danger, size.y * 0.25, 18 * k, GOLD)
		_arrow(source - game.player.cam.global_position, GOLD, 0.155, k)
	if hit_left > 0.0:
		_arrow(hit_from, Color(ALERT, minf(1.0, hit_left * 2.0)), 0.21, k)

func _text(line: String, point: Vector2, font_size: float, color: Color, width: float) -> void:
	var font := get_theme_default_font()
	var px := roundi(font_size)
	while px > 11 and font.get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > width:
		px -= 1
	draw_string(font, point, line, HORIZONTAL_ALIGNMENT_LEFT, width, px, color)

func _caption(line: String, y: float, px: float, color: Color) -> void:
	var font := get_theme_default_font()
	var w := minf(size.x * 0.88, font.get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT, -1, roundi(px)).x + 2)
	var p := Vector2((size.x - w) * 0.5, y)
	draw_rect(Rect2(p - Vector2(px * 0.7, px * 1.22), Vector2(w + px * 1.4, px * 1.7)), INK)
	_text(line, p, px, color, w)

func _arrow(world: Vector3, color: Color, radius: float, scale_factor: float) -> void:
	var local := world.rotated(Vector3.UP, -game.player.yaw)
	var d := Vector2(local.x, local.z).normalized()
	if d.is_zero_approx(): return
	var p := size * 0.5 + d * size.y * radius
	var base := p - d * 9.0 * scale_factor
	var side := d.orthogonal() * 13.0 * scale_factor
	var points := PackedVector2Array([base - side, p, base + side])
	draw_polyline(points, INK, 7.0 * scale_factor, true)
	draw_polyline(points, color, 4.0 * scale_factor, true)
