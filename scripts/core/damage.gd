extends Control
## Красный край и стрелки существуют отдельно от прицела и текста.
## Направления хранятся в мире, поэтому поворачиваются вместе с обзором.
const FADE := 1.1
const LOW_HP := 30.0
var player: Node
var edge := ColorRect.new()
var arrows := Control.new()
var heartbeat := AudioStreamPlayer.new()
var impacts: Array[Dictionary] = []
var critical := 0.0
var pulse := 0.0
var _beat_time := 0.0
var _shader := ShaderMaterial.new()
var _palette: Dictionary = {}
static var _beat: AudioStreamWAV

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	_shader.shader = preload("res://scripts/core/damage.gdshader")
	edge.material = _shader
	for c in [edge, arrows]:
		add_child(c)
		c.mouse_filter = MOUSE_FILTER_IGNORE
		c.set_anchors_and_offsets_preset(PRESET_FULL_RECT)
		c.hide()
	arrows.draw.connect(_draw_arrows)
	heartbeat.bus = "UI"
	heartbeat.stream = _heartbeat()
	add_child(heartbeat)
	player.damaged.connect(_hit)
	player.downed.connect(reset)
	_palette = Settings.feedback_palette()
	Settings.changed.connect(_sync_palette)

func _get_palette() -> Dictionary:
	if _palette.is_empty(): _palette = Settings.feedback_palette()
	return _palette

func _sync_palette() -> void:
	_palette = Settings.feedback_palette()

func reset() -> void:
	impacts.clear()
	edge.hide()
	arrows.hide()
	_stop_beat()

func _hit(amount: float) -> void:
	var from: Vector3 = player.hit_direction
	if not from.is_finite() or from.length_squared() < 0.0001: return
	for i in range(impacts.size() - 1, -1, -1):
		if from.dot(impacts[i].direction) > 0.93: impacts.remove_at(i)
	if impacts.size() == 4: impacts.pop_front()
	impacts.append({"direction": from, "time": FADE, "strength": clampf(amount / 35.0, 0.0, 1.0)})

func _process(dt: float) -> void:
	dt /= maxf(0.001, Engine.time_scale)
	if not player.is_visible_in_tree() or not is_visible_in_tree() or player.is_downed:
		if edge.visible or arrows.visible or critical > 0.0: reset()
		return
	var hit: float = get_parent().hurt
	if player.hp <= LOW_HP:
		critical = lerpf(0.38, 1.0, 1.0 - player.hp / LOW_HP)
		_beat_time -= dt
		if _beat_time <= 0.0:
			_beat_time = lerpf(0.90, 0.48, critical)
			heartbeat.volume_db = lerpf(-15.0, -6.0, critical)
			heartbeat.play()
			pulse = 1.0
		pulse = maxf(0.0, pulse - dt * 4.1)
	elif critical > 0.0:
		_stop_beat()
	edge.visible = hit > 0.0 or critical > 0.0
	if edge.visible:
		var pal := _get_palette()
		_shader.set_shader_parameter("hit", hit)
		_shader.set_shader_parameter("critical", critical)
		_shader.set_shader_parameter("pulse", pulse)
		_shader.set_shader_parameter("tint_dark", pal.damage_dark)
		_shader.set_shader_parameter("tint_bright", pal.damage_bright)
	for i in range(impacts.size() - 1, -1, -1):
		impacts[i].time -= dt
		if impacts[i].time <= 0.0: impacts.remove_at(i)
	arrows.visible = not impacts.is_empty()
	if arrows.visible: arrows.queue_redraw()

func _stop_beat() -> void:
	critical = 0.0
	_beat_time = 0.0
	pulse = 0.0
	heartbeat.stop()

func screen_direction(world: Vector3) -> Vector2:
	var v := world.rotated(Vector3.UP, -player.yaw)
	return Vector2(v.x, v.z).normalized()

func _draw_arrows() -> void:
	var half := arrows.size * 0.5
	for impact in impacts:
		var dir := screen_direction(impact.direction)
		if dir.is_zero_approx(): continue
		var radius := minf((half.x - 84.0) / maxf(0.001, absf(dir.x)), (half.y - 95.0) / maxf(0.001, absf(dir.y)))
		var tip := half + dir * radius
		var side := dir.orthogonal()
		var k: float = 0.76 + 0.35 * impact.strength
		var fade := smoothstep(0, 0.48, impact.time)
		var chevron := PackedVector2Array([tip - dir * 25 * k + side * 47 * k, tip, tip - dir * 25 * k - side * 47 * k])
		var dmg_col: Color = _get_palette().damage; dmg_col.a = fade
		arrows.draw_polyline(chevron, Color(0.08, 0.04, 0.04, fade * 0.88), 14 * k, true)
		arrows.draw_polyline(chevron, dmg_col, 9 * k, true)
		arrows.draw_circle(tip - dir * 20 * k, 4 * k, Color(1.0, 0.91, 0.8, fade), true, -1.0, true)

## Два коротких удара с падением частоты. Пауза останавливает и звук, и ритм.
static func _heartbeat() -> AudioStreamWAV:
	if _beat: return _beat
	const RATE := 22050
	var data := PackedByteArray()
	data.resize(roundi(0.42 * RATE) * 2)
	for i in data.size() / 2:
		var t := float(i) / RATE
		var signal_value := _thump(t, 65.0) + _thump(t - 0.155, 82.0) * 0.73
		data.encode_s16(i * 2, roundi(22000.0 * signal_value))
	_beat = AudioStreamWAV.new()
	_beat.mix_rate = RATE
	_beat.format = AudioStreamWAV.FORMAT_16_BITS
	_beat.data = data
	return _beat

static func _thump(t: float, hz: float) -> float:
	if t < 0.0 or t > 0.25: return 0.0
	var phase := TAU * t * (hz - 61.0 * t)
	return (sin(phase) + 0.28 * sin(phase * 2.1)) * smoothstep(0.0, 0.008, t) * exp(-t * 20.0)
