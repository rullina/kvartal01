extends "res://scripts/sound/car/audio.gd"
## Совместимый вход Sfx.vehicle для машин без собственной телеметрии.
var base_db := 0.0
var level := -1.0
var _last := Vector3.INF
var _speed := 0.0
var _gain := 1.0

func setup(profile: String, db := 0.0) -> void:
	base_db = db
	start("swat" if profile == "van" else "uaz")

func set_level(k: float) -> void: level = k

func stop(fade := 0.6) -> void:
	var tw := create_tween()
	tw.tween_property(self, "_gain", 0.0, fade)
	tw.tween_callback(queue_free)

func _physics_process(dt: float) -> void:
	if dt <= 0.0: return
	var p := global_position
	if _last != Vector3.INF:
		_speed = lerpf(_speed, p.distance_to(_last)/dt, minf(1.0, dt*4.0))
	_last = p
	route(_speed, dt, level, db_to_linear(base_db)*_gain)
