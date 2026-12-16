extends Node
## Мост между свободным вступлением и машиной. E вне дверей остаётся пешим.
const Car = preload("chassis.gd")
var car := Car.new()
var view := preload("view.gd").new()
var game
var player
var opening
var driving := false
var pending := false
var side := 1.0
var masks := Vector2i.ZERO
var modes := {}
var capsule := CapsuleShape3D.new()
var hud := CanvasLayer.new()
var prompt := Label.new()
var debug := Label.new()
var telemetry := false
var message_time := 0.0
var pad := -1

func install(arrival: Node) -> void:
	opening = arrival
	game = arrival.game
	player = game.player
	arrival.add_child(self)
	process_physics_priority = -5
	capsule.radius = player.shape.shape.radius
	capsule.height = player.HEIGHT
	car.configure(preload("niva.tres"))
	car.transform = arrival.car.transform
	arrival.add_child(car)
	car.ground.capture(game.district)
	arrival.car.reparent(car)
	car.add_child(view)
	view.setup(car,arrival.car)
	add_child(hud)
	hud.layer = 46
	for label: Label in [prompt,debug]:
		hud.add_child(label)
		label.add_theme_font_size_override("font_size",19)
		label.add_theme_constant_override("outline_size",6)
	debug.position = Vector2(24,80)
	prompt.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	prompt.offset_top = -90
	prompt.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	telemetry = "--drive-debug" in OS.get_cmdline_user_args()

func _input(event: InputEvent) -> void:
	if not opening.walking: return
	if driving and event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		view.orbit(event.screen_relative * Settings.mouse_factor())
		get_viewport().set_input_as_handled()
		return
	if driving and event is InputEventMouseButton and event.pressed:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	if not event.is_pressed() or event.is_echo(): return
	var key := 0
	if event is InputEventKey:
		key = Settings.code(event)
	elif event is InputEventJoypadButton:
		pad = event.device
		if event.button_index == JOY_BUTTON_Y: key = KEY_E
		if event.button_index == JOY_BUTTON_RIGHT_STICK: key = KEY_C
	if key == KEY_E and (driving or _near()):
		pending = true
	elif driving and key == KEY_C: view.toggle()
	elif driving and key == KEY_F6: telemetry = not telemetry
	else: return
	get_viewport().set_input_as_handled()

func _near() -> bool:
	if not player.controls_enabled or player.is_downed or player.in_hatch or player.climbing: return false
	var p := car.to_local(player.global_position)
	return absf(p.y)<0.6 and absf(p.z+0.15)<0.97 and absf(p.x)>0.83 and absf(p.x)<2.05

func _clear_path(at: Vector3, door: float) -> bool:
	var from := car.to_global(Vector3(door*0.8,0.94,-0.15))
	var query := PhysicsRayQueryParameters3D.create(from,at+Vector3.UP*0.9,
		1|2|4|16|(1<<20), [car.get_rid(),player.get_rid()])
	return car.get_world_3d().direct_space_state.intersect_ray(query).is_empty()

func _enter() -> void:
	if not _near() or car.global_basis.y.y<0.66: return
	side = signf(car.to_local(player.global_position).x)
	if not _clear_path(player.global_position,side): return
	masks = Vector2i(player.collision_layer,player.collision_mask)
	for node in [player, game.sandbox, game.demo]:
		modes[node] = node.process_mode
		node.process_mode = PROCESS_MODE_DISABLED
	player.collision_layer = 0
	player.collision_mask = 0
	player.controls_enabled = false
	player.held = false
	player.aim = false
	player.slow = false
	Engine.time_scale = 1
	player.hide()
	game.ui.hide()
	opening.car.open_boot(0)
	car.change_mode(Car.Mode.DRIVER)
	driving = true
	view.active(true, side)
	_say("%s / %s   Газ и тормоз    %s / %s   Руль    %s   Ручник\n%s   Камера    %s   Выход    F6   Данные" % [
		Settings.key_name(KEY_W), Settings.key_name(KEY_S), Settings.key_name(KEY_A), Settings.key_name(KEY_D),
		Settings.key_name(KEY_SPACE), Settings.key_name(KEY_C), Settings.key_name(KEY_E)],5)

func exit_point() -> Vector3:
	var space := car.get_world_3d().direct_space_state
	var mask := masks.y|1|2|4|16|(1<<20)
	var check := PhysicsShapeQueryParameters3D.new()
	check.shape = capsule
	check.collision_mask = mask
	check.exclude = [player.get_rid()]
	check.margin = 0.01
	for door: float in [side,-side]:
		for z: float in [-0.15,0.55,-0.8]:
			var p := car.to_global(Vector3(door*(car.spec.size.x*0.5+0.58),0,z))
			var ray := PhysicsRayQueryParameters3D.create(p+Vector3.UP*0.65,p-Vector3.UP*0.8,
				mask,[car.get_rid(),player.get_rid()])
			var hit := space.intersect_ray(ray)
			if hit.is_empty() or hit.normal.y<0.78 or not hit.collider is StaticBody3D: continue
			if hit.collider.collision_layer & 4: continue
			var feet: Vector3 = hit.position+Vector3.UP*0.065
			if not _clear_path(feet,door): continue
			check.transform = Transform3D(Basis.IDENTITY,feet+Vector3.UP*capsule.height*0.5)
			if space.intersect_shape(check,1).is_empty(): return feet
	return Vector3.INF

