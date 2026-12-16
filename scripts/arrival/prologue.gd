extends Node3D
## Вступление использует те же район и интерьер, что и старая кампания.
enum Beat { DRIVE, PARK, BOOT, LIFT, ROOM, REPLY, EVAC, HATCH, CLIMB, RADIO, LIVE, LATER }
const PARK := Vector3(15,0.049,20.85)
const WIDE := Vector3(-7.21,6.31,9.67)
const CENTER := Vector3(-1.4,5.59,9.79)
const Lines := preload("res://scripts/arrival/lines.gd")
const TABLE := Vector3(-6.2,5.119,11.42)
var cases := preload("res://scripts/arrival/cases.gd").new()
var room_sound := preload("res://scripts/arrival/room_sound.gd").new()
var voice := AudioStreamPlayer.new()
var last_cue := ""
var events := {}
var lamp := OmniLight3D.new()
var receiver := Node3D.new()
var taps := AudioStreamPlayer.new()
var car := preload("res://scripts/arrival/niva.gd").new()
var audience := preload("res://scripts/arrival/audience.gd").new()
var bird := preload("res://scripts/story/yarik.gd").new()
var cam := Camera3D.new()
var game: Node
var sky: Node
var state := Beat.DRIVE
var t := 0.0
var running := false
var look := Vector2.ZERO
var aim := Vector2.ZERO
var layer := CanvasLayer.new()
var shade := ColorRect.new()
var subtitle: Label
var action: Label
var caption: Label
var skip: Label
var motor := preload("res://scripts/sound/car/audio.gd").new()
var modes := {}
var sky_time := 0.0
var lights := 0.3
var speaker_started := false

func prepare(g: Node) -> void:
	game = g
	name = "Arrival"
	game.add_child(self)
	game.set_process(false)
	for node in [game.story,game.player,game.episode,game.sandbox,game.demo,game.yarik]:
		modes[node] = node.process_mode
		node.process_mode = Node.PROCESS_MODE_DISABLED
	game.yarik.hide()
	game.ui.hide()
	game.player.controls_enabled = false
	sky = game.district.sky
	sky_time = sky.k
	sky.freeze = true
	sky.set_time(0.11)
	lights = game.school.light_level
	game.school.set_lights(1.0)
	for sign in game.district.get_node("Signs").get_children()+game.school.get_children():
		if sign is Label3D and sign.text=="ШКОЛА №1": sign.text = "КВАРТАЛ 01"
	add_child(cam)
	cam.near = 0.035
	cam.far = 1200
	cam.current = true
	add_child(car)
	car.add_child(motor)
	add_child(audience)
	audience.build(game.school,"203")
	audience.hide()
	add_child(bird)
	bird.position = TABLE
	cases.setup(car,bird)
	add_child(room_sound)
	room_sound.setup(audience)
	add_child(voice)
	voice.bus = "Voice"
	add_child(taps)
	taps.bus = "Near"
	taps.stream = Sfx.get_stream("land")
	taps.volume_db = -15
	taps.pitch_scale = 1.58
	add_child(lamp)
	lamp.position = Vector3(-2,6.9,9.3)
	lamp.light_color = Color("ff9965")
	lamp.omni_range = 8.5
	lamp.light_energy = 0.0
	_make_receiver()
	bird.hide()
	_light(Vector3(12.1,3.95,21.2),"a4d7ff",2.0,9)
	_light(Vector3(16.12,3.28,16.54),"ffcb83",3.1,7)
	_light(Vector3(-6.58,6.88,10.02),"fff0cc",0.86,7)
	_ui()
	_frame(0.0)

func start() -> void:
	running = true
	_restart()

func start_in_room() -> void:
	running = true
	car.position = PARK
	_beat(Beat.ROOM)

func _light(pos: Vector3, color: String, energy: float, reach: float) -> void:
	var light := OmniLight3D.new()
	light.position = pos
	light.light_color = Color.html(color)
	light.light_energy = energy
	light.omni_range = reach
	add_child(light)

func _label(y: float, offset: int, size: int, color: Color, align: HorizontalAlignment) -> Label:
	var l := Label.new()
	layer.add_child(l)
	l.anchor_right = 1.0
	l.anchor_top = y
	l.anchor_bottom = y
	l.offset_left = 32
	l.offset_right = -32
	l.offset_top = offset
	l.offset_bottom = offset+size+11
	l.horizontal_alignment = align
	l.add_theme_font_size_override("font_size",size)
	l.add_theme_color_override("font_color",color)
	l.add_theme_color_override("font_outline_color",Color(0.01,0.02,0.03,0.86))
	l.add_theme_constant_override("outline_size",5)
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return l

