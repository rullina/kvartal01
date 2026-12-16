extends RefCounted
## Тихая оригинальная музыкальная петля для меню. Затухание на обоих концах.
static var _stream: AudioStreamWAV

static func loop() -> AudioStreamWAV:
	if _stream: return _stream
	const RATE := 16000
	const NOTES := [146.83, 220.00, 329.63, 293.66, 130.81, 196.00, 246.94, 220.00]
	var samples := PackedByteArray()
	samples.resize(16 * RATE * 2)
	for i in 16 * RATE:
		var t := float(i) / RATE
		var k := floori(t / 2.0)
		var value := 0.0
		for j in range(maxi(k - 2, 0), k + 1):
			var age := t - 2.0 * j
			var phase: float = age * TAU * NOTES[j]
			var envelope := smoothstep(0, 0.14, age) * exp(-age * 0.73) * (1.0 - smoothstep(5, 6, age))
			value += (sin(phase) + 0.29 * sin(phase * 2.006)) * envelope
		value *= 1.0 - smoothstep(14.8, 16.0, t)
		samples.encode_s16(i * 2, roundi(value * 13500.0))
	_stream = AudioStreamWAV.new()
	_stream.mix_rate = RATE
	_stream.format = AudioStreamWAV.FORMAT_16_BITS
	_stream.data = samples
	_stream.loop_mode = AudioStreamWAV.LOOP_FORWARD
	_stream.loop_end = 16 * RATE
	return _stream
