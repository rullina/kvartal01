extends RefCounted
## Колодки зависят от педали. Визг и юз — от бокового и продольного срыва шины.
const PADS := preload("res://audio/cars/pads.wav")
const CORNER := preload("res://audio/cars/corner.wav")
const SKID := preload("res://audio/cars/skid.wav")
const UP := preload("res://audio/cars/hand_up.wav")
const DOWN := preload("res://audio/cars/hand_down.wav")
const FRONT := Vector3(0, 0.32, -1.1)
const REAR := Vector3(0, 0.32, 1.1)
var hand := false
var pads := 0.0
var corner := 0.0
var skid := 0.0

func drive(out, car, dt: float) -> void:
	if car.hand != hand:
		hand = car.hand
		out.shot(UP if hand else DOWN, Vector3(0, 0.74, 0.18), -8.0)
	var lateral := 0.0
	var sliding := 0.0
	for wheel in car.wheels:
		if not wheel.touching or wheel.surface > 1: continue
		var weight := smoothstep(0, car.mass*1.8, wheel.load_n)
		if wheel.surface == 1: weight *= 0.62
		var side := smoothstep(0.075, 0.29, absf(wheel.slip_angle))
		lateral = maxf(lateral, weight*side*smoothstep(0, 0.42, wheel.slip))
		sliding = maxf(sliding, weight*smoothstep(0.07, 0.72, absf(wheel.slip_ratio)))
	var speed: float = car.linear_velocity.slide(car.global_basis.y).length()
	mix(out, dt, speed, car.brake if car.contacts else 0.0, lateral, sliding)

func mix(out, dt: float, speed: float, pressure: float, side := 0.0, lock := 0.0) -> void:
	var roll := smoothstep(0.13, 1.15, speed)
	var hard := smoothstep(0.8, 4.0, speed)
	var friction := pressure*roll*(1.0-0.68*smoothstep(2.0, 10.0, speed))
	pads = lerpf(pads, friction, 1.0-exp(-dt*20.0))
	corner = lerpf(corner, side*hard, 1.0-exp(-dt*16.0))
	skid = lerpf(skid, lock*hard, 1.0-exp(-dt*22.0))
	var fast := smoothstep(0.0, 25.0, speed)
	out.layer(PADS, FRONT, pads*0.14, 0.69+0.1*fast+0.055*pads)
	out.layer(CORNER, REAR, corner*0.44*(1.0-0.45*skid), 0.79+0.18*fast+0.08*corner)
	out.layer(SKID, REAR, skid*0.51, 0.74+0.27*fast+0.06*skid)
