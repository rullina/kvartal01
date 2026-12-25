extends RefCounted
## Составные коллайдеры в локальной системе моделей из furnish.gd.
## Размеры немного толще видимого металла для устойчивых контактов Jolt.

const GROUP := &"school_furniture"
static var _boxes := {}

static func _part(rb: RigidBody3D, center: Vector3, size: Vector3) -> void:
	if not _boxes.has(size):
		var shape := BoxShape3D.new()
		shape.size = size
		_boxes[size] = shape
	var part := CollisionShape3D.new()
	part.shape = _boxes[size]
	part.position = center
	rb.add_child(part)

static func configure(rb: RigidBody3D, desk: bool) -> void:
	rb.add_to_group(GROUP)
	rb.angular_damp = 1.25
	rb.linear_damp = 0.3
	rb.center_of_mass_mode = RigidBody3D.CENTER_OF_MASS_MODE_CUSTOM
	rb.center_of_mass = Vector3(0, 0.46, 0) if desk else Vector3(0.03, 0.35, 0)
	var surface := PhysicsMaterial.new()
	surface.friction = 0.52
	rb.physics_material_override = surface
	if desk:
		_part(rb, Vector3(0, 0.735, 0), Vector3(0.52, 0.045, 1.22))
		_part(rb, Vector3(0.05, 0.6, 0), Vector3(0.32, 0.035, 1.1))
		_part(rb, Vector3(0, 0.66, 0), Vector3(0.03, 0.10, 1.1))
		for z in [-0.55, 0.55]:
			_part(rb, Vector3(0, 0.38, z), Vector3(0.045, 0.665, 0.045))
			_part(rb, Vector3(0, 0.025, z), Vector3(0.46, 0.05, 0.05))
	else:
		_part(rb, Vector3(0, 0.45, 0), Vector3(0.4, 0.035, 0.4))
		_part(rb, Vector3(0.18, 0.72, 0), Vector3(0.035, 0.22, 0.38))
		for z in [-0.17, 0.17]:
			_part(rb, Vector3(0.18, 0.54, z), Vector3(0.03, 0.15, 0.03))
			for x in [-0.17, 0.17]:
				_part(rb, Vector3(x, 0.22, z), Vector3(0.035, 0.44, 0.035))

## Вызывать после move_and_slide. После скольжения у игрока уже нет скорости
## по нормали, поэтому берём желаемую скорость до контакта.
static func push(player: CharacterBody3D, wish: Vector3, dt: float) -> void:
	if wish.is_zero_approx() or player.get_slide_collision_count() == 0: return
	var processed := {}
	for i in player.get_slide_collision_count():
		var contact := player.get_slide_collision(i)
		var body := contact.get_collider() as RigidBody3D
		if not body or not body.is_in_group(GROUP) or processed.has(body): continue
		var normal := contact.get_normal()
		if absf(normal.y) > 0.65: continue
		var direction := -Vector3(normal.x, 0, normal.z).normalized()
		var approach := wish.dot(direction)
		if approach <= 0.1: continue
		var speed := body.linear_velocity.dot(direction)
		var impulse := minf((approach - speed) * body.mass, (65.0 + 32.0 * approach) * dt)
		if impulse <= 0.0: continue
		processed[body] = true
		if body.freeze: body.freeze = false
		body.sleeping = false
		body.apply_impulse(direction * impulse, contact.get_position() - body.global_position)