func _ui() -> void:
	layer.layer = 45
	add_child(layer)
	layer.add_child(shade)
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	shade.color = Color.BLACK
	shade.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var gold := Color("ffdb92")
	caption = _label(0,26,19,gold,HORIZONTAL_ALIGNMENT_LEFT)
	skip = _label(0,26,16,Color("d4dee1"),HORIZONTAL_ALIGNMENT_RIGHT)
	subtitle = _label(1,-118,25,Color.WHITE,HORIZONTAL_ALIGNMENT_CENTER)
	subtitle.add_theme_stylebox_override("normal", preload("res://scripts/core/ui.gd").box(Color("070f14df"), 16, 4))
	subtitle.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	subtitle.offset_bottom = -54
	subtitle.anchor_left = 0.12
	subtitle.anchor_right = 0.88
	subtitle.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_fit_hud.call_deferred()
	get_viewport().size_changed.connect(_fit_hud)
	action = _label(1,-58,20,gold,HORIZONTAL_ALIGNMENT_CENTER)

func _fit_hud() -> void:
	var width := get_viewport().get_visible_rect().size.x
	subtitle.add_theme_font_size_override("font_size",int(clampf(width/52,16,25)))
	action.add_theme_font_size_override("font_size",int(clampf(width/56,14,20)))
	caption.add_theme_font_size_override("font_size",int(clampf(width/65,14,19)))

func _make_receiver() -> void:
	add_child(receiver)
	receiver.position = game.school.hatch.top_point()+Vector3(0,0.02,-0.46)
	car.box(receiver,Vector3(0,0.111,0),Vector3(0.62,0.222,0.325),"232d35")
	car.box(receiver,Vector3(0,0.113,0.17),Vector3(0.572,0.16,0.023),"3f5051")
	car.box(receiver,Vector3(-0.081,0.115,0.185),Vector3(0.313,0.11,0.009),car.mat("9bd2b4",0,0.4,0.82))
	for i in 2:
		car.disc(receiver,Vector3(0.142+0.083*i,0.119,0.201),0.03,0.036,"15191c")
	car.box(receiver,Vector3(0.247,0.494,-0.064),Vector3(0.009,0.62,0.009),"a8b7ad")
	var label := Label3D.new()
	label.name = "Station"
	label.pixel_size = 0.00087
	label.font_size = 52
	label.position = Vector3(-0.081,0.115,0.196)
	label.modulate = Color("172d27")
	label.outline_size = 0
	receiver.add_child(label)
	receiver.hide()

func _restore_hatch() -> void:
	var h = game.school.hatch
	h.lid_pivot.rotation.z = 0
	h.is_open = false

func _once(key: String, at: float) -> bool:
	if t<at or events.has(key): return false
	events[key] = true
	return true

func _dialogue() -> void:
	for line in Lines.CUES.get(Beat.keys()[state],[]):
		if t<line[0] or t>=line[1]: continue
		if Settings.subtitles: subtitle.text = line[3]+"    "+line[4]
		var key := str(line[0])+"_"+str(line[2])
		if last_cue!=key:
			last_cue = key
			if line[3]=="Ярик":
				speaker_started = true
				bird.say("","",line[1]-t)
			var stream = Sfx.get_stream("roll_"+line[2])
			if stream:
				voice.stream = stream
				voice.play()
		break

func _restart() -> void:
	motor.silence()
	motor.start()
	speaker_started = false
	bird.hide()
	bird.talking = 0
	bird.flying = false
	bird.walking = false
	audience.hide()
	audience.reset_scene()
	cases.reset_scene()
	cases.show()
	room_sound.reset_scene()
	voice.stop()
	taps.stop()
	receiver.hide()
	_restore_hatch()
	lamp.light_energy = 0
	game.school.set_lights(1.0)
	sky.rain.visible = true
	Sfx.set_rain(0.84)
	Sfx.set_wind(0.52)
	car.open_boot(0)
	_beat(Beat.DRIVE)

