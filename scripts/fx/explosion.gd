class_name Explosion
extends Node3D
## Взрыв (один, без вторичного): вспышка света, ядро, ударные кольца по земле, огненный шар,
## столб, гриб дыма, пыль, искры, раскалённые обломки (слой 5), пятно гари, звук, тряска.
## Ударная волна: у узлов группы `actor` (и игрока) в радиусе вызывается apply_blast(pos, power).
## Фонари группы `breakable_lamp` в радиусе бьются через break_lamp().
##   Explosion.spawn(get_tree().current_scene, pos, 1.0)
## power 1.0 ≈ УАЗ (в kvartal-12 УАЗ 1.35, вертолёт 2.6 для огненного шара).

const BLAST_RADIUS := 14.5      # радиус ударной волны при power 1
const LAMP_RADIUS := 21.5

var power := 1.0
var t := 0.0
var flash: OmniLight3D
var core: OmniLight3D
var layers: Array = []   # [{node, r0, r1, life, a0, mat}]
var ground := 0.0

static func spawn(parent: Node, pos: Vector3, p: float = 1.0) -> Explosion:
	var e := Explosion.new()
	e.power = p
	parent.add_child(e)
	e.global_position = pos
	e._boom()
	return e

func _boom() -> void:
	var pos := global_position
	ground = VehFx.ground_y(get_world_3d(), pos, pos.y - 1.0)
	var P := power
	# --- свет: яркая вспышка + оранжевое ядро
	flash = OmniLight3D.new()
	flash.light_color = Color(1.0, 0.78, 0.5)
	flash.omni_range = 38.0 * sqrt(P); flash.omni_attenuation = 1.2
	flash.position = Vector3(0, 2.5, 0); flash.shadow_enabled = true
	flash.light_volumetric_fog_energy = 0.15
	add_child(flash)
	core = OmniLight3D.new()
	core.light_color = Color(1.0, 0.5, 0.2)
	core.omni_range = 18.0 * sqrt(P)
	core.position = Vector3(0, 1.2, 0)
	core.light_volumetric_fog_energy = 0.3
	add_child(core)
	# --- слои вспышки (как makeBlastPack)
	_flare(Color(1, 1, 1), 5.5, 30, 0.38, 1.2, 0.55)
	_flare(Color(1.0, 0.7, 0.3), 9, 40, 0.7, 1.8, 0.45)
	_sphere(Color(1, 0.95, 0.85), 0.8, 3.4, 0.14, 0.35, 0.6)
	_sphere(Color(1, 0.8, 0.5), 1.0, 4.6, 0.24, 0.35, 0.35)
	_ring(Color(1, 0.96, 0.82), 1.4, 21, 0.3, 0.42)
	_ring(Color(1, 0.6, 0.2), 1.0, 26, 0.46, 0.26)
	# --- огненный шар (spawnFireball)
	var root := get_parent()
	var fire_ramp := VehFx.gradient([[0, Color(1, 0.9, 0.65, 0.8)], [0.12, Color(1, 0.55, 0.16, 0.7)], [0.45, Color(0.75, 0.2, 0.04, 0.4)], [1, Color(0.2, 0.05, 0.02, 0)]])
	VehFx.burst(root, pos, {amount = 34 * P, life = 1.5, rand = 0.45, mat = "fire", size = 1.0,
		grow = [1.1 * P, 5.2 * P], vel = [4.5 * P, 11.5 * P], spread = 180, dir = Vector3.UP,
		gravity = Vector3(0, 3.6, 0), damp = [6.0, 12.0], ramp = fire_ramp, box = 0.4 * P, spin = 90})
	VehFx.burst(root, pos, {amount = 10 * P, life = 1.6, rand = 0.4, mat = "fire", size = 1.0,
		grow = [1.4 * P, 4.4 * P], vel = [9 * P, 15 * P], spread = 12, dir = Vector3.UP,
		gravity = Vector3(0, 1.5, 0), damp = [8.0, 12.0], ramp = fire_ramp, box = 0.6, spin = 60})
	# гриб дыма: светлый снизу (подсвечен огнём), темнеет
	var smoke_ramp := VehFx.gradient([[0, Color(0.35, 0.3, 0.27, 0)], [0.06, Color(0.32, 0.28, 0.25, 0.88)], [0.35, Color(0.17, 0.17, 0.18, 0.75)], [1, Color(0.2, 0.2, 0.21, 0)]])
	VehFx.burst(root, pos + Vector3(0, 0.6, 0), {amount = 28 * P, life = 8.0, rand = 0.4, mat = "smoke",
		size = 1.0, grow = [2.2 * P, 11.0 * P], vel = [3.0 * P, 7.0 * P], spread = 55, dir = Vector3.UP,
		gravity = Vector3(1.1, 0.9, 0.4), damp = [1.2, 2.0], ramp = smoke_ramp, box = 1.6 * P,
		delay = 0.1, explode = 0.8, spin = 15})
	# пыль по земле кольцом
	var dust_ramp := VehFx.gradient([[0, Color(0.42, 0.4, 0.37, 0.0)], [0.1, Color(0.42, 0.4, 0.37, 0.42)], [1, Color(0.4, 0.38, 0.36, 0)]])
	VehFx.burst(root, Vector3(pos.x, ground + 0.5, pos.z), {amount = 20 * P, life = 2.6, rand = 0.4,
		mat = "dust", size = 1.0, grow = [1.4 * P, 6.0 * P], vel = [9 * P, 15 * P], spread = 90,
		dir = Vector3.UP, flatness = 0.95, gravity = Vector3(0, 0.35, 0), damp = [5.0, 8.0],
		ramp = dust_ramp, ring = 1.2 * P, spin = 20})
	# искры
	var spark_ramp := VehFx.gradient([[0, Color(1, 0.9, 0.6, 1)], [0.6, Color(1, 0.5, 0.15, 1)], [1, Color(0.8, 0.2, 0.05, 0)]])
	VehFx.burst(root, pos, {amount = 75, life = 1.1, rand = 0.6, mat = "spark", size = 0.12,
		grow = [1.0, 0.6], vel = [6, 22], spread = 75, dir = Vector3.UP, gravity = Vector3(0, -9.8, 0),
		damp = [0.5, 1.5], ramp = spark_ramp, box = 0.6, scale_min = 0.4})
	# --- обломки: куски железа и угли
	var scrap := StandardMaterial3D.new(); scrap.albedo_color = Color(0.09, 0.085, 0.08); scrap.roughness = 0.9
	var ember := StandardMaterial3D.new(); ember.albedo_color = Color(0.2, 0.06, 0.02)
	ember.emission_enabled = true; ember.emission = Color(1.0, 0.4, 0.1); ember.emission_energy_multiplier = 3.0
	var n := int(round(14 + 8 * P))
	for i in n:
		var sz := Vector3(randf_range(0.12, 0.44), randf_range(0.05, 0.19), randf_range(0.14, 0.52))
		var off := Vector3(randf_range(-0.9, 0.9), randf_range(0.2, 1.2), randf_range(-0.9, 0.9))
		var out := off.normalized()
		var v := out * randf_range(7, 20) + Vector3(0, randf_range(6, 17), 0)
		var av := Vector3(randf_range(-16, 16), randf_range(-16, 16), randf_range(-16, 16))
		VehDebris.spawn(root, pos + off, sz, ember if i % 4 == 0 else scrap, v, av,
			randf_range(4.5, 8.0), 1.6 if i % 5 == 0 else 0.0)
	# --- пятно гари
	var dec := Decal.new()
	dec.texture_albedo = VehFx.scorch_tex()
	var sc := 9.5 * sqrt(P)
	dec.size = Vector3(sc, 3.0, sc)
	dec.cull_mask = 1
	root.add_child(dec)
	dec.global_position = Vector3(pos.x, ground, pos.z)
	dec.rotation.y = randf() * TAU
	# --- звук, тряска, ударная волна
	Sfx.explosion(pos, power)
	var cam := get_viewport().get_camera_3d()
	var cd := cam.global_position.distance_to(pos) if cam else 30.0
	VehFx.shake(get_tree(), clampf(1.4 * P / (1.0 + cd * 0.06), 0.0, 1.0))
	_shockwave(pos)

