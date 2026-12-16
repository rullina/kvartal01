class_name VehBurner
extends Node3D
## Непрерывный источник дыма и огня: повреждённый мотор, горящий остов, дымящий вертолёт.
## smoke: 0..1 (густота дыма), fire: 0..1 (сила огня), dark: 0..1 (светлый → чёрный дым).
## duration > 0: через столько секунд гаснет плавно (последние fade_s секунд) и удаляется.
## light: оранжевый мерцающий OmniLight (для остовов).

@export var smoke := 0.5
@export var fire := 0.0
@export var dark := 0.5
@export var size := 1.0
@export var duration := 0.0
@export var fade_s := 12.0
@export var with_light := false
@export var spread_radius := 0.3

var t := 0.0
var smoke_p: CPUParticles3D
var fire_p: CPUParticles3D
var light: OmniLight3D

func _ready() -> void:
	smoke_p = CPUParticles3D.new()
	smoke_p.amount = 40; smoke_p.lifetime = 4.5; smoke_p.lifetime_randomness = 0.4
	smoke_p.local_coords = false
	var q := QuadMesh.new(); q.size = Vector2(3.2, 3.2) * size; q.material = VehFx.particle_mat("smoke")
	smoke_p.mesh = q
	smoke_p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE; smoke_p.emission_sphere_radius = spread_radius
	smoke_p.direction = Vector3.UP; smoke_p.spread = 18
	smoke_p.initial_velocity_min = 1.4; smoke_p.initial_velocity_max = 2.6
	smoke_p.gravity = Vector3(1.0, 0.35, 0.4)  # подъём + ветер
	smoke_p.damping_min = 0.2; smoke_p.damping_max = 0.5
	smoke_p.scale_amount_min = 0.6; smoke_p.scale_amount_max = 1.0
	smoke_p.scale_amount_curve = VehFx.curve([[0, 0.18], [0.4, 0.6], [1, 1.0]])
	smoke_p.angle_min = -180; smoke_p.angle_max = 180
	smoke_p.angular_velocity_min = -20; smoke_p.angular_velocity_max = 20
	smoke_p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	smoke_p.visibility_aabb = AABB(Vector3(-30, -5, -30), Vector3(60, 50, 60))
	add_child(smoke_p)
	fire_p = CPUParticles3D.new()
	fire_p.amount = 36; fire_p.lifetime = 0.8; fire_p.lifetime_randomness = 0.4
	fire_p.local_coords = false
	var q2 := QuadMesh.new(); q2.size = Vector2(1.6, 1.6) * size; q2.material = VehFx.particle_mat("fire")
	fire_p.mesh = q2
	fire_p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE; fire_p.emission_sphere_radius = spread_radius * 1.4
	fire_p.direction = Vector3.UP; fire_p.spread = 15
	fire_p.initial_velocity_min = 1.2; fire_p.initial_velocity_max = 2.6
	fire_p.gravity = Vector3(0, 2.2, 0)
	fire_p.damping_min = 0.8; fire_p.damping_max = 1.4
	fire_p.scale_amount_curve = VehFx.curve([[0, 0.45], [0.3, 1.0], [1, 0.35]])
	fire_p.color_ramp = VehFx.gradient([[0, Color(1, 0.9, 0.6, 0.95)], [0.25, Color(1, 0.55, 0.15, 0.85)], [0.7, Color(0.8, 0.22, 0.05, 0.45)], [1, Color(0.3, 0.08, 0.02, 0)]])
	fire_p.angle_min = -180; fire_p.angle_max = 180
	fire_p.angular_velocity_min = -90; fire_p.angular_velocity_max = 90
	fire_p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(fire_p)
	if with_light:
		light = OmniLight3D.new()
		light.light_color = Color(1.0, 0.5, 0.18)
		light.omni_range = 16.0 * size
		light.position = Vector3(0, 1.5, 0)
		light.shadow_enabled = false
		add_child(light)
	_apply(1.0)

func set_levels(s: float, f: float, d := -1.0) -> void:
	smoke = s; fire = f
	if d >= 0.0: dark = d
	_apply(_fade())

func _fade() -> float:
	if duration <= 0.0: return 1.0
	return clampf((duration - t) / fade_s, 0.0, 1.0)

func _apply(k: float) -> void:
	if smoke_p == null: return
	var sk := smoke * k
	smoke_p.emitting = sk > 0.02
	smoke_p.speed_scale = 1.0
	smoke_p.scale_amount_min = 0.5 + 0.3 * sk; smoke_p.scale_amount_max = 0.6 + 0.4 * sk
	var c0 := Color(0.4, 0.4, 0.42).lerp(Color(0.11, 0.11, 0.12), dark)
	var c1 := Color(0.34, 0.34, 0.36).lerp(Color(0.15, 0.15, 0.16), dark)
	smoke_p.color_ramp = VehFx.gradient([[0, Color(c0, 0.0)], [0.08, Color(c0, 0.55 + 0.3 * sk)], [1, Color(c1, 0.0)]])
	var fk := fire * k
	fire_p.emitting = fk > 0.02
	fire_p.scale_amount_min = 0.4 + 0.5 * fk; fire_p.scale_amount_max = 0.6 + 0.6 * fk
	if light: light.visible = fk > 0.02

func _process(dt: float) -> void:
	t += dt
	var k := _fade()
	if duration > 0.0 and int(t * 4.0) != int((t - dt) * 4.0): _apply(k)
	if light:
		light.light_energy = (3.2 + 1.4 * sin(t * 17.0) + 1.0 * sin(t * 7.3)) * fire * k
	if duration > 0.0 and t > duration + 6.0:
		queue_free()
