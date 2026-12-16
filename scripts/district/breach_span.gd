extends StaticBody3D
## Пролёт забора в месте пролома: по команде падает наружу (как triggerFenceBreach в kvartal-12).

var fall := 0.0
var vel := 0.0
var falling := false
var dir := 1.0
var base_xf: Transform3D

func knock(direction: float) -> void:
	if falling: return
	falling = true; dir = direction; vel = 3.1 + randf() * 0.9
	base_xf = transform
	collision_layer = 0
	set_physics_process(true)

func _ready() -> void:
	set_physics_process(false)

func _physics_process(dt: float) -> void:
	vel += dt * 7.5
	fall = minf(PI / 2.0 - 0.03, fall + vel * dt)
	transform = base_xf * Transform3D(Basis(Vector3.RIGHT, fall * dir), Vector3.ZERO)
	if fall >= PI / 2.0 - 0.031:
		set_physics_process(false)
