extends RefCounted
## Сигналы попадания и урона игроку: короткие синтезированные звуки без внешних файлов (свод 6.5, 12.9).
## Игрок слышит «я попал» (высокий щелчок), «голова» (двойной щелчок), «убил» (щелчок с глухим ударом)
## и отдельно «в меня попали» (низкий удар с шумом), которые не похожи на сэмпл `hit` у врагов.

const RATE := 44100

static func build() -> Dictionary:
	return {
		"hit_tick": _tone([[2600.0, 2600.0, 0.045, 0.55]], 0.0),
		"hit_head": _tone([[3300.0, 3300.0, 0.04, 0.55], [4400.0, 4400.0, 0.05, 0.5, 0.045]], 0.0),
		"hit_kill": _tone([[2100.0, 2100.0, 0.05, 0.5], [190.0, 70.0, 0.16, 0.9, 0.02]], 0.0),
		"hurt_player": _tone([[110.0, 48.0, 0.22, 0.95]], 0.35, 0.2),
	}

## parts: [частота начала, частота конца, длительность с, громкость, задержка с (необязательно)].
## noise — доля шума с низкочастотным фильтром, noise_len — его длительность.
static func _tone(parts: Array, noise: float, noise_len := 0.1) -> AudioStreamWAV:
	var total := 0.0
	for p in parts: total = maxf(total, (p[4] if p.size() > 4 else 0.0) + p[2])
	total = maxf(total, noise_len if noise > 0.0 else 0.0)
	var n := int(total * RATE) + 64
	var buf := PackedFloat32Array(); buf.resize(n)
	for p in parts:
		var off := int((p[4] if p.size() > 4 else 0.0) * RATE)
		var len := int(p[2] * RATE)
		var ph := 0.0
		for i in len:
			var t := float(i) / len
			var f: float = lerpf(p[0], p[1], t)
			ph += TAU * f / RATE
			var env := pow(1.0 - t, 2.2) * minf(1.0, i / 24.0)
			buf[off + i] += sin(ph) * env * p[3]
	if noise > 0.0:
		var rng := RandomNumberGenerator.new(); rng.seed = 7
		var lp := 0.0
		var len := int(noise_len * RATE)
		for i in len:
			var t := float(i) / len
			lp += (rng.randf_range(-1.0, 1.0) - lp) * 0.12
			buf[i] += lp * pow(1.0 - t, 1.6) * noise * 3.0
	var bytes := PackedByteArray(); bytes.resize(n * 2)
	for i in n:
		bytes.encode_s16(i * 2, int(clampf(buf[i], -1.0, 1.0) * 30000.0))
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS; w.mix_rate = RATE; w.stereo = false
	w.data = bytes
	return w
