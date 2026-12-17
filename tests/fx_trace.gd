extends Node3D
## Золотая трасса эффектов для сверки с C# (unity/Kvartal01/Tests~/Fx).
## Берёт настоящие Explosion, VehBurner, VehDebris, CamShake, SoftDust и VehFx: все параметры
## частиц, огней и слоёв после создания, затем значения во времени при ручных вызовах _process.
## Случайные величины (разлёт обломков, угол пятна гари) не записываются: C# проверяет их диапазоны.
## godot --headless --fixed-fps 60 tests/fx_trace.tscn -- --out=tests/golden
const POWERS := [0.5, 1.0, 1.35, 2.6]
const SAMPLE_T := [0.0, 0.05, 0.1, 0.14, 0.2, 0.3, 0.45, 0.7, 1.0, 1.6, 2.5, 3.0, 3.1, 4.5, 8.0, 12.0, 12.2]
var failures := 0

func _out_dir() -> String:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--out="):
			return arg.substr(6)
	return "tests/golden"

func _c(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]

func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]

func _ramp(g: Gradient) -> Dictionary:
	var cols := []
	for c in g.colors: cols.append(_c(c))
	return {offsets = Array(g.offsets), colors = cols}

func _curve(c: Curve) -> Dictionary:
	var xs := []
	var ys := []
	var bs := []
	for i in 21:
		var x := i / 20.0
		xs.append(x); ys.append(c.sample(x)); bs.append(c.sample_baked(x))
	return {xs = xs, sample = ys, baked = bs}

func _mat_kind(m: Material) -> String:
	for k in ["fire", "smoke", "dust", "spark", "glow"]:
		if m == VehFx.particle_mat(k): return k
	return "?"

func _particles(p: CPUParticles3D) -> Dictionary:
	var q: QuadMesh = p.mesh
	var d := {
		amount = p.amount, lifetime = p.lifetime, rand = p.lifetime_randomness,
		explosiveness = p.explosiveness, randomness = p.randomness, one_shot = p.one_shot,
		emitting = p.emitting, direction = _v(p.direction), spread = p.spread, flatness = p.flatness,
		vel_min = p.initial_velocity_min, vel_max = p.initial_velocity_max, gravity = _v(p.gravity),
		damp_min = p.damping_min, damp_max = p.damping_max,
		scale_min = p.scale_amount_min, scale_max = p.scale_amount_max,
		angle_min = p.angle_min, angle_max = p.angle_max,
		spin_min = p.angular_velocity_min, spin_max = p.angular_velocity_max,
		shape = p.emission_shape, sphere_radius = p.emission_sphere_radius,
		ring_radius = p.emission_ring_radius, ring_inner = p.emission_ring_inner_radius,
		ring_height = p.emission_ring_height, ring_axis = _v(p.emission_ring_axis),
		local = p.local_coords, shadow = p.cast_shadow, quad = [q.size.x, q.size.y],
		mat = _mat_kind(q.material), pos = _v(p.position),
	}
	if p.color_ramp != null: d["ramp"] = _ramp(p.color_ramp)
	if p.scale_amount_curve != null: d["curve"] = _curve(p.scale_amount_curve)
	return d

func _light(l: OmniLight3D) -> Dictionary:
	return {color = _c(l.light_color), range = l.omni_range, attenuation = l.omni_attenuation, pos = _v(l.position),
		shadow = l.shadow_enabled, fog = l.light_volumetric_fog_energy, energy = l.light_energy, visible = l.visible}

