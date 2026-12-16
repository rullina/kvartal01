extends Node
## Тряска активной камеры через h_offset/v_offset (сбрасывает их в 0 после затухания).

var level := 0.0
var t := 0.0
var cam: Camera3D

func add(a: float) -> void:
	level = minf(1.2, level + a)

func _process(dt: float) -> void:
	t += dt
	var c := get_viewport().get_camera_3d()
	if c != cam:
		if is_instance_valid(cam): cam.h_offset = 0.0; cam.v_offset = 0.0
		cam = c
	if cam == null: return
	if not Settings.shake or level < 0.002:
		cam.h_offset = 0.0; cam.v_offset = 0.0
		level = 0.0
		return
	var k := level * 0.12
	cam.h_offset = (sin(t * 47.0) * 0.6 + sin(t * 31.3) * 0.4) * k
	cam.v_offset = (sin(t * 39.0 + 1.0) * 0.6 + sin(t * 23.7) * 0.4) * k
	level *= exp(-dt * 3.2)