func _shockwave(pos: Vector3) -> void:
	var r := BLAST_RADIUS * power + 2.0
	for g in ["actor", "player"]:
		for a in get_tree().get_nodes_in_group(g):
			if a is Node3D and a.has_method("apply_blast") and (a as Node3D).global_position.distance_to(pos) <= r:
				a.apply_blast(pos, power)
	for d in get_tree().get_nodes_in_group("destructible"):   # школа и т.п.: сами решают, что задето
		if d.has_method("apply_blast"): d.apply_blast(pos, power)
	var broke := false
	for l in get_tree().get_nodes_in_group("breakable_lamp"):
		if l is Node3D and l.has_method("break_lamp") and (l as Node3D).global_position.distance_to(pos) <= LAMP_RADIUS * power:
			l.break_lamp(); broke = true
	if broke: Sfx.play_at("glass", pos, -4.0)

func _layer_mat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.blend_mode = BaseMaterial3D.BLEND_MODE_ADD
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.albedo_color = c
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.no_depth_test = false
	return m

func _flare(c: Color, r0: float, r1: float, life: float, y: float, a0: float) -> void:
	var mi := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2(1, 1)
	var m := _layer_mat(c); m.albedo_texture = VehFx.glow_tex(); m.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
	mi.mesh = q; mi.material_override = m; mi.position = Vector3(0, y, 0)
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	layers.append({node = mi, r0 = r0 * sqrt(power), r1 = r1 * sqrt(power), life = life, a0 = a0, mat = m, c = c})