func _explosion(P: float) -> Dictionary:
	var root := Node3D.new()
	add_child(root)
	var e := Explosion.spawn(root, Vector3(2, 3, -4), P)
	var out := {power = P, ground = e.ground, flash = _light(e.flash), core = _light(e.core)}
	var layers := []
	for L in e.layers:
		var n: MeshInstance3D = L.node
		var kind := "sphere"
		if n.mesh is QuadMesh: kind = "flare"
		elif n.mesh is PlaneMesh: kind = "ring"
		var m: StandardMaterial3D = L.mat
		layers.append({kind = kind, r0 = L.r0, r1 = L.r1, life = L.life, a0 = L.a0, c = _c(L.c), y = n.position.y,
			blend = m.blend_mode, shading = m.shading_mode, billboard = m.billboard_mode, cull = m.cull_mode,
			world_y = n.global_position.y})
	out["layers"] = layers
	var parts := []
	var debris := []
	var decal := {}
	for ch in root.get_children():
		if ch is CPUParticles3D:
			var d := _particles(ch)
			d["global"] = _v(ch.global_position)
			parts.append(d)
		elif ch is VehDebris:
			var cs: CollisionShape3D = ch.get_child(1)
			var mi: MeshInstance3D = ch.get_child(0)
			var mat: StandardMaterial3D = mi.material_override
			debris.append({mass = ch.mass, life = ch.life, burn = ch.burn, shape = _v((cs.shape as BoxShape3D).size),
				mesh = _v((mi.mesh as BoxMesh).size), pos = _v(ch.global_position), vel = _v(ch.linear_velocity),
				ang = _v(ch.angular_velocity), ember = mat.emission_enabled, albedo = _c(mat.albedo_color),
				layer = ch.collision_layer, mask = ch.collision_mask, ccd = ch.continuous_cd,
				bounce = ch.physics_material_override.bounce, friction = ch.physics_material_override.friction})
		elif ch is Decal:
			decal = {size = _v(ch.size), cull = ch.cull_mask, pos = _v(ch.global_position)}
	out["particles"] = parts
	out["debris"] = debris
	out["decal"] = decal
	var sh = get_tree().get_first_node_in_group("veh_cam_shake")
	out["shake"] = sh.level if sh else -1.0
	if sh:
		sh.level = 0.0
	# время: ручные шаги по 1/60 с, снимаем в заданные моменты
	var series := []
	var next := 0
	var t := 0.0
	var dt := 1.0 / 60.0
	while next < SAMPLE_T.size():
		if t + 1e-9 >= SAMPLE_T[next]:
			var ls := []
			for L in e.layers:
				var n: MeshInstance3D = L.node
				var m: StandardMaterial3D = L.mat
				ls.append([n.visible, n.scale.x, m.albedo_color.a])
			series.append({t = e.t, flash = e.flash.light_energy, core = e.core.light_energy,
				flash_visible = e.flash.visible, core_visible = e.core.visible, layers = ls,
				freed = e.is_queued_for_deletion()})
			next += 1
			continue
		e._process(dt)
		t += dt
	out["series"] = series
	root.queue_free()
	return out

func _burner(cfg: Dictionary, levels: Array) -> Dictionary:
	var root := Node3D.new()
	add_child(root)
	var b := VehBurner.new()
	for k in cfg: b.set(k, cfg[k])
	root.add_child(b)
	if levels.size() > 0: b.set_levels(levels[0], levels[1], levels[2])
	var out := {cfg = cfg, levels = levels, smoke = _particles(b.smoke_p), fire = _particles(b.fire_p)}
	if b.light: out["light"] = _light(b.light)
	var dt := 1.0 / 60.0
	var series := []
	var times := [0.0, 0.5, 1.0, 3.0, 7.9, 8.1, 10.0, 15.0, 19.0, 19.9, 20.1, 25.0, 25.9, 26.1]
	var next := 0
	var guard := 0
	while next < times.size() and guard < 5000:
		guard += 1
		if b.t + 1e-9 >= times[next]:
			var d := {t = b.t, fade = b._fade(), smoke_emitting = b.smoke_p.emitting, fire_emitting = b.fire_p.emitting,
				smoke_scale = [b.smoke_p.scale_amount_min, b.smoke_p.scale_amount_max],
				fire_scale = [b.fire_p.scale_amount_min, b.fire_p.scale_amount_max],
				smoke_ramp = _ramp(b.smoke_p.color_ramp), freed = b.is_queued_for_deletion()}
			if b.light:
				d["light_visible"] = b.light.visible
				d["light_energy"] = b.light.light_energy
			series.append(d)
			next += 1
			continue
		if b.is_queued_for_deletion(): break
		b._process(dt)
	out["series"] = series
	root.queue_free()
	return out

func _debris(size: Vector3, life: float, burn: float) -> Dictionary:
	var root := Node3D.new()
	add_child(root)
	var mat := StandardMaterial3D.new()
	var d := VehDebris.spawn(root, Vector3(1, 2, 3), size, mat, Vector3(1, 5, 2), Vector3(3, 2, 1), life, burn)
	var out := {size = _v(size), life = life, burn = burn, mass = d.mass,
		shape = _v((d.get_child(1).shape as BoxShape3D).size), has_fire = d.fire != null}
	if d.fire: out["fire"] = _particles(d.fire)
	var series := []
	var dt := 1.0 / 60.0
	var times := [0.0, 0.5, burn - 0.05, burn + 0.05, life - 0.05, life + 0.3, life + 0.9, life + 1.4, life + 1.6]
	times.sort()
	var next := 0
	var guard := 0
	while next < times.size() and guard < 5000:
		guard += 1
		if d.t + 1e-9 >= times[next]:
			series.append({t = d.t, scale = d.scale.x, fire_emitting = d.fire != null and d.fire.emitting,
				fire_null = d.fire == null, freed = d.is_queued_for_deletion()})
			next += 1
			continue
		d._physics_process(dt)
	out["series"] = series
	root.queue_free()
	return out

