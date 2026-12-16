extends Node3D
## Один активный эффект на всю волну. До конца предупреждения игрок может
## сменить позицию. Ни дым, ни вспышка не отнимают здоровье.
const WARN := 1.85
const SMOKE := 3.8
const RADIUS := 1.55

var kind := ""
var at := Vector3.ZERO
var left := 0.0
var smoke_left := 0.0
var grace := 0.0
var owner_actor: Node
var cues: Control
var marker: MeshInstance3D
var cloud: CPUParticles3D

func setup(hud: Control) -> void:
	cues = hud
	marker = MeshInstance3D.new()
	var sphere := SphereMesh.new()
	sphere.radial_segments = 8
	sphere.rings = 4
	sphere.radius = 0.072
	sphere.height = 0.144
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = Color("ffaf52")
	sphere.material = mat
	marker.mesh = sphere
	marker.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	marker.hide()
	add_child(marker)
	cloud = CPUParticles3D.new()
	cloud.emitting = false
	cloud.amount = 14
	cloud.lifetime = SMOKE
	cloud.one_shot = true
	cloud.explosiveness = 0.9
	cloud.direction = Vector3.UP
	cloud.spread = 72.0
	cloud.initial_velocity_min = 0.45
	cloud.initial_velocity_max = 1.05
	cloud.gravity = Vector3(0, 0.07, 0)
	cloud.damping_min = 0.32
	cloud.damping_max = 0.55
	cloud.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var quad := QuadMesh.new()
	quad.size = Vector2(2.1, 2.1)
	var dust := SoftDust.mat(Color(0.7, 0.76, 0.79))
	dust.vertex_color_use_as_albedo = true
	quad.material = dust
	cloud.mesh = quad
	var ramp := Gradient.new()
	ramp.offsets = PackedFloat32Array([0, 0.18, 0.6, 1])
	ramp.colors = PackedColorArray([Color.WHITE * 0.0, Color(1, 1, 1, 0.19), Color(1, 1, 1, 0.13), Color(1, 1, 1, 0)])
	cloud.color_ramp = ramp
	add_child(cloud)

func ready_for_effect() -> bool:
	return left <= 0.0 and smoke_left <= 0.0 and grace <= 0.0

func announce(actor: Node, which: String, target: Vector3) -> bool:
	if not ready_for_effect(): return false
	if not clear_path(actor.global_position + Vector3.UP * 1.35, target): return false
	owner_actor = actor
	kind = which
	at = target
	left = WARN
	cues.shout(kind, actor.global_position, 2)
	cues.warn("Вспышка! Отвернись" if kind == "flash" else "Дым у двери", at, WARN)
	Sfx.play_at("metal", at, -8.0)
	return true

func clear_path(a: Vector3, b: Vector3) -> bool:
	return get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(a, b, 1)).is_empty()

func blocked(a: Vector3, b: Vector3) -> bool:
	if smoke_left <= 0.0: return false
	var center := at + Vector3.UP * 0.75
	return Geometry3D.get_closest_point_to_segment(center, a, b).distance_squared_to(center) <= RADIUS * RADIUS

func _physics_process(dt: float) -> void:
	grace = maxf(0.0, grace - dt)
	smoke_left = maxf(0.0, smoke_left - dt)
	if left <= 0.0: return
	left = maxf(0.0, left - dt)
	if not marker.visible:
		if not is_instance_valid(owner_actor) or not owner_actor.alive or owner_actor.is_down():
			left = 0.0
			cues.warning_left = 0.0
			return
		if left > 1.15: return
		var from: Vector3 = owner_actor.global_position + Vector3.UP * 1.35
		if not clear_path(from, at):
			left = 0.0
			cues.warning_left = 0.0
			return
		marker.global_position = from
		marker.show()
	marker.global_position = marker.global_position.move_toward(at, dt * 10.0)
	if left > 0.0: return
	marker.hide()
	if kind == "smoke":
		smoke_left = SMOKE
		cloud.global_position = at
		cloud.show()
		cloud.restart()
		cloud.emitting = true
		Sfx.play_at("stone", at, -5.0)
	else:
		grace = 1.2
		Sfx.play_at("boom", at, -8.0)
		var cam: Camera3D = cues.game.player.cam
		if cam.is_position_in_frustum(at) and cam.global_position.distance_to(at) <= 7.0 and clear_path(cam.global_position, at):
			cues.flash = 0.42
			Sfx.concussion(0.28)

func reset() -> void:
	marker.hide()
	cloud.emitting = false
	cloud.hide()
	owner_actor = null
	left = 0.0
	smoke_left = 0.0
	grace = 0.0
