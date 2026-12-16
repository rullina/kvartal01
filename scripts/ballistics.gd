extends Node3D
## Пули как снаряды: скорость, гравитация, сопротивление воздуха, луч от прошлой
## позиции к новой каждый физический кадр. Попадание: hit(info) у цели, если есть,
## иначе дырка, искры и пыль на поверхности.
## Снайперка: 245 м/с, g=3.8, drag .04 (как в kvartal-12). Пулемёт: 235 м/с.

signal discharged(origin: Vector3, source: String)
signal hit_landed(info: Dictionary)

class Bullet:
	var pos: Vector3
	var vel: Vector3
	var gravity: float
	var drag: float
	var damage: float
	var source: String
	var tracer: MeshInstance3D
	var age := 0.0
	var from_player := false
	var whizzed := false

var shots: Array[Bullet] = []
var hole_tex: Texture2D
var tracer_mat: StandardMaterial3D
var spark_mat: StandardMaterial3D
var dust_mat: StandardMaterial3D

func _ready() -> void:
	top_level = true
	hole_tex = _make_hole_texture()
	tracer_mat = StandardMaterial3D.new()
	tracer_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	tracer_mat.albedo_color = Color(1.0, 0.75, 0.4)
	tracer_mat.emission_enabled = true
	tracer_mat.emission = Color(1.0, 0.6, 0.25)
	tracer_mat.emission_energy_multiplier = 6.0
	spark_mat = tracer_mat.duplicate()
	spark_mat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	dust_mat = StandardMaterial3D.new()
	dust_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	dust_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	dust_mat.vertex_color_use_as_albedo = true
	dust_mat.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	dust_mat.albedo_color = Color(0.45, 0.43, 0.4, 0.5)

func clear() -> void:
	for s in shots:
		if s.tracer: s.tracer.queue_free()
	shots.clear()
	for c in get_children(): c.queue_free()

func fire(origin: Vector3, velocity: Vector3, gravity: float, drag: float, damage: float, source: String, tracer := false) -> void:
	var s := Bullet.new()
	s.pos = origin; s.vel = velocity; s.gravity = gravity; s.drag = drag
	s.damage = damage; s.source = source
	s.from_player = source in ["rifle", "mg", "yarik"]
	if tracer:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new(); bm.size = Vector3(0.025, 0.025, 1.0)
		mi.mesh = bm; mi.material_override = tracer_mat
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(mi); s.tracer = mi
		_place_tracer(s, s.pos, s.pos + velocity.normalized() * 0.1)
	shots.append(s)
	discharged.emit(origin, source)

func _physics_process(dt: float) -> void:
	var space := get_world_3d().direct_space_state
	var player := get_tree().get_first_node_in_group("player")
	for i in range(shots.size() - 1, -1, -1):
		var s := shots[i]
		s.age += dt
		s.vel.y -= s.gravity * dt
		s.vel *= 1.0 - s.drag * dt
		var next := s.pos + s.vel * dt
		var q := PhysicsRayQueryParameters3D.create(s.pos, next)
		q.collide_with_areas = true
		q.collision_mask &= ~(1 << 20) # Капсулы движения. Попадания принимают кости.
		if player and s.from_player: q.exclude = [player.get_rid()]
		var r := space.intersect_ray(q)
		if not s.from_player and not s.whizzed and player: _check_whiz(s, next, player)
		if r:
			_impact(s, r)
			if s.tracer: s.tracer.queue_free()
			shots.remove_at(i)
			continue
		if s.tracer: _place_tracer(s, s.pos, next)
		s.pos = next
		if s.age > 4.0 or s.pos.y < -50:
			if s.tracer: s.tracer.queue_free()
			shots.remove_at(i)

## Свист пули возле головы игрока (один раз на пулю), если прошла ближе 3 м.
func _check_whiz(s: Bullet, next: Vector3, player: Node3D) -> void:
	var head: Vector3 = player.global_position + Vector3(0, 1.6, 0)
	var seg := next - s.pos
	var t: float = clamp((head - s.pos).dot(seg) / max(seg.length_squared(), 1e-6), 0.0, 1.0)
	var p := s.pos + seg * t
	if p.distance_to(head) < 3.0 and t < 1.0:
		s.whizzed = true
		Sfx.whiz(p)

