extends RefCounted
const START := preload("res://audio/cars/start.wav")
const STOP := preload("res://audio/cars/stop.wav")
const OPEN := preload("res://audio/cars/door.wav")
const SHUT := preload("res://audio/cars/shut.wav")
const UP := preload("res://audio/cars/shift.wav")
const SELECT := preload("res://audio/cars/select.wav")
const BONNET := Vector3(0, 0.72, -1.19)
const BOOT := Vector3(0, 0.85, 1.81)
var gear := 0
var crank := 0.0
var latch: Tween
var ignition: AudioStreamPlayer3D
var starter: Tween

func door(out, at: Vector3, close: bool) -> void:
	if latch and latch.is_valid(): latch.kill()
	out.shot(OPEN, at, -3.0)
	if close:
		latch = out.create_tween()
		latch.tween_interval(0.66)
		latch.tween_callback(out.shot.bind(SHUT, at, -7.0))

func key(out, on: bool) -> void:
	if is_instance_valid(ignition): ignition.queue_free()
	if starter and starter.is_valid(): starter.kill()
	crank = 1.68 if on else 0.0
	if on:
		starter = out.create_tween()
		starter.tween_interval(0.43)
		starter.tween_callback(_start.bind(out))
	else:
		ignition = out.shot(STOP, BONNET, -10.0)

func _start(out) -> void:
	ignition = out.shot(START, BONNET, -5.0)

func drive(out, current: int, dt: float) -> float:
	if gear != 0 and gear != current:
		var up := current > gear and gear > 0
		out.shot(UP if up else SELECT, Vector3(0, 0.68, -0.21), -14.0 if up else -16.0, 0.90 if current < 0 else 1.0)
	gear = current
	crank = maxf(0.0, crank-dt)
	return 1.0-smoothstep(0.04, 0.60, crank)
