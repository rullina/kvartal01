extends RefCounted
## Шины звука. Строятся в коде при старте (идемпотентно), чтобы не трогать project.godot.
##
## Порядок важен: приёмник в AudioServer должен быть левее источника.
## Voice и UI обходят приглушение и ФНЧ на Mix, но проходят лимитер Master.
const SEND := {
	"Mix": "Master", "Near": "Mix", "World": "Mix", "Cars": "World", "CarImpacts": "World", "Heli": "World", "Booms": "World",
	"Guns": "Mix", "RoomShots": "Guns", "YardShots": "Guns", "Tails": "Guns", "FarShots": "Guns",
	"Occluded": "World", "HiddenHeli": "Heli", "HiddenGuns": "Guns", "HiddenBooms": "Booms",
	"Distant": "Mix", "Ambience": "Mix", "Rain_Asphalt": "Ambience",
	"Rain_Metal": "Ambience", "Rain_Leaves": "Ambience", "Rain_Grass": "Ambience", "Rain_Water": "Ambience",
	"Rain_Roof": "Ambience", "Voice": "Master", "UI": "Master",
}
const OCCLUDED := {"World": "Occluded", "Heli": "HiddenHeli", "Guns": "HiddenGuns", "Booms": "HiddenBooms"}

static func build() -> void:
	if AudioServer.get_bus_index("World") != -1: return
	for n in SEND:
		AudioServer.add_bus()
		AudioServer.set_bus_name(AudioServer.bus_count - 1, n)
	for n in SEND:
		AudioServer.set_bus_send(idx(n), SEND[n])
	AudioServer.set_bus_volume_db(idx("Ambience"), -1.0)
	_master()
	_near(); _world(); _guns(); _booms(); _tails(); _occluded(); _distant(); _rain(); _voice()

static func idx(n: String) -> int: return AudioServer.get_bus_index(n)

static func add(bus: String, fx: AudioEffect) -> AudioEffect:
	AudioServer.add_bus_effect(idx(bus), fx)
	return fx

static func _master() -> void:
	var c := AudioEffectCompressor.new()
	c.threshold = -6.0; c.ratio = 2.0; c.attack_us = 5000.0; c.release_ms = 250.0; c.gain = 0.0
	add("Master", c)
	var l := AudioEffectHardLimiter.new(); l.ceiling_db = -0.5; l.pre_gain_db = 0.0; l.release = 0.12
	add("Master", l)
	# контузия: ФНЧ на Mix (мир без голоса, UI и звона в ушах), выключен в покое
	var lp := AudioEffectLowPassFilter.new(); lp.cutoff_hz = 20000.0; lp.resonance = 0.6
	add("Mix", lp)
	AudioServer.set_bus_effect_enabled(idx("Mix"), 0, false)

## «Двор»: колодец из панелек. Ранние отражения 70–230 мс с разных сторон + плотный хвост.
static func _yard(bus: String, wet: float, room: float) -> void:
	var d := AudioEffectDelay.new()
	d.dry = 1.0
	d.tap1_active = true; d.tap1_delay_ms = 95.0; d.tap1_level_db = -19.0; d.tap1_pan = -0.65
	d.tap2_active = true; d.tap2_delay_ms = 170.0; d.tap2_level_db = -22.0; d.tap2_pan = 0.7
	d.feedback_active = false; d.feedback_delay_ms = 235.0; d.feedback_level_db = -17.0; d.feedback_lowpass = 2600.0
	add(bus, d)
	var r := AudioEffectReverb.new()
	r.room_size = room; r.damping = 0.42; r.spread = 1.0; r.hipass = 0.12
	r.predelay_msec = 45.0; r.predelay_feedback = 0.35; r.dry = 1.0; r.wet = wet
	add(bus, r)

static func _near() -> void:
	var r := AudioEffectReverb.new()
	r.room_size = 0.4; r.damping = 0.5; r.spread = 1.0; r.hipass = 0.2; r.predelay_msec = 30.0
	r.dry = 1.0; r.wet = 0.05
	add("Near", r)

static func _world() -> void:
	_yard("World", 0.09, 0.55)
	add("Cars", AudioEffectLowPassFilter.new())
	AudioServer.set_bus_effect_enabled(idx("Cars"), 0, false)
	add("CarImpacts", AudioEffectLowPassFilter.new())
	AudioServer.set_bus_effect_enabled(idx("CarImpacts"), 0, false)

static func _guns() -> void:
	var eq := AudioEffectEQ6.new()
	eq.set_band_gain_db(0, 1.5)   # 32 Гц
	eq.set_band_gain_db(1, 3.0)   # 100 Гц — удар
	eq.set_band_gain_db(2, -2.0)  # 320 Гц — убрать «картон»
	eq.set_band_gain_db(3, 1.0)
	eq.set_band_gain_db(4, 2.0)   # 3.2 кГц — щелчок
	eq.set_band_gain_db(5, 1.0)
	add("Guns", eq)
	var c := AudioEffectCompressor.new()
	c.threshold = -12.0; c.ratio = 2.5; c.attack_us = 12000.0; c.release_ms = 80.0; c.gain = 3.5
	add("Guns", c)
	# Отдельные возвраты сохраняют затухание предыдущего выстрела при переходе через дверь.
	_yard("YardShots", 0.16, 0.72)
	var early := AudioEffectDelay.new()
	early.tap1_active = true; early.tap1_delay_ms = 27.0; early.tap1_level_db = -10.0; early.tap1_pan = -0.45
	early.tap2_active = true; early.tap2_delay_ms = 53.0; early.tap2_level_db = -15.0; early.tap2_pan = 0.5
	early.feedback_active = false
	add("RoomShots", early)

