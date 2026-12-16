extends Node3D
## Звук вертолёта (порт heli-audio.js): винт «вуп-вуп» + турбина + миниган. Sfx.heli(node, "police"|"gunship").
## set_rpm(k) 0..1.2 (раскрутка/падение), set_fire(on) — очередь минигана (только звук), set_damage(k) 0..1
## (винт «спотыкается», турбина воет выше), stop(fade).
## Вдали слышен только винт (турбина глушится сильнее), Доплер на пролёте — от Camera3D.

var kind := "police"
var rotor: AudioStreamPlayer3D
var turbine: AudioStreamPlayer3D
var gun: AudioStreamPlayer3D
var rpm := 1.0
var damage := 0.0
var _rpm := 0.0
var _t := 0.0

func setup(k: String) -> void:
	kind = k
	var g := kind == "gunship"
	rotor = Sfx.attach("rotor_" + kind, self, 2.0 if g else 0.0, Vector3(0, 1.5, 0))
	turbine = Sfx.attach("turbine_" + kind, self, -8.0, Vector3(0, 0.8, 1.5))
	if g:
		gun = Sfx.attach("minigun", self, -80.0, Vector3(0, -0.6, -3.0))
		if gun: gun.stream_paused = true

func set_rpm(k: float) -> void: rpm = k
func set_damage(k: float) -> void: damage = clamp(k, 0.0, 1.0)

func set_fire(on: bool) -> void:
	if gun == null: return
	gun.stream_paused = not on
	gun.volume_db = 2.0 if on else -80.0
	if on: Sfx._echo_tail(gun.global_position, -6.0, 1.0)

func stop(fade := 1.2) -> void:
	var tw := create_tween().set_parallel()
	for p in [rotor, turbine, gun]:
		if p: tw.tween_property(p, "volume_db", -60.0, fade)
	tw.chain().tween_callback(queue_free)

func _process(dt: float) -> void:
	_t += dt
	_rpm = move_toward(_rpm, rpm, dt * 0.6)
	var stumble := 1.0
	if damage > 0.3: stumble = 1.0 - 0.06 * damage * (0.5 + 0.5 * sin(_t * 7.3)) * (0.5 + 0.5 * sin(_t * 2.1))
	if rotor:
		rotor.pitch_scale = max(0.05, _rpm * stumble)
		rotor.volume_db = (2.0 if kind == "gunship" else 0.0) + linear_to_db(clamp(_rpm, 0.001, 1.2))
	if turbine:
		turbine.pitch_scale = max(0.05, 0.6 + 0.4 * _rpm + 0.25 * damage)
		turbine.volume_db = -8.0 + linear_to_db(clamp(_rpm, 0.001, 1.2)) + 4.0 * damage
