extends StaticBody3D
## Стекло окна: бьётся от пули или взрыва.

var mesh: MeshInstance3D
var broken := false
var size := Vector2(1.5, 1.8)
var inward := Vector3.ZERO     # внутрь здания (ставит school.gd)
var floor_y := 0.0
signal shattered(glass: Node)
static var shard_mat: StandardMaterial3D

func bullet_hit(info: Dictionary) -> bool:
	shatter(info.get("velocity", Vector3.ZERO))
	return true

func shatter(push := Vector3.ZERO) -> void:
	if broken: return
	broken = true
	mesh.visible = false
	for c in get_children():
		if c is CollisionShape3D: c.set_deferred("disabled", true)
	_particles(push)
	_floor_shards()
	shattered.emit(self)
	get_tree().create_timer(3.0).timeout.connect(func(): if is_instance_valid(self): _free_particles())
	if Engine.has_singleton("Sfx") or get_node_or_null("/root/Sfx"):
		get_node("/root/Sfx").play_at("glass", global_position, -4.0)

var _ps: Array[Node] = []
func _free_particles() -> void:
	for p in _ps: if is_instance_valid(p): p.queue_free()
	_ps.clear()

func _mat(a: float, metal := 0.6) -> StandardMaterial3D:
	var m := StandardMaterial3D.new(); m.albedo_color = Color(0.82, 0.92, 0.97, a)
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; m.metallic = metal; m.roughness = 0.05
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	return m

## Осколки: крупные пластины веером внутрь + мелкая стеклянная пыль + блеск.
func _particles(push: Vector3) -> void:
	var d := push.normalized() if push.length() > 0.1 else (inward if inward != Vector3.ZERO else -global_transform.basis.z)
	var specs := [
		[130, 2.4, 0.075, 0.05, 1.5, 7.0, 40.0, 0.4],   # крупные
		[90, 1.8, 0.035, 0.025, 2.0, 9.0, 55.0, 0.8],    # мелкие
	]
	for sp in specs:
		var ps := CPUParticles3D.new()
		ps.one_shot = true; ps.amount = sp[0]; ps.lifetime = sp[1]; ps.explosiveness = 0.97
		ps.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
		ps.emission_box_extents = Vector3(size.x * 0.5, size.y * 0.5, 0.02)
		ps.direction = global_transform.basis.inverse() * d
		ps.spread = sp[6]; ps.initial_velocity_min = sp[4] * 0.4; ps.initial_velocity_max = sp[5]
		ps.gravity = Vector3(0, -9.8, 0)
		ps.angular_velocity_min = -720; ps.angular_velocity_max = 720
		ps.damping_min = 0.4; ps.damping_max = 1.4
		var q := QuadMesh.new(); q.size = Vector2(sp[2], sp[3])
		q.material = _mat(sp[7])
		ps.mesh = q
		ps.scale_amount_min = 0.5; ps.scale_amount_max = 1.5
		add_child(ps); ps.emitting = true
		_ps.append(ps)
	# облачко пыли и стеклянной крошки в проёме
	var dust := CPUParticles3D.new()
	dust.one_shot = true; dust.amount = 18; dust.lifetime = 2.2; dust.explosiveness = 0.9
	dust.emission_shape = CPUParticles3D.EMISSION_SHAPE_BOX
	dust.emission_box_extents = Vector3(size.x * 0.4, size.y * 0.4, 0.05)
	dust.direction = global_transform.basis.inverse() * d
	dust.spread = 60; dust.initial_velocity_min = 0.3; dust.initial_velocity_max = 1.6
	dust.gravity = Vector3(0, -0.15, 0); dust.damping_min = 0.8; dust.damping_max = 1.5
	var dq := QuadMesh.new(); dq.size = Vector2(0.9, 0.9)
	dq.material = SoftDust.mat(Color(0.85, 0.85, 0.82, 0.3)); dust.mesh = dq
	dust.scale_amount_min = 0.6; dust.scale_amount_max = 1.5
	add_child(dust); dust.emitting = true
	_ps.append(dust)

## Осколки остаются лежать на полу под окном (один меш на окно).
func _floor_shards() -> void:
	if inward == Vector3.ZERO: return
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	var side := inward.cross(Vector3.UP).normalized()
	var base := Vector3(global_position.x, floor_y + 0.012, global_position.z)
	var rng := RandomNumberGenerator.new(); rng.seed = int(global_position.x * 100.0) ^ int(global_position.z * 31.0)
	var n := 34
	for i in n:
		var u := rng.randf_range(-size.x * 0.5, size.x * 0.5)
		var depth := pow(rng.randf(), 1.6) * 1.9 + 0.15
		var c := base + side * u + inward * depth
		var a := rng.randf() * TAU
		var r := rng.randf_range(0.03, 0.12)
		var pts := []
		for k in 3:
			var ang := a + k * TAU / 3.0 + rng.randf_range(-0.5, 0.5)
			pts.append(c + side * cos(ang) * r * 1.3 + inward * sin(ang) * r * 0.8)
		st.set_normal(Vector3.UP)
		for pt in pts: st.add_vertex(pt - global_position)
	var mi := MeshInstance3D.new()
	mi.mesh = st.commit()
	if shard_mat == null:
		shard_mat = _mat(0.55, 0.8)
		shard_mat.emission_enabled = true; shard_mat.emission = Color(0.5, 0.6, 0.65); shard_mat.emission_energy_multiplier = 0.25
	mi.material_override = shard_mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	# меш в мировых осях: гасим поворот окна
	add_child(mi)
	mi.global_transform = Transform3D(Basis(), global_position)