func _shake() -> Dictionary:
	var out := {}
	var cam := Camera3D.new()
	add_child(cam)
	cam.make_current()
	var s = preload("res://scripts/fx/cam_shake.gd").new()
	add_child(s)
	var dt := 1.0 / 60.0
	var rows := []
	Settings.shake = true
	s.add(0.5)
	for i in 240:
		s._process(dt)
		if i % 6 == 0: rows.append([s.t, s.level, cam.h_offset, cam.v_offset])
	s.add(0.9); s.add(0.9)
	out["clamp"] = s.level
	for i in 120:
		s._process(dt)
		if i % 6 == 0: rows.append([s.t, s.level, cam.h_offset, cam.v_offset])
	s.add(0.4)
	Settings.shake = false
	s._process(dt)
	out["off"] = [s.level, cam.h_offset, cam.v_offset]
	Settings.shake = true
	s.add(0.0001)
	s._process(dt)
	out["tiny"] = [s.level, cam.h_offset, cam.v_offset]
	out["rows"] = rows
	s.queue_free()
	cam.queue_free()
	return out

func _lib() -> Dictionary:
	var out := {}
	var mats := {}
	for k in ["fire", "smoke", "dust", "spark", "glow"]:
		var m := VehFx.particle_mat(k)
		mats[k] = {shading = m.shading_mode, blend = m.blend_mode, billboard = m.billboard_mode,
			transparency = m.transparency, cull = m.cull_mode, vertex_color = m.vertex_color_use_as_albedo,
			albedo = _c(m.albedo_color), tex = (m.albedo_texture != null)}
	out["mats"] = mats
	var px := {}
	for name in ["glow", "ring"]:
		var img: Image = (VehFx.glow_tex() if name == "glow" else VehFx.ring_tex()).get_image()
		var rows := []
		for p in [[0, 0], [32, 32], [40, 32], [50, 32], [63, 32], [10, 10], [20, 40], [60, 5], [64, 64], [100, 64], [127, 64], [75, 30]]:
			if p[0] < img.get_width() and p[1] < img.get_height():
				rows.append([p[0], p[1], img.get_pixel(p[0], p[1]).a])
		px[name] = {w = img.get_width(), rows = rows}
	out["pixels"] = px
	out["puff_size"] = VehFx.puff_tex().get_width()
	out["scorch_size"] = VehFx.scorch_tex().get_width()
	var tex := SoftDust.tex()
	var sd := {ramp = _ramp(tex.gradient), w = tex.width, h = tex.height,
		from = [tex.fill_from.x, tex.fill_from.y], to = [tex.fill_to.x, tex.fill_to.y]}
	var dm := SoftDust.mat(Color(0.5, 0.4, 0.3, 0.8))
	sd["mat"] = {color = _c(dm.albedo_color), billboard = dm.billboard_mode, shading = dm.shading_mode, cull = dm.cull_mode, transparency = dm.transparency}
	out["soft_dust"] = sd
	out["layers"] = [VehFx.LAYER_WORLD, VehFx.LAYER_VEHICLE, VehFx.LAYER_DEBRIS]
	return out

func _save(path: String, data: Variant) -> void:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		failures += 1
		printerr("[fx_trace] cannot write ", path)
		return
	f.store_string(JSON.stringify(data))
	f.close()
	print("[fx_trace] wrote ", path)

func _ready() -> void:
	await get_tree().process_frame   # корень занят в _ready: add_child из него не работает
	seed(1105)
	var dir := _out_dir()
	var data := {}
	var ex := []
	for P in POWERS: ex.append(_explosion(P))
	data["explosions"] = ex
	data["burners"] = [
		_burner({smoke = 0.5, fire = 0.0, dark = 0.5, size = 1.0}, []),
		_burner({smoke = 1.0, fire = 1.0, dark = 0.0, size = 2.0, with_light = true, duration = 20.0, fade_s = 12.0, spread_radius = 0.5}, []),
		_burner({smoke = 0.8, fire = 0.3, dark = 0.9, size = 0.6, with_light = true}, [0.2, 0.8, 1.0]),
		_burner({smoke = 0.3, fire = 0.6, duration = 8.0, fade_s = 4.0, with_light = true}, [0.01, 0.01, -1.0]),
	]
	data["debris"] = [
		_debris(Vector3(0.3, 0.1, 0.4), 6.0, 1.6),
		_debris(Vector3(0.12, 0.05, 0.14), 4.5, 0.0),
		_debris(Vector3(0.44, 0.19, 0.52), 8.0, 1.6),
		_debris(Vector3(2.0, 1.0, 1.5), 3.0, 1.0),
		_debris(Vector3(0.02, 0.02, 0.02), 3.0, 0.0),
	]
	data["shake"] = _shake()
	data["lib"] = _lib()
	_save(dir.path_join("fx_trace.json"), data)
	print("[fx_trace] failures=", failures)
	get_tree().quit(failures)
