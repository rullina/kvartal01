class_name VehDebris
extends RigidBody3D
## Обломок (слой 5): коробка/цилиндр или готовая сетка, вылетает, кувыркается,
## может гореть (огонь), через life гаснет и удаляется.

var life := 8.0
var burn := 0.0
var t := 0.0
var fire: CPUParticles3D

static func spawn(parent: Node, pos: Vector3, size: Vector3, mat: Material, vel: Vector3,
		ang: Vector3, life_s := 8.0, burn_s := 0.0, mesh: Mesh = null) -> VehDebris:
	var d := VehDebris.new()
	d.collision_layer = VehFx.LAYER_DEBRIS
	d.collision_mask = VehFx.LAYER_WORLD | VehFx.LAYER_VEHICLE
	d.mass = clampf(size.x * size.y * size.z * 300.0, 2.0, 60.0)
	d.life = life_s; d.burn = burn_s
	var mi := MeshInstance3D.new()
	if mesh == null:
		var bm := BoxMesh.new(); bm.size = size; mesh = bm
	mi.mesh = mesh
	mi.material_override = mat
	d.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new()
	sh.size = Vector3(maxf(size.x, 0.06), maxf(size.y, 0.06), maxf(size.z, 0.06))
	cs.shape = sh; d.add_child(cs)
	var pm := PhysicsMaterial.new(); pm.bounce = 0.25; pm.friction = 0.8
	d.physics_material_override = pm
	d.continuous_cd = true
	parent.add_child(d)
	d.global_position = pos
	d.rotation = Vector3(randf() * TAU, randf() * TAU, randf() * TAU)
	d.linear_velocity = vel
	d.angular_velocity = ang
	return d

func _ready() -> void:
	if burn > 0.0:
		fire = CPUParticles3D.new()
		fire.amount = 14; fire.lifetime = 0.45; fire.local_coords = false
		var q := QuadMesh.new(); q.size = Vector2(0.6, 0.6); q.material = VehFx.particle_mat("fire")
		fire.mesh = q
		fire.direction = Vector3.UP; fire.spread = 20; fire.initial_velocity_min = 0.6; fire.initial_velocity_max = 1.6
		fire.gravity = Vector3(0, 2.5, 0)
		fire.scale_amount_curve = VehFx.curve([[0, 0.5], [0.3, 1.0], [1, 0.2]])
		fire.color_ramp = VehFx.gradient([[0, Color(1, 0.85, 0.5, 0.9)], [0.4, Color(1, 0.45, 0.12, 0.7)], [1, Color(0.6, 0.15, 0.05, 0)]])
		fire.angle_min = -180; fire.angle_max = 180
		fire.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(fire)

func _physics_process(dt: float) -> void:
	t += dt
	if fire and t > burn:
		fire.emitting = false
		var f := fire
		fire = null
		get_tree().create_timer(3.0, false).timeout.connect(f.queue_free)
	if fire: fire.global_rotation = Vector3.ZERO
	if t > life:
		var k := clampf(1.0 - (t - life) / 1.5, 0.0, 1.0)
		scale = Vector3.ONE * maxf(k, 0.01)
		if k <= 0.0: queue_free()
