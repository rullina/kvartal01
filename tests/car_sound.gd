extends SceneTree
## Стенд 60 Гц с настоящим шасси на стоянке и заданными показаниями приборов.
const Chassis = preload("res://scripts/vehicles/drive/chassis.gd")
const Audio = preload("res://scripts/vehicles/drive/sound.gd")
const Road = preload("res://scripts/sound/car/road.gd")
const Mechanics = preload("res://scripts/sound/car/mechanics.gd")
const Contact = preload("res://scripts/sound/car/contact.gd")
const Damage = preload("res://scripts/vehicles/niva/damage.gd")
const Brakes = preload("res://scripts/sound/car/brakes.gd")
const Bank = preload("res://scripts/sound/car/engine.gd")
const DT := 1.0/60.0
var failures := 0
var car := Chassis.new()
var sound := Audio.new()
var camera := Camera3D.new()

func _initialize() -> void:
	run.call_deferred()

func check(ok: bool, what: String) -> void:
	if not ok:
		push_error(what)
		failures += 1

func audible(clip: AudioStream) -> bool:
	return sound.loops.has(clip) and sound.loops[clip].playing

func hold(ticks: int, inside := false) -> void:
	for i in ticks:
		sound.drive(car, inside, DT)
		await physics_frame

func run() -> void:
	root.add_child(camera)
	camera.position = Vector3(0, 1.4, 4.2)
	car.configure(preload("res://scripts/vehicles/drive/niva.tres"))
	root.add_child(car)
	car.add_child(sound)
	sound.setup(car)
	# Базовые WAV проверяются независимо от личных OGG на компьютере.
	sound.contact.allow_local = false
	car.hand = false
	for bank in [Bank.PETROL, Bank.COAST, Bank.DIESEL]:
		for row in bank:
			var wav: AudioStreamWAV = row[1]
			check(wav.loop_mode == AudioStreamWAV.LOOP_FORWARD and not wav.stereo, wav.resource_path)
	sound.active(true, -1.0)
	check(sound.get_child(-1).stream == Mechanics.OPEN and sound.get_child(-1).position.x < 0, "driver door")
	await hold(45)
	check(sound.mechanics.ignition.stream == Mechanics.START, "starter")
	await hold(100)
	check(audible(Bank.PETROL[0][1]), "idle")
	car.gas = 1.0
	for i in 150:
		car.rpm = lerpf(850, 3400, i/149.0)
		await hold(1)
	check(audible(Bank.PETROL[2][1]) and audible(Bank.PETROL[3][1]), "crossfade")
	car.gas = 0.0
	await hold(60)
	check(audible(Bank.COAST[1][1]), "overrun")
	var bus := AudioServer.get_bus_index(&"Cars")
	await hold(65, true)
	check(AudioServer.is_bus_effect_enabled(bus, 0) and AudioServer.get_bus_volume_db(bus)<-5, "cab")
	car.gas = 1.0
	for i in 90:
		car.rpm = lerpf(3400, 6100, i/89.0)
		await hold(1)
	var peak := 0.0
	var low := 1.0
	for i in 45:
		await hold(1)
		var gain := sound.loops[Bank.PETROL[-1][1]].volume_linear
		peak = maxf(peak, gain)
		low = minf(low, gain)
	check(peak > low*2.0 and low > 0.0, "limiter")
	check(not AudioServer.is_bus_effect_enabled(bus, 0), "cab reset")
	await test_brakes()
	await test_road()
	await test_contact()
	sound.active(false, 1.0)
	check(sound.mechanics.ignition.stream == Mechanics.STOP, "shutdown")
	await hold(85)
	for p in sound.loops.values():
		check(not p.playing and p.bus == &"Cars" and p.doppler_tracking != 0, "stop and 3D")
	sound.start("swat")
	for i in 90:
		sound.route(9.0, DT)
		await physics_frame
	check(audible(Bank.DIESEL[2][1]), "diesel")
	sound.silence()
	test_visual_glass()
	car.queue_free()
	camera.queue_free()
	# --fixed-fps обгоняет поток звука. Даём ему освободить остановленные голоса.
	for i in 12:
		OS.delay_msec(10)
		await process_frame
	print("[car_sound] failures=", failures)
	quit(failures)

func test_brakes() -> void:
	car.gas = 0.0
	car.rpm = 1550
	car.contacts = 4
	car.linear_velocity = Vector3.FORWARD*5.0
	car.brake = 0.8
	for w in car.wheels:
		w.touching = true
		w.load_n = 2800.0
	await hold(35)
	check(audible(Brakes.PADS) and not audible(Brakes.SKID), "pads without lock")
	car.brake = 0.0
	car.hand = true
	for w in car.wheels:
		if w.hub.z > 0:
			w.slip_ratio = -1.0
			w.slip_angle = 0.28
			w.slip = 0.8
	await hold(40)
	check(audible(Brakes.SKID) and audible(Brakes.CORNER), "handbrake turn")
	car.hand = false
	for w in car.wheels: w.surface = 3
	await hold(40)
	check(not audible(Brakes.SKID) and not audible(Brakes.CORNER), "no asphalt squeal on gravel")
	car.linear_velocity = Vector3.ZERO

