extends RefCounted
## Частоты зажигания рядной четвёрки × 30 дают опорные об/мин.
## Под тягой — моторный отсек, при сбросе — выбег с закрытым дросселем.
const PETROL := [
	[870.0, preload("res://audio/cars/idle.wav")],
	[1530.0, preload("res://audio/cars/low.wav")],
	[2430.0, preload("res://audio/cars/pull.wav")],
	[4200.0, preload("res://audio/cars/power.wav")],
	[5490.0, preload("res://audio/cars/redline.wav")],
]
const COAST := [
	[2460.0, preload("res://audio/cars/coast.wav")],
	[3810.0, preload("res://audio/cars/overrun.wav")],
]
const DIESEL := [
	[815.0, preload("res://audio/cars/diesel_idle.wav")],
	[1800.0, preload("res://audio/cars/diesel_pull.wav")],
	[3000.0, preload("res://audio/cars/diesel_high.wav")],
]
const BONNET := Vector3(0, 0.72, -1.19)
var rpm := 850.0
var load_factor := 0.0
var cut_time := 0.0

func mix(out, dt: float, target: float, gas: float, shift: float, gain: float) -> void:
	rpm = lerpf(rpm, target, 1.0-exp(-dt*27.0))
	var clutch := 1.0-smoothstep(0.02, 0.32, shift)
	load_factor = lerpf(load_factor, gas*clutch, 1.0-exp(-dt*14.0))
	# Отсечка только в звуке. Коробка обычно успевает переключиться раньше.
	var limit := smoothstep(5800, 6010, rpm)*load_factor
	cut_time = fmod(cut_time+dt, 0.115) if limit > 0.0 else 0.0
	var cut := limit*smoothstep(0.0, 0.025, cut_time)*(1.0-smoothstep(0.06, 0.105, cut_time))
	var pitch := rpm*(0.993+0.014*load_factor-0.048*cut)
	var db := -11.5+5.5*load_factor+3.5*smoothstep(900, 4700, rpm)-3.0*(1.0-clutch)
	gain *= db_to_linear(db-10.0*cut)
	if out.kind == "swat":
		_bank(out, DIESEL, pitch, gain)
		return
	if out.kind == "uaz":
		pitch *= 0.93
	var coast := smoothstep(1450, 2460, rpm)*(1.0-load_factor)
	_bank(out, PETROL, pitch, gain*sqrt(1.0-coast))
	_bank(out, COAST, pitch, gain*sqrt(coast)*0.85)

func _bank(out, bank: Array, pitch: float, gain: float) -> void:
	# Плавный переход между соседями с постоянной суммой квадратов амплитуд.
	var left := 1.0
	for i in bank.size():
		var anchor: float = bank[i][0]
		var right := 0.0
		if i+1 < bank.size():
			right = smoothstep(anchor, bank[i+1][0], rpm)
		out.layer(bank[i][1], BONNET, gain*sqrt(maxf(0.0, left-right)), pitch/anchor)
		left = right