func _place_tracer(s: Bullet, a: Vector3, b: Vector3) -> void:
	var length: float = max(0.3, min(6.0, a.distance_to(b) * 1.4))
	var dir := (b - a).normalized()
	var mid := b - dir * length * 0.5
	var basis := Basis.looking_at(dir, Vector3.UP if abs(dir.y) < 0.99 else Vector3.RIGHT)
	s.tracer.global_transform = Transform3D(basis.scaled(Vector3(1, 1, length)), mid)

func _impact(s: Bullet, r: Dictionary) -> void:
	var info := {"position": r.position, "normal": r.normal, "velocity": s.vel,
		"damage": s.damage, "source": s.source, "collider": r.collider, "shape": r.shape}
	var c: Object = r.collider
	var handled := false
	if c and c.has_method("bullet_hit"):
		handled = c.bullet_hit(info)
	if not handled:
		_hole(r.position, r.normal, c)
		_sparks(r.position, r.normal)
		var surface := "stone"
		if c is Node and (c as Node).has_meta("surface"): surface = str((c as Node).get_meta("surface"))
		elif c is Node and ((c as Node).is_in_group("vehicle") or (c as Node).get_parent() and (c as Node).get_parent().is_in_group("vehicle")): surface = "metal"
		Sfx.impact(r.position, surface)
	hit_landed.emit(info)

func _hole(p: Vector3, n: Vector3, parent: Object) -> void:
	var d := Decal.new()
	d.texture_albedo = hole_tex
	d.size = Vector3(0.09, 0.12, 0.09)
	d.cull_mask = 1
	var host: Node3D = parent if parent is Node3D else self
	host.add_child(d)
	var up := n
	var side := Vector3.RIGHT if abs(n.dot(Vector3.RIGHT)) < 0.9 else Vector3.FORWARD
	var bx := side.cross(up).normalized()
	var bz := bx.cross(up).normalized()
	d.global_transform = Transform3D(Basis(bx, up, bz).rotated(up, randf() * TAU), p)
	get_tree().create_timer(40.0).timeout.connect(d.queue_free)

func _sparks(p: Vector3, n: Vector3) -> void:
	var ps := CPUParticles3D.new()
	ps.one_shot = true; ps.emitting = false; ps.amount = 10; ps.lifetime = 0.35
	ps.explosiveness = 1.0
	ps.direction = n; ps.spread = 50; ps.initial_velocity_min = 2.0; ps.initial_velocity_max = 6.0
	ps.gravity = Vector3(0, -9.8, 0)
	var qm := QuadMesh.new(); qm.size = Vector2(0.03, 0.03); qm.material = spark_mat
	ps.mesh = qm
	ps.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(ps); ps.global_position = p + n * 0.02
	ps.emitting = true
	var dust := CPUParticles3D.new()
	dust.one_shot = true; dust.amount = 8; dust.lifetime = 1.2; dust.explosiveness = 0.9
	dust.direction = n; dust.spread = 35; dust.initial_velocity_min = 0.4; dust.initial_velocity_max = 1.6
	dust.gravity = Vector3(0, -0.6, 0); dust.damping_min = 1.5; dust.damping_max = 2.5
	var dq := QuadMesh.new(); dq.size = Vector2(0.18, 0.18); dq.material = dust_mat
	dust.mesh = dq
	dust.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	dust.scale_amount_min = 0.6; dust.scale_amount_max = 1.6
	var grad := Gradient.new()
	grad.set_color(0, Color(0.55, 0.52, 0.48, 0.55)); grad.set_color(1, Color(0.55, 0.52, 0.48, 0.0))
	dust.color_ramp = grad
	add_child(dust); dust.global_position = p + n * 0.05
	dust.emitting = true
	var expire := get_tree().create_timer(1.6)
	expire.timeout.connect(ps.queue_free)
	expire.timeout.connect(dust.queue_free)

func _make_hole_texture() -> Texture2D:
	var size := 64
	var img := Image.create(size, size, false, Image.FORMAT_RGBA8)
	for y in size:
		for x in size:
			var d := Vector2(x - size / 2.0 + 0.5, y - size / 2.0 + 0.5).length() / (size / 2.0)
			var a := 0.0; var c := 0.0
			if d < 0.28: a = 1.0; c = 0.02
			elif d < 1.0:
				a = pow(1.0 - (d - 0.28) / 0.72, 1.8) * 0.75; c = 0.12
			img.set_pixel(x, y, Color(c, c, c, a))
	return ImageTexture.create_from_image(img)