func test_contact() -> void:
	var at := Vector3(0.5, 0.8, -1.8)
	var last_db := -80.0
	for pair in [[0.55, Contact.TAP], [2.2, Contact.DENT], [4.1, Contact.CRUSH]]:
		car.impact.emit(at, Vector3.BACK, car.mass*pair[0], 0.0)
		var p := sound.get_child(-1) as AudioStreamPlayer3D
		check(p.stream == pair[1] and p.volume_db > last_db and p.bus == &"CarImpacts", "Jolt impulse to bank/level")
		last_db = p.volume_db
		await hold(54)
	await hold(16, true)
	car.impact.emit(at, Vector3.BACK, car.mass*6.8, 0.0)
	check(sound.get_child(-1).stream == Contact.CAB, "windscreen has no shattering sound")
	var side_at := Vector3(0.7,1.0,0.0)
	car.impact.emit(side_at, Vector3.LEFT, car.mass*6.8, 0.0)
	check(sound.get_child(-2).stream == Contact.CAB and sound.get_child(-1).stream == Contact.GLASS, "cab side crash")
	await hold(70, true)
	var count := sound.get_child_count()
	car.impact.emit(side_at, Vector3.LEFT, car.mass*6.8, 0.0)
	check(sound.get_child_count() == count+1, "glass once")
	await hold(70)
	for i in 5:
		car.impact.emit(at, Vector3.LEFT, 40.0, 7.0)
		await hold(10)
		check(audible(Contact.SCRAPE), "sustained scrape")
	await hold(48)
	check(not audible(Contact.SCRAPE), "scrape release")

func test_visual_glass() -> void:
	var shell := Node3D.new()
	shell.position.y = 0.25
	car.add_child(shell)
	var damage := Damage.new()
	damage.enabled = true
	damage.shell = shell
	car.add_child(damage)
	var visual_sound := Audio.new()
	car.add_child(visual_sound)
	visual_sound.contact.allow_local = false
	visual_sound.setup(car, damage)
	visual_sound.start()
	var at := Vector3(0.7, 1.0, 0.0)
	car.impact.emit(shell.to_global(at), Vector3.LEFT, car.mass * 6.8, 0.0)
	check(visual_sound.get_child_count() == 1 and visual_sound.get_child(-1).stream == Contact.CRUSH, "visual car waits for glass state")
	damage.glass_state_changed.emit("WindowFront", Damage.GlassState.CRACKED, Damage.GlassState.HEAVILY_CRACKED, at)
	damage.glass_state_changed.emit("WindowDoorL", Damage.GlassState.GOOD, Damage.GlassState.CRACKED, at)
	check(visual_sound.get_child_count() == 1, "cracks do not sound like shattered glass")
	damage.glass_state_changed.emit("WindowDoorL", Damage.GlassState.CRACKED, Damage.GlassState.BROKEN, at)
	var shard_sound := visual_sound.get_child(-1) as AudioStreamPlayer3D
	check(visual_sound.get_child_count() == 2 and shard_sound.stream == Contact.GLASS and shard_sound.bus == &"CarImpacts", "visual pane break sound")
	check(shard_sound.global_position.is_equal_approx(shell.to_global(at)), "pane break follows the damaged panel")
	visual_sound.silence()

func test_road() -> void:
	car.linear_velocity = Vector3.FORWARD*12.0
	car.rpm = 2650.0
	for w in car.wheels:
		w.slip = 0.0
		w.slip_angle = 0.0
		w.slip_ratio = 0.0
	car.gear = 2
	await hold(1)
	check(sound.get_child(-1).stream == Mechanics.UP and sound.get_child(-1).volume_db <= -14.0, "quiet shift up")
	for index in 4:
		for w in car.wheels: w.surface = index
		await hold(75)
		check(audible(Road.TRACKS[index]), "rolling %d" % index)
		check(not audible(Road.TRACKS[(index+3)%4]), "surface fade")
		if index == 2:
			car.bottomed.emit(car.wheels[0].hub, 1.8)
			check(sound.get_child(-1).stream == Road.SPRING, "suspension")
	for w in car.wheels: w.surface = 1 if w.hub.x > 0 else 2
	await hold(45)
	check(audible(Road.TRACKS[1]) and audible(Road.TRACKS[2]), "mixed surfaces")
	for w in car.wheels: w.touching = false
	car.contacts = 0
	await hold(45)
	for clip in Road.TRACKS: check(not audible(clip), "airborne")
	car.linear_velocity = Vector3.ZERO
	car.gear = -1
	car.rpm = 850.0
	await hold(1)
	check(sound.get_child(-1).stream == Mechanics.SELECT and sound.get_child(-1).volume_db <= -16.0, "quiet reverse")
	await hold(45)