func _beat(next: int) -> void:
	state = next
	events.clear()
	last_cue = ""
	voice.stop()
	t = 0
	look = Vector2.ZERO
	aim = Vector2.ZERO
	if state == Beat.PARK:
		motor.park()
		car.position = PARK
		car.drive(17,0,0)
	if state == Beat.BOOT: motor.boot()
	if state == Beat.ROOM:
		cases.reset_scene()
		cases.hide()
		car.open_boot(0)
		bird.position = TABLE
		audience.show()
		bird.show()
		bird.face(CENTER)
		bird.rotation.y = bird.target_yaw
		sky.rain.visible = false
		Sfx.set_rain(0.15)
		Sfx.set_wind(0.08)
	if state == Beat.REPLY:
		audience.react()
		bird.face(WIDE)
	if state == Beat.EVAC:
		room_sound.play_evacuation()
		audience.evacuate()
		game.school.set_lights(0.3)
		bird.face(CENTER)
	if state == Beat.HATCH:
		room_sound.reset_scene()
		audience.hide()
		var h = game.school.hatch
		bird.position = h.center+Vector3(-0.87,game.school.F2-h.center.y,0.18)
		bird.face(h.center)
		bird.show()
		lamp.light_energy = 0
	if state == Beat.CLIMB:
		Sfx.play("metal",-16)
		bird.fly_to(game.school.hatch.center+Vector3(0.0,1.73,-0.71),2.18,game.school.hatch.center+Vector3(0,0,0))
	if state == Beat.RADIO:
		bird.flying = false
		_restore_hatch()
		receiver.show()
		receiver.get_node("Station").text = "ОЖИД."
		bird.position = game.school.hatch.top_point()+Vector3(-0.67,0.17,-0.51)
		bird.face(receiver.position+Vector3(0.22,1.018,1.56))
		bird.rotation.y=bird.target_yaw
		sky.rain.visible = true
		Sfx.set_rain(0.85)
		Sfx.set_wind(0.53)
	if state == Beat.LIVE:
		receiver.get_node("Station").text = "ЭФИР"
	if state == Beat.LATER:
		motor.silence()
		room_sound.reset_scene()
		taps.stop()
	print("[arrival] ",Beat.keys()[state])
	_frame(0)

func _input(event: InputEvent) -> void:
	if not running: return
	if event is InputEventMouseMotion and Input.mouse_mode==Input.MOUSE_MODE_CAPTURED and state in [Beat.ROOM,Beat.REPLY,Beat.BOOT]:
		var limit := 0.65 if state==Beat.ROOM else 0.18
		aim.x = clampf(aim.x-event.screen_relative.x*Settings.mouse_factor().x*0.002,-limit,limit)
		aim.y = clampf(aim.y-event.screen_relative.y*Settings.mouse_factor().y*0.002,-0.22,0.22)
	if event is InputEventMouseButton and event.pressed:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	if event is InputEventKey and event.pressed and not event.echo:
		var code: int = Settings.code(event)
		if code == KEY_F11: return
		if code == KEY_ESCAPE: Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		if code == KEY_R: _restart()
		if code == KEY_F2 and state != Beat.LATER: _beat(Beat.LATER)
		if code in [KEY_E,KEY_SPACE,KEY_ENTER]: advance()
	get_viewport().set_input_as_handled()

func advance() -> void:
	match state:
		Beat.DRIVE: _beat(Beat.PARK)
		Beat.PARK: _beat(Beat.BOOT)
		Beat.BOOT:
			if t>=1.05: _beat(Beat.LIFT)
		Beat.ROOM:
			if t>=3.7: _beat(Beat.REPLY)
		Beat.HATCH: _beat(Beat.CLIMB)
		Beat.RADIO: _beat(Beat.LIVE)

func _view(p: Vector3, target: Vector3, fov: float) -> void:
	cam.position = p
	cam.look_at(target)
	cam.rotate_y(look.x)
	cam.rotate_object_local(Vector3.RIGHT,look.y)
	cam.fov = fov

func _process(dt: float) -> void:
	if running: _frame(dt)

