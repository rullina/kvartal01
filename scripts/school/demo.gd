extends Node
## Отдельный маршрут для проверки двух кабинетов. Сюжетные фазы не запускает.
const LINE := "Ох, затомился, затомился, ребятишки. Ох, затомился, ребятишки"
const MAP_HOOK := Vector3(-4.35, 7.28, 6.0)
const RETRY := preload("res://assets/satire/screen6.png")
var game: Node
var room := 0
var tested := false
var announced := false
var panel: ColorRect
var display: TextureRect
var selected: MeshInstance3D
var action: Label
var monitors: Array[Node]

func setup(parent: Node) -> void:
	game = parent
	monitors = get_tree().get_nodes_in_group("school_pc")
	panel = ColorRect.new()
	panel.color = Color(0.013,0.018,0.029,0.86)
	panel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	panel.hide()
	game.ui.add_child(panel)
	display = TextureRect.new()
	display.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	display.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	panel.add_child(display)
	display.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	display.offset_top = 28
	display.offset_bottom = -82
	action = Label.new()
	action.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	action.add_theme_font_size_override("font_size",22)
	panel.add_child(action)
	action.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	action.offset_top = -65
	action.offset_bottom = -8

func visit(next: int) -> void:
	if not game.school or game.player.in_hatch: return
	if panel.visible: close()
	game.sandbox.activate()
	game.school.set_lights(1.0)
	room = next
	var first := room == 203
	var at := Vector3(-5.28,4.43,9.04) if first else Vector3(16.16,4.43,8.06)
	game.player.reset_to(Transform3D(Basis(), at),0.65 if first else 0.0,0.055 if first else -0.34)
	game.player.held = false
	game.player.aim = false
	game.player.inspecting = true
	game.hud.message("203   ·   География без границ" if first else "204   ·   Информатика", 2.0)

func nearest() -> MeshInstance3D:
	if game.player.in_hatch or game.school.room_at(game.player.global_position) != "204 Информатика": return null
	var cam: Camera3D = game.player.cam
	var best: MeshInstance3D
	var score := 0.88
	for pc in monitors:
		var offset: Vector3 = pc.global_position - cam.global_position
		if offset.length_squared() > 2.25 * 2.25: continue
		var align := offset.normalized().dot(-cam.global_basis.z)
		if align > score:
			best = pc
			score = align
	return best

func hint() -> String:
	if panel.visible: return ""
	if nearest(): return Settings.key_name(KEY_E) + " — открыть экран"
	if room and not tested and game.school.room_at(game.player.global_position).begins_with("203"):
		return "G — испытать перегородку под картой"
	return ""

func open(pc: MeshInstance3D) -> void:
	selected = pc
	display.texture = pc.material_override.albedo_texture
	game.player.controls_enabled = false
	game.player.held = false
	game.player.aim = false
	panel.show()
	action.text = "Enter — повторить попытку      ·      %s / Esc — отойти" % Settings.key_name(KEY_E)

func close() -> void:
	panel.hide()
	game.player.controls_enabled = not game.player.is_downed
	selected = null

func retry() -> void:
	if not is_instance_valid(selected): return
	selected.material_override.albedo_texture = RETRY
	display.texture = RETRY
	action.text = "Повторные попытки заблокированы      ·      %s / Esc — отойти" % Settings.key_name(KEY_E)
	if not announced:
		announced = true
		_intercom()

func _intercom() -> void:
	# Временный сигнал школьного селектора. Файл голоса владелец пока не передал.
	var chime := AudioStreamWAV.new()
	chime.format = AudioStreamWAV.FORMAT_16_BITS
	chime.mix_rate = 22050
	var data := PackedByteArray()
	data.resize(44100)
	for i in 22050:
		var sec := i / 22050.0
		var t := fmod(sec,0.5)
		var f := 660.0 if sec < 0.5 else 495.0
		var value := sin(TAU*f*t) + 0.23 * sin(TAU*f*2*t)
		data.encode_s16(i*2,int(9000.0*value*minf(t*150.0,1.0)*exp(-6.0*t)))
	chime.data = data
	var pa := AudioStreamPlayer.new()
	pa.stream = chime
	add_child(pa)
	pa.finished.connect(pa.queue_free)
	pa.play()
	await get_tree().create_timer(1.1, false).timeout
	if panel.visible: close()
	game.hud.subtitle("Игорь Вихорьков  ·  школьное радио\n" + LINE, 6.4)

func _input(e: InputEvent) -> void:
	if not (e is InputEventKey and e.pressed and not e.echo): return
	var code: int = Settings.code(e)
	if code == KEY_F10:
		visit(204 if room == 203 else 203)
	elif panel.visible:
		match code:
			KEY_E, KEY_ESCAPE: close()
			KEY_ENTER, KEY_KP_ENTER: retry()
			KEY_B: return
			_: pass
	elif not game.sandbox.active or game.player.in_hatch: return
	elif code == KEY_E and nearest(): open(nearest())
	elif code == KEY_G and room and not tested and game.school.room_at(game.player.global_position).begins_with("203"):
		tested = true
		game.school.blast(MAP_HOOK,1.10,2.5)
		Sfx.play_at("stone", MAP_HOOK, -1.0)
	elif room and code in [KEY_1,KEY_2,KEY_3]:
		game.player.inspecting = false
		return
	else: return
	get_viewport().set_input_as_handled()