func _sphere(c: Color, r0: float, r1: float, life: float, y: float, a0: float) -> void:
	var mi := MeshInstance3D.new(); var s := SphereMesh.new(); s.radius = 0.5; s.height = 1.0
	s.radial_segments = 16; s.rings = 8
	var m := _layer_mat(c)
	mi.mesh = s; mi.material_override = m
	mi.position = Vector3(randf_range(-0.3, 0.3), y, randf_range(-0.3, 0.3))
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	layers.append({node = mi, r0 = r0 * power, r1 = r1 * power, life = life, a0 = a0, mat = m, c = c})

func _ring(c: Color, r0: float, r1: float, life: float, a0: float) -> void:
	var mi := MeshInstance3D.new(); var q := PlaneMesh.new(); q.size = Vector2(1, 1)
	var m := _layer_mat(c); m.albedo_texture = VehFx.ring_tex()
	mi.mesh = q; mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	mi.global_position = Vector3(global_position.x, ground + 0.15, global_position.z)
	layers.append({node = mi, r0 = r0 * power, r1 = r1 * power, life = life, a0 = a0, mat = m, c = c})

func _process(dt: float) -> void:
	t += dt
	# свет: резкая вспышка и затухание (как blastFlash 1.45 → 0)
	var f := exp(-t * 5.0)
	flash.light_energy = 30.0 * power * f
	core.light_energy = 14.0 * power * exp(-t * 1.6) * (0.85 + 0.15 * sin(t * 40.0))
	if t > 3.0:
		flash.visible = false; core.visible = false
	for L in layers:
		var u: float = t / L.life
		var n: MeshInstance3D = L.node
		if u >= 1.0:
			n.visible = false; continue
		var g := 1.0 - (1.0 - u) * (1.0 - u)
		n.scale = Vector3.ONE * lerpf(L.r0, L.r1, g)
		var m: StandardMaterial3D = L.mat
		m.albedo_color = Color(L.c, L.a0 * (1.0 - u) * (1.0 - u))
	if t > 12.0: queue_free()