func restore_parked(at: Transform3D) -> void:
	pending = false
	if driving:
		for node in modes: node.process_mode = modes[node]
		modes.clear()
		player.collision_layer = masks.x
		player.collision_mask = masks.y
		view.active(false, side)
		driving = false
	car.linear_velocity = Vector3.ZERO
	car.angular_velocity = Vector3.ZERO
	car.change_mode(Car.Mode.PARK)
	car.global_transform = at
	car.reset_physics_interpolation()
	car.speed = 0.0
	car.steer = 0.0
	message_time = 0.0
	prompt.text = ""
	debug.text = ""

func _leave() -> void:
	if car.linear_velocity.length()>0.35 or car.angular_velocity.length()>0.32 or car.contacts<3:
		_say("Остановитесь для выхода")
		return
	var p := exit_point()
	if not p.is_finite():
		_say("Двери заблокированы")
		return
	car.change_mode(Car.Mode.PARK)
	driving = false
	player.reset_to(Transform3D(Basis.IDENTITY,p),car.global_rotation.y,-0.06)
	player.collision_layer = masks.x
	player.collision_mask = masks.y
	for node in modes: node.process_mode = modes[node]
	modes.clear()
	player.controls_enabled = true
	player.show()
	player.cam.current = true
	view.active(false, signf(car.to_local(p).x))
	game.ui.show()
	message_time = 0
	debug.text = ""

func _say(text: String, duration := 1.8) -> void:
	message_time = duration
	prompt.text = text

func _axis(axis: JoyAxis) -> float:
	if pad < 0: return 0
	var value := Input.get_joy_axis(pad,axis)
	return signf(value)*maxf(0,(absf(value)-0.15)/0.85)

func _physics_process(dt: float) -> void:
	if not opening.walking: return
	message_time -= dt
	if pending:
		pending = false
		if driving: _leave()
		else: _enter()
	if not driving:
		if message_time <= 0: prompt.text = Settings.key_name(KEY_E) + "   Сесть за руль" if _near() else ""
		return
	player.global_position = car.global_position
	var devices := Input.get_connected_joypads()
	if not devices.has(pad): pad = devices[0] if devices.size() else -1
	var turn := float(Settings.held(KEY_D))-float(Settings.held(KEY_A))
	var gas := maxf(float(Settings.held(KEY_W)),_axis(JOY_AXIS_TRIGGER_RIGHT))
	var stop := maxf(float(Settings.held(KEY_S)),_axis(JOY_AXIS_TRIGGER_LEFT))
	var lock := Settings.held(KEY_SPACE) or (pad>=0 and Input.is_joy_button_pressed(pad,JOY_BUTTON_A))
	if car.mode == Car.Mode.DRIVER:
		car.command(gas,stop,turn if turn else _axis(JOY_AXIS_LEFT_X),lock)
	var look := Vector2(_axis(JOY_AXIS_RIGHT_X),_axis(JOY_AXIS_RIGHT_Y))
	if look.length_squared()>0: view.orbit(look*dt*940)
	if message_time <= 0: prompt.text = Settings.key_name(KEY_E) + "   Выйти" if car.linear_velocity.length()<0.35 else ""
	debug.text = ""
	if telemetry:
		debug.text = "%3.0f км/ч   %4.0f об/мин   %s   тяга %d%%   контакт %d/4   %d мкс" % [
			absf(car.speed)*3.6,car.rpm,"R" if car.gear<0 else str(car.gear),car.gas*100,car.contacts,car.cost_us]
		for i in 4:
			var w := car.wheels[i]
			debug.text += "\n%s  %s  %4.0f Н   %+4.0f мм   букс %+.0f%%  увод %+.1f°  схожд. %+.1f°  %s" % [
				["ЛП","ЛЗ","ПП","ПЗ"][i],"●" if w.touching else "○",w.load_n,w.travel*1000,w.slip_ratio*100,rad_to_deg(w.slip_angle),rad_to_deg(w.toe),
				["асфальт","мокро","трава","грунт"][w.surface]]
		debug.text += "\nФары"
		for beam: SpotLight3D in view.model.lamps:
			var side := "левая" if beam.position.x < 0 else "правая"
			debug.text += "    %s %s" % [side, "исправна" if beam.light_energy > 0 else "разбита"]
