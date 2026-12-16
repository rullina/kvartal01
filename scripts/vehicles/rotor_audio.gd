extends AudioStreamPlayer3D
## Синтез звука винтов: удары лопастей (шум через фильтр с огибающей на частоте
## прохода лопасти) + гул + свист турбины. rpm 0..1. Доплер — через AudioStreamPlayer3D.

var blade_hz := 22.0
var rpm := 1.0
var heavy := false
var _ph := 0.0
var _lp := 0.0
var _lp2 := 0.0
var _wph := 0.0
var _gen: AudioStreamGeneratorPlayback
const RATE := 22050.0

func _ready() -> void:
	var g := AudioStreamGenerator.new()
	g.mix_rate = RATE; g.buffer_length = 0.2
	stream = g
	unit_size = 34.0 if heavy else 28.0
	max_db = 6.0
	doppler_tracking = AudioStreamPlayer3D.DOPPLER_TRACKING_PHYSICS_STEP
	play()
	_gen = get_stream_playback()

func _process(_dt: float) -> void:
	if _gen == null: return
	var n := _gen.get_frames_available()
	var slow := Engine.time_scale < 0.9
	var f := blade_hz * rpm * (0.7 if slow else 1.0)
	var whine := (1450.0 if heavy else 1850.0) * rpm * (0.75 if slow else 1.0)
	var cut := 0.18 if heavy else 0.24
	for i in n:
		_ph += f / RATE
		if _ph >= 1.0: _ph -= 1.0
		var env := exp(-_ph * 7.0)
		var nz := randf() * 2.0 - 1.0
		_lp += (nz - _lp) * cut
		_lp2 += (_lp - _lp2) * cut
		_wph += whine / RATE
		if _wph >= 1.0: _wph -= 1.0
		var thump := _lp2 * env * 2.4
		var hum := sin(_ph * TAU) * 0.18 * env
		var w := sin(_wph * TAU) * 0.025
		var s := (thump + hum + w) * clampf(rpm * 1.3, 0.0, 1.0)
		_gen.push_frame(Vector2(s, s))
