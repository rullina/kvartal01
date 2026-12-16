extends Node3D
## Один узел на машину. Петли следуют за кузовом и занимают голос только пока слышны.
var engine := preload("engine.gd").new()
var brakes := preload("brakes.gd").new()
var contact := preload("contact.gd").new()
var road := preload("road.gd").new()
var mechanics := preload("mechanics.gd").new()
var kind := "niva"
var running := false
var loops: Dictionary[AudioStream, AudioStreamPlayer3D] = {}
var _last_speed := 0.0
var _cabin := 0.0

func source(clip: AudioStream, at: Vector3) -> AudioStreamPlayer3D:
	var p := AudioStreamPlayer3D.new()
	p.stream = clip
	p.position = at
	p.bus = &"Cars"
	p.unit_size = 5.5
	p.max_distance = 220.0
	p.attenuation_filter_db = -18.0
	p.doppler_tracking = AudioStreamPlayer3D.DOPPLER_TRACKING_PHYSICS_STEP
	add_child(p)
	return p

func shot(clip: AudioStream, at: Vector3, db: float, pitch := 1.0, bus: StringName = &"Cars") -> AudioStreamPlayer3D:
	var p := source(clip, at)
	p.bus = bus
	p.volume_db = db
	p.max_db = db
	p.pitch_scale = pitch
	p.finished.connect(p.queue_free)
	p.play()
	return p

func layer(clip: AudioStream, at: Vector3, gain: float, pitch: float) -> void:
	var p: AudioStreamPlayer3D = loops.get(clip)
	if gain < 0.001:
		if p and p.playing: p.stop()
		return
	if not p:
		p = source(clip, at)
		loops[clip] = p
	p.position = at
	p.volume_linear = gain
	# Ограничиваем усиление ближе unit_size, в частности при посадке за руль.
	p.max_db = p.volume_db
	p.pitch_scale = clampf(pitch, 0.62, 1.65)
	if not p.playing: p.play()

func start(profile := "niva") -> void:
	if running: return
	kind = profile
	running = true
	_last_speed = 0.0
	engine.rpm = 850.0
	engine.load_factor = 0.0

func silence() -> void:
	running = false
	contact.stop()
	road = preload("road.gd").new()
	mechanics.gear = 0
	brakes = preload("brakes.gd").new()
	for p in loops.values(): p.stop()
	_cabin_mix(0.0)

func _exit_tree() -> void:
	_cabin_mix(0.0)

func _cabin_mix(amount: float) -> void:
	if amount == _cabin: return
	_cabin = amount
	var bus := AudioServer.get_bus_index(&"Cars")
	var lp := AudioServer.get_bus_effect(bus, 0) as AudioEffectLowPassFilter
	lp.cutoff_hz = 20000.0 * pow(0.09, amount)
	AudioServer.set_bus_volume_db(bus, -5.5*amount)
	AudioServer.set_bus_effect_enabled(bus, 0, amount > 0.0)
	var impacts := AudioServer.get_bus_index(&"CarImpacts")
	var impact_filter := AudioServer.get_bus_effect(impacts, 0) as AudioEffectLowPassFilter
	impact_filter.cutoff_hz = 20000.0 * pow(0.28, amount)
	AudioServer.set_bus_volume_db(impacts, -2.0*amount)
	AudioServer.set_bus_effect_enabled(impacts, 0, amount > 0.0)

func drive(car, inside: bool, dt: float) -> void:
	if not running: return
	_cabin_mix(move_toward(_cabin, float(inside), dt*7.0))
	var gain := mechanics.drive(self, car.gear, dt)
	engine.mix(self, dt, car.rpm, car.gas, car.shift, gain)
	road.drive(self, car, dt)
	brakes.drive(self, car, dt)
	contact.update(self, dt)

func bottomed(point: Vector3, rate: float) -> void:
	if running: road.bump(self, to_local(point), rate)

func impact(point: Vector3, normal: Vector3, impulse: float, slide: float, car: RigidBody3D) -> void:
	if not running: return
	contact.hit(self, to_local(point), global_basis.inverse()*normal, impulse/car.mass, slide, _cabin > 0.5)

## Машины на кривой не имеют трансмиссии. Используем скорость и её производную.
func route(speed: float, dt: float, level := -1.0, gain := 1.0) -> void:
	if not running: return
	var acceleration := (speed-_last_speed)/maxf(dt, 0.001)
	_last_speed = speed
	var gas := clampf(speed/26.0+acceleration*0.09, 0.0, 1.0) if level < 0 else level
	var rpm := 850.0+speed*(165.0 if kind == "swat" else 210.0)
	engine.mix(self, dt, minf(rpm, 5100.0), gas, 0.0, gain)
	brakes.mix(self, dt, speed, smoothstep(1.0, 7.5, -acceleration)*gain)
	road.mix(self, dt, speed, Vector4(gain*gain, 0, 0, 0))

func arrival(u: float, dt: float, pressure: float) -> void:
	if not running: return
	var k := 1.0-u*u
	engine.mix(self, dt, 850.0+1120.0*k, 0.42*(1.0-smoothstep(0.4, 0.75, u)), 0.0, 1.0)
	var speed := 17.0*1.5*k/6.4
	brakes.mix(self, dt, speed, pressure)
	road.mix(self, dt, speed, Vector4(0, 1, 0, 0))

func park() -> void:
	if not running: return
	silence()
	mechanics.key(self, false)

func boot() -> void:
	mechanics.door(self, mechanics.BOOT, false)