static func _booms() -> void:
	var eq := AudioEffectEQ6.new()
	eq.set_band_gain_db(0, 7.0); eq.set_band_gain_db(1, 5.0); eq.set_band_gain_db(2, -1.5)
	eq.set_band_gain_db(4, 1.5)
	add("Booms", eq)
	var dist := AudioEffectDistortion.new()
	dist.mode = AudioEffectDistortion.MODE_ATAN; dist.drive = 0.08; dist.pre_gain = 0.0; dist.post_gain = -1.0
	dist.keep_hf_hz = 6000.0
	add("Booms", dist)
	var c := AudioEffectCompressor.new()
	c.threshold = -10.0; c.ratio = 2.5; c.attack_us = 15000.0; c.release_ms = 250.0; c.gain = 1.0
	add("Booms", c)

static func _tails() -> void:
	var lp := AudioEffectLowPassFilter.new(); lp.cutoff_hz = 2400.0
	add("Tails", lp)
	var r := AudioEffectReverb.new()
	r.room_size = 0.6; r.damping = 0.6; r.spread = 1.0; r.dry = 1.0; r.wet = 0.12; r.predelay_msec = 20.0
	add("Tails", r)

static func _occluded() -> void:
	var lp := AudioEffectLowPassFilter.new(); lp.cutoff_hz = 900.0; lp.resonance = 0.5
	for bus in OCCLUDED.values():
		add(bus, lp)
		AudioServer.set_bus_volume_db(idx(bus), -7.0)

static func _distant() -> void:
	var lp := AudioEffectLowPassFilter.new(); lp.cutoff_hz = 1800.0
	add("Distant", lp); add("FarShots", lp)
	var r := AudioEffectReverb.new()
	r.room_size = 0.75; r.damping = 0.6; r.spread = 1.0; r.dry = 0.9; r.wet = 0.25; r.predelay_msec = 80.0
	add("Distant", r); add("FarShots", r)

static func _rain() -> void:
	# асфальт: ровное шипение без самого верха
	var lp := AudioEffectLowPassFilter.new(); lp.cutoff_hz = 7000.0; add("Rain_Asphalt", lp)
	# жесть (крыши гаражей, машины, отливы): звонкий стук
	var hp := AudioEffectHighPassFilter.new(); hp.cutoff_hz = 700.0; add("Rain_Metal", hp)
	var eqm := AudioEffectEQ6.new(); eqm.set_band_gain_db(4, 8.0); eqm.set_band_gain_db(5, 4.0); add("Rain_Metal", eqm)
	var dm := AudioEffectDistortion.new(); dm.mode = AudioEffectDistortion.MODE_LOFI; dm.drive = 0.12
	dm.post_gain = -2.0; add("Rain_Metal", dm)
	# листва: мягкий шелест
	var bp := AudioEffectBandPassFilter.new(); bp.cutoff_hz = 1800.0; bp.resonance = 0.3; add("Rain_Leaves", bp)
	# трава/земля: глухо
	var lg := AudioEffectLowPassFilter.new(); lg.cutoff_hz = 2200.0; add("Rain_Grass", lg)
	# лужи: ниже и «булькающе»
	var lw := AudioEffectLowPassFilter.new(); lw.cutoff_hz = 3000.0; add("Rain_Water", lw)
	var eqw := AudioEffectEQ6.new(); eqw.set_band_gain_db(2, 5.0); add("Rain_Water", eqw)
	# под крышей/козырьком: барабанит сверху
	var lr := AudioEffectLowPassFilter.new(); lr.cutoff_hz = 750.0; add("Rain_Roof", lr)
	var eqr := AudioEffectEQ6.new(); eqr.set_band_gain_db(1, 7.0); add("Rain_Roof", eqr)
	var amb := AudioEffectReverb.new(); amb.room_size = 0.6; amb.dry = 1.0; amb.wet = 0.12; amb.hipass = 0.3
	add("Ambience", amb)

static func _voice() -> void:
	var c := AudioEffectCompressor.new()
	c.threshold = -14.0; c.ratio = 2.5; c.attack_us = 3000.0; c.release_ms = 120.0; c.gain = 2.0
	add("Voice", c)
	var eq := AudioEffectEQ6.new(); eq.set_band_gain_db(0, -4.0); eq.set_band_gain_db(4, 1.0)
	add("Voice", eq)

## Приглушение под голос (duck 0..1) и контузия (muffle 0..1).
static func apply_mix(duck: float, muffle: float) -> void:
	var mi := idx("Mix")
	AudioServer.set_bus_volume_db(mi, -16.0 * duck - 12.0 * muffle)
	var on := muffle > 0.01
	if AudioServer.is_bus_effect_enabled(mi, 0) != on:
		AudioServer.set_bus_effect_enabled(mi, 0, on)
	if on:
		var lp := AudioServer.get_bus_effect(mi, 0) as AudioEffectLowPassFilter
		lp.cutoff_hz = 20000.0 * pow(0.02, muffle)
