extends "res://scripts/sound/car/audio.gd"
const Damage := preload("../niva/damage.gd")
var car

func setup(chassis, damage: Damage = null) -> void:
	car = chassis
	contact.preload_local_bank()
	car.bottomed.connect(bottomed)
	car.impact.connect(impact.bind(car))
	if damage != null and damage.enabled:
		contact.estimate_glass = false
		damage.glass_state_changed.connect(_glass_state_changed.bind(damage.shell))

func _glass_state_changed(part_id: String, _previous: int, next: int, local_point: Vector3, shell: Node3D) -> void:
	if running and next == Damage.GlassState.BROKEN and part_id != "WindowFront":
		contact.glass(self, to_local(shell.to_global(local_point)))

func active(on: bool, side := 1.0) -> void:
	if on: start()
	else: silence()
	mechanics.door(self, Vector3(side*0.83, 0.91, -0.15), true)
	mechanics.key(self, on)

func update(inside: bool) -> void:
	drive(car, inside, get_process_delta_time())