func _frame(dt: float) -> void:
	t += dt
	look = look.lerp(aim,1.0-exp(-dt*9))
	caption.text = ""
	action.text = ""
	subtitle.text = ""
	skip.text = "F2   К крыше"
	shade.color.a = 0
	if audience.visible: audience.animate(dt)
	_dialogue()
	if state in [Beat.DRIVE,Beat.LIVE]:
		if _once("tap1",0.08) or _once("tap2",0.33): taps.play()
	match state:
		Beat.DRIVE:
			var u := clampf(t/6.4,0,1)
			var progress := 1.5*u-0.5*u*u*u
			car.position = PARK+Vector3(0,0,17*(1-progress))
			var brake := smoothstep(0.62,0.87,u)*(1-smoothstep(0.89,1.0,u))
			car.drive(progress*17,1-u*u,brake)
			motor.arrival(u, dt, brake)
			if t<2.55:
				_view(car.position+Vector3(-3.12-u,0.82+u,-4.18+u),car.position+Vector3(0,0.8,0),35)
			else:
				var k := smoothstep(2.55,6.4,t)
				_view(car.position+Vector3(2.75-1.13*k,1.93-0.32*k,6.15-0.85*k),car.position+Vector3(-0.28,1.58,-1.37),47)
			shade.color.a = 1.0-smoothstep(0,0.54,t)
			caption.text = "КВАРТАЛ  01     /     ПЕРЕКЛИЧКА"
			action.text = "Пробел   Пропустить поездку"
			if u>=1: _beat(Beat.PARK)
		Beat.PARK:
			_view(PARK+Vector3(1.62,1.61,5.3),PARK+Vector3(-0.28,1.58,-1.37),47)
			action.text = "E   Открыть багажник"
		Beat.BOOT:
			var k := smoothstep(0,1.05,t)
			car.open_boot(k)
			_view(PARK+Vector3(1.62,1.61,5.3).lerp(Vector3(0.16,1.39,3.18),k),PARK+Vector3(-0.28,1.58,-1.37).lerp(Vector3(0,1.052,1.32),k),47-8*k)
			if k>=1: action.text = "Мышь   Осмотреться      E   Забрать кофры"
		Beat.LIFT:
			cases.lift(t,dt)
			var k := smoothstep(0,0.73,t)
			var lean := smoothstep(1.7,2.74,t)*(1-smoothstep(2.97,4.29,t))
			var p := Vector3(0.16,1.39,3.18).lerp(Vector3(0.38,1.46,3.61),k)
			p += Vector3(-0.18,-0.151,-1.22)*lean
			p.y -= 0.036*sin(PI*smoothstep(3.1,3.72,t))
			var aim_at := Vector3(0,1.052,1.32).lerp(Vector3(-0.23,1.12,1.825),k).lerp(Vector3(0.18,1.0,1.645),lean)
			_view(PARK+p,PARK+aim_at,39+12*k+6*lean)
			shade.color.a = smoothstep(4.35,4.91,t)
			if t>=4.99:
				Sfx.play("boot1",-16)
				_beat(Beat.ROOM)
		Beat.ROOM:
			caption.text = "КАБИНЕТ  203" if t<3.7 else "ПО ОТЧЁТУ ВЫВЕЗЕНЫ    74 / 74"
			_view(WIDE,CENTER,67)
			shade.color.a = 1-smoothstep(0,0.58,t)
			if t>=3.7: action.text = "Мышь   Осмотреться      E   Прислушаться"
		Beat.REPLY:
			var k := smoothstep(5.96,6.82,t)*(1-smoothstep(8.8,9.77,t))+smoothstep(12.1,13.22,t)
			var push := smoothstep(3.3,4.6,t)*(1-smoothstep(5.1,6.1,t))
			var target := CENTER.lerp(audience.seats[2].node.global_position+Vector3(0,1.68,0),push)
			if (t>=1.86 and t<2.59) or (t>=10.67 and t<11.40): caption.text="ГРОМКАЯ СВЯЗЬ     /     [кашель]"
			_view(WIDE.lerp(Vector3(-6.93,6.02,9.82),k),target.lerp(bird.position+Vector3(0,0.69,0),k),67-20*k-20*push)
			if _once("ask",3.85): audience.ask_question()
			if _once("speaker",8.93): bird.face(CENTER)
			if _once("turn",12.46): bird.face(WIDE)
			if t>=18.47: _beat(Beat.EVAC)
		Beat.EVAC:
			lamp.light_energy = 0.82*smoothstep(0.4,0.8,t)
			shade.color.a = 0.92*(1.0-smoothstep(0.1,0.56,t))+smoothstep(17.65,18.17,t)
			if t<2.91:
				_view(WIDE+Vector3(0.12*t,0.038*sin(t*7),0),CENTER,66)
			elif t<6.6:
				_view(Vector3(-17.26,6.21,9.31),Vector3(-10.4,5.58,8.63),61)
			elif t<11.75:
				_view(Vector3(-15.7,6.6,2.92),Vector3(-7.7,5.41,5.25),56)
			else:
				_view(Vector3(6.42,6.78,3.0),Vector3(-3.8+smoothstep(12.0,17.0,t)*6.1,5.5,4.95),54)
			if t>=18.23: _beat(Beat.HATCH)
		Beat.HATCH:
			var c: Vector3 = game.school.hatch.center
			_view(c+Vector3(-1.66,-2.47,0.62),c+Vector3(0,-1.62,0),68)
			shade.color.a = 1-smoothstep(0,0.42,t)
			action.text = "E   Подняться за Яриком"
		Beat.CLIMB:
			var h = game.school.hatch
			var c: Vector3 = h.center
			h.lid_pivot.rotation.z = 1.83*smoothstep(0.1,0.89,t)
			var k := smoothstep(0.52,1.59,t)
			var rise := smoothstep(1.61,5.64,t)
			var p := Vector3(-1.66,-2.47,0.62).lerp(Vector3(-0.086,-2.47,0.0),k)
			p.y += rise*4.83+0.037*sin(rise*TAU*7)
			p.z -= smoothstep(5.03,6.14,t)*0.99
			for i in 7:
				if _once("step%d"%i,1.72+i*0.54): Sfx.play("rung%d"%(i%2),-16)
			var tilt := smoothstep(4.01,5.91,t)
			var forward := Vector3(0.49,0.87,-0.12).lerp(Vector3(0.19,-0.18,-1),tilt)
			var intro_dir := Vector3(1.66,0.85,-0.62).normalized()
			_view(c+p,c+p+intro_dir.lerp(forward,smoothstep(0,1.03,t)),68-10*tilt)
			shade.color.a = smoothstep(5.53,6.08,t)
			if t>=6.13: _beat(Beat.RADIO)
		Beat.RADIO,Beat.LIVE:
			var p := receiver.position
			_view(p+Vector3(0.22,1.018,1.56),p+Vector3(-0.274,0.531,0),54)
			bird.face(cam.position)
			if state==Beat.RADIO:
				shade.color.a = 1-smoothstep(0,0.5,t)
				action.text = "E   Выйти в эфир"
			else:
				if _once("rx",3.47): receiver.get_node("Station").text = "ПРИЁМ"
				if t>=7.83: _beat(Beat.LATER)
		Beat.LATER:
			skip.text = ""
			shade.color.a = smoothstep(0,0.38,t)
			if t>=0.39: subtitle.text = "КВАРТАЛ 01     /     ОТВЕТ СО СТАДИОНА"
			if t>=1.68: _resume_roof()

	subtitle.visible = not subtitle.text.is_empty()
	action.text = action.text.replace("E   ", Settings.key_name(KEY_E) + "   ").replace("Пробел   ", Settings.key_name(KEY_SPACE) + "   ")

func _resume_roof() -> void:
	running = false
	for node in modes: node.process_mode = modes[node]
	game.set_process(true)
	game.school.set_lights(lights)
	game.yarik.show()
	game.ui.show()
	sky.rain.visible = true
	sky.freeze = false
	sky.set_time(sky_time)
	Sfx.set_rain(1.0)
	Sfx.set_wind(1.0)
	# При обычном старте старой игры PlayerSpawn находится внизу.
	var spawn: Node3D = game._mk("RoofSpawn")
	var toward := -spawn.global_basis.z
	game.player.reset_to(Transform3D(Basis(),spawn.global_position+Vector3.UP*0.09),atan2(-toward.x,-toward.z),-0.08)
	game.yarik.global_position = game.school.hatch.top_point()+Vector3(-0.67,0.17,-0.51)
	game.yarik.face(game.player.global_position)
	game.yarik.rotation.y = game.yarik.target_yaw
	game.player.cam.current = true
	if not OS.get_cmdline_user_args().has("--nomouse"): Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	_restore_hatch()
	game.story.set_meta("rollcall",true)
	game.start_after_loading()
	print("[arrival] roof restored")
	queue_free()
