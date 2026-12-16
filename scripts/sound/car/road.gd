extends RefCounted
## Индексы как в drive/surfaces.gd. На обочине могут одновременно звучать
## две полосы покрытия с разных сторон машины.
const TRACKS := [
	preload("res://audio/cars/asphalt.wav"), preload("res://audio/cars/wet.wav"),
	preload("res://audio/cars/grass.wav"), preload("res://audio/cars/gravel.wav")
]
const LEVEL := Vector4(0.20, 0.25, 0.28, 0.39)
const BUMP := preload("res://audio/cars/bump.wav")
const SPRING := preload("res://audio/cars/spring.wav")
var gain := Vector4.ZERO
var lateral := Vector4.ZERO
var cooldown := 0.0
var last_travel := Vector4.ZERO
var previous := 0

func drive(out, car, dt: float) -> void:
	cooldown = maxf(0.0, cooldown-dt)
	var weights := Vector4.ZERO
	var offsets := Vector4.ZERO
	var speed: float = car.linear_velocity.slide(car.global_basis.y).length()
	for i in car.wheels.size():
		var w = car.wheels[i]
		if not w.touching:
			previous &= ~(1 << i)
			continue
		var load_share := clampf(w.load_n/(car.mass*9.81), 0.0, 0.5)
		weights[w.surface] += load_share
		offsets[w.surface] += w.hub.x*load_share
		if previous & (1 << i) and speed > 1.5:
			var rise: float = (w.travel-last_travel[i])/maxf(dt, 0.001)
			if rise > 0.72 and w.travel > 0.018: bump(out, w.hub, rise)
		last_travel[i] = w.travel
		previous |= 1 << i
	for i in 4:
		if weights[i] > 0.001:
			lateral[i] = lerpf(lateral[i], offsets[i]/weights[i], 1.0-exp(-dt*12.0))
	mix(out, dt, speed, weights)

func mix(out, dt: float, speed: float, weights: Vector4) -> void:
	var fast := smoothstep(0.0, 27.0, speed)
	var level := smoothstep(0.18, 3.8, speed)*(0.46+0.54*sqrt(fast))
	for i in 4:
		var target := level*LEVEL[i]*sqrt(minf(weights[i], 1.0))
		gain[i] = lerpf(gain[i], target, 1.0-exp(-dt*15.0))
		out.layer(TRACKS[i], Vector3(lateral[i], 0.17, 0.0), gain[i], 0.72+0.58*sqrt(fast))

func bump(out, at: Vector3, rate: float) -> void:
	if cooldown > 0.0: return
	cooldown = 0.115
	var k := smoothstep(0.7, 2.5, rate)
	out.shot(BUMP, at, -12.0+9.0*k, 0.90+0.18*k)
	out.shot(SPRING, at, -13.0+6.0*k, 0.95+0.10*k)
