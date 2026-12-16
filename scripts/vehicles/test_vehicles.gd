extends Node3D
## Тест потока «Техника»: дорога, 2 УАЗа и 2 броневика едут по путям из kvartal-12,
## вертолёты над «стадионом». Клавиши:
##   ПКМ + мышь — обзор, WASD/QE — полёт камеры, Shift — быстрее
##   ЛКМ — выстрел из «винтовки» в центр экрана (Ballistics, source "rifle"), M — пулемётная очередь
##   E — взорвать ближайшую целую машину, R — перезапуск колонны
##   1 — полицейский вертолёт (подлёт и бой), 2 — ударный, 3 — сбить полицейский (10 попаданий)
##   T — замедление времени 0.25
## Скриншоты в облаке: -- --vshot=/tmp/v.png --scenario=drive|explode|burn|heli|smoke|crash|gunship

const PATHS := [
	[Vector3(-68.0, 0, -72.8), Vector3(-42.0, 0, -72.0), Vector3(-25.8, 0, -71.3), Vector3(-24.8, 0, -65.4), Vector3(-25.0, 0, -58.0), Vector3(-25.9, 0, -51.0), Vector3(-26.8, 0, -45.5)],
	[Vector3(-82.0, 0, -73.3), Vector3(-56.0, 0, -72.5), Vector3(-30.0, 0, -71.6), Vector3(-24.2, 0, -69.8), Vector3(-23.2, 0, -63.2), Vector3(-22.6, 0, -56.5), Vector3(-21.1, 0, -50.6), Vector3(-19.2, 0, -46.8)],
	[Vector3(-96.0, 0, -73.0), Vector3(-62.0, 0, -72.2), Vector3(-31.0, 0, -71.0), Vector3(-26.5, 0, -63.0), Vector3(-28.8, 0, -51.0), Vector3(-31.6, 0, -38.4)],
	[Vector3(-108.0, 0, -73.4), Vector3(-72.0, 0, -72.5), Vector3(-34.0, 0, -71.4), Vector3(-22.8, 0, -64.2), Vector3(-18.2, 0, -51.5), Vector3(-14.6, 0, -39.2)],
]
const KINDS := ["uaz", "uaz", "swat", "swat"]

var cam: Camera3D
var cars: Array[Vehicle] = []
var helis: Array[Heli] = []
var player: StaticBody3D
var hud_label: Label
var hud_t := 0.0
var look := Vector2(-0.6, -0.15)
var scenario := ""
var vshot := ""

class TestHud extends Label:
	var t := 0.0
	func message(s: String, dur := 1.6) -> void:
		text = s; t = dur; print("[hud] ", s)
	func _process(dt: float) -> void:
		t -= dt; visible = t > 0.0

class Lamp extends Node3D:
	var light: OmniLight3D
	var bulb: MeshInstance3D
	func _ready() -> void:
		add_to_group("breakable_lamp")
		var post := MeshInstance3D.new(); var cm := CylinderMesh.new(); cm.top_radius = 0.07; cm.bottom_radius = 0.1; cm.height = 6
		post.mesh = cm; post.position.y = 3; add_child(post)
		bulb = MeshInstance3D.new(); var sm := SphereMesh.new(); sm.radius = 0.25; sm.height = 0.5; bulb.mesh = sm
		var m := StandardMaterial3D.new(); m.emission_enabled = true; m.emission = Color(1, 0.7, 0.4); m.emission_energy_multiplier = 4
		bulb.material_override = m; bulb.position.y = 6.1; add_child(bulb)
		light = OmniLight3D.new(); light.light_color = Color(1, 0.65, 0.35); light.light_energy = 6; light.omni_range = 22
		light.position.y = 6.1; add_child(light)
	func break_lamp() -> void:
		light.visible = false; bulb.visible = false

class Dummy extends RigidBody3D:
	## «Человек» для проверки ударной волны: получает apply_blast.
	func _ready() -> void:
		add_to_group("actor")
		collision_layer = 2; collision_mask = 1 | 4 | 16
		var mi := MeshInstance3D.new(); var cm := CapsuleMesh.new(); cm.radius = 0.3; cm.height = 1.8
		mi.mesh = cm; var m := StandardMaterial3D.new(); m.albedo_color = Color(0.25, 0.3, 0.45); mi.material_override = m
		add_child(mi)
		var cs := CollisionShape3D.new(); var sh := CapsuleShape3D.new(); sh.radius = 0.3; sh.height = 1.8
		cs.shape = sh; add_child(cs)
	func apply_blast(pos: Vector3, power: float) -> void:
		var d := global_position - pos
		var k := clampf(1.0 - d.length() / (14.5 * power), 0.25, 1.0)
		apply_central_impulse((d.normalized() + Vector3(0, 0.8, 0)) * 600.0 * k * power)
		print("[blast] actor ", name, " k=", snappedf(k, 0.01))

func _ready() -> void:
	Ballistics.clear()
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--scenario="): scenario = a.substr(11)
		elif a.begins_with("--vshot="): vshot = a.substr(8)
	_env()
	_world()
	cam = Camera3D.new(); cam.fov = 70; cam.far = 1500
	cam.doppler_tracking = Camera3D.DOPPLER_TRACKING_PHYSICS_STEP
	add_child(cam)
	cam.position = Vector3(-6, 3.2, -26)
	_apply_look()
	var ui := CanvasLayer.new(); add_child(ui)
	var hud := TestHud.new(); hud.add_to_group("hud"); hud.position = Vector2(40, 40)
	hud.add_theme_font_size_override("font_size", 30); hud.modulate = Color(1, 0.85, 0.5)
	ui.add_child(hud)
	var help := Label.new(); help.position = Vector2(20, 860)
	help.text = "ЛКМ выстрел · M очередь · E взрыв · R колонна · 1/2 вертолёты · 3 сбить · T замедление · ПКМ обзор · WASD"
	help.modulate = Color(1, 1, 1, 0.6); ui.add_child(help)
	_start_column()
	if OS.get_cmdline_user_args().has("--notaa"): get_viewport().use_taa = false
	if scenario != "": _run_scenario()

func _env() -> void:
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.06, 0.08, 0.13)
	sky_mat.sky_horizon_color = Color(0.25, 0.21, 0.2)
	sky_mat.ground_horizon_color = Color(0.06, 0.06, 0.07)
	sky_mat.ground_bottom_color = Color(0.02, 0.02, 0.02)
	var sky := Sky.new(); sky.sky_material = sky_mat
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY; env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_SKY; env.ambient_light_energy = 2.0
	env.tonemap_mode = Environment.TONE_MAPPER_AGX; env.tonemap_exposure = 1.8
	env.glow_enabled = true; env.glow_intensity = 0.9
	env.fog_enabled = true; env.fog_light_color = Color(0.13, 0.12, 0.13); env.fog_density = 0.0025
	env.volumetric_fog_enabled = true; env.volumetric_fog_density = 0.006
	env.volumetric_fog_albedo = Color(0.8, 0.8, 0.85)
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var moon := DirectionalLight3D.new()
	moon.light_color = Color(0.55, 0.62, 0.8); moon.light_energy = 1.0
	moon.shadow_enabled = true; moon.directional_shadow_max_distance = 150
	moon.rotation_degrees = Vector3(-35, 30, 0)
	add_child(moon)

func _mat(c: Color, rough := 0.9) -> StandardMaterial3D:
	var m := StandardMaterial3D.new(); m.albedo_color = c; m.roughness = rough; return m

func _box(size: Vector3, pos: Vector3, m: Material) -> void:
	var body := StaticBody3D.new()
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size
	mi.mesh = bm; mi.material_override = m; body.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = size; cs.shape = sh
	body.add_child(cs); body.position = pos; add_child(body)

func _world() -> void:
	_box(Vector3(600, 1, 600), Vector3(0, -0.5, 0), _mat(Color(0.2, 0.21, 0.2), 0.8))
	var road := _mat(Color(0.09, 0.09, 0.1), 0.25)
	_box(Vector3(140, 0.04, 9), Vector3(-60, 0.02, -72.5), road)
	_box(Vector3(14, 0.04, 40), Vector3(-24, 0.02, -52), road)
	var field := _mat(Color(0.16, 0.26, 0.14), 0.9)
	_box(Vector3(60, 0.04, 36), Vector3(-45, 0.02, -15), field)   # «стадион»
	var panel := _mat(Color(0.5, 0.49, 0.46))
	_box(Vector3(12, 15, 40), Vector3(5, 7.5, -20), panel)
	_box(Vector3(50, 18, 12), Vector3(-40, 9, -95), panel)
	for i in 6:
		var l := Lamp.new(); add_child(l); l.position = Vector3(-15 - i * 9, 0, -66)
	var stadium := Marker3D.new(); stadium.name = "StadiumField"; add_child(stadium)
	stadium.position = Vector3(-42, 0, -18)
	player = StaticBody3D.new(); player.add_to_group("player")
	var cs := CollisionShape3D.new(); var cap := CapsuleShape3D.new(); cs.shape = cap; cs.position.y = 0.9
	player.add_child(cs); add_child(player); player.position = Vector3(-6, 0, -26)
	for i in 6:
		var d := Dummy.new(); d.name = "Dummy%d" % i; add_child(d)
		d.position = Vector3(-22 - i * 2.2, 0.95, -44 + (i % 2) * 2.0)

func _start_column() -> void:
	for c in cars: if is_instance_valid(c): c.queue_free()
	cars.clear()
	for i in PATHS.size():
		var v := Vehicle.new()
		v.configure(KINDS[i], i)
		v.siren = i == 0
		add_child(v)
		v.drive_path(PackedVector3Array(PATHS[i]))
		v.arrived.connect(func(): print("[car] ", i, " приехал, высадка: ", v.unload_points()))
		v.exploded.connect(func(_v): print("[car] ", i, " взорван"))
		cars.append(v)

func _spawn_heli(kind: String) -> Heli:
	var h := Heli.new(); h.configure(kind); add_child(h)
	h.arena_center = Vector3(-23, 0, -21)
	h.approach()
	h.destroyed.connect(func(_h): print("[heli] сбит"))
	h.crashed.connect(func(_h): print("[heli] упал"))
	helis.append(h)
	return h

func _nearest_car() -> Vehicle:
	var best: Vehicle = null; var bd := INF
	for c in cars:
		if c.is_exploded or c.armored: continue
		var d := c.global_position.distance_to(cam.global_position)
		if d < bd: bd = d; best = c
	return best

func _apply_look() -> void:
	cam.rotation = Vector3(look.y, look.x, 0)

func _look_at(from: Vector3, to: Vector3) -> void:
	cam.global_position = from
	var d := to - from
	look = Vector2(atan2(-d.x, -d.z), atan2(d.y, Vector2(d.x, d.z).length()))
	_apply_look()

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventMouseMotion and Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT):
		look.x -= e.relative.x * 0.003; look.y = clampf(look.y - e.relative.y * 0.003, -1.5, 1.5)
		_apply_look()
	if e is InputEventMouseButton and e.pressed and e.button_index == MOUSE_BUTTON_LEFT:
		_shoot("rifle", 245.0)
	if e is InputEventKey and e.pressed and not e.echo:
		match e.physical_keycode:
			KEY_E: var c := _nearest_car(); if c: c.explode()
			KEY_R: _start_column()
			KEY_1: _spawn_heli("police")
			KEY_2: _spawn_heli("gunship")
			KEY_3:
				for h in helis: if is_instance_valid(h) and h.alive and not h.invulnerable: _kill(h)
			KEY_M: _mg_burst()
			KEY_T: Engine.time_scale = 1.0 if Engine.time_scale < 0.9 else 0.25

func _shoot(src: String, spd: float) -> void:
	var f := -cam.global_basis.z
	Ballistics.fire(cam.global_position + f * 0.5, f * spd, 3.8, 0.04, 1.0, src, src == "mg")

func _mg_burst() -> void:
	for i in 15:
		_shoot("mg", 235.0)
		await get_tree().create_timer(0.08).timeout

func _kill(h: Heli) -> void:
	var info := {position = h.global_position, velocity = Vector3.DOWN, source = "rifle", zone = "tail"}
	while h.alive:
		h.on_bullet(info.duplicate())

func _process(dt: float) -> void:
	var mv := Vector3.ZERO
	if Input.is_physical_key_pressed(KEY_W): mv.z -= 1
	if Input.is_physical_key_pressed(KEY_S): mv.z += 1
	if Input.is_physical_key_pressed(KEY_A): mv.x -= 1
	if Input.is_physical_key_pressed(KEY_D): mv.x += 1
	if Input.is_physical_key_pressed(KEY_Q): mv.y -= 1
	if Input.is_physical_key_pressed(KEY_E) and false: mv.y += 1
	if mv != Vector3.ZERO:
		var sp := 30.0 if Input.is_physical_key_pressed(KEY_SHIFT) else 10.0
		cam.global_position += cam.global_basis * mv.normalized() * sp * dt / maxf(Engine.time_scale, 0.1)

# ---------- Сценарии для скриншотов ----------

func _wait(s: float) -> void:
	await get_tree().create_timer(s, false).timeout

func _snap() -> void:
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(vshot)
	print("[vshot] ", vshot)
	for h in helis: if is_instance_valid(h): print("[heli] ", h.kind, " выстрелов: ", h.shot_n, " hp: ", h.health, " режим: ", h.mode)
	get_tree().quit()

func _run_scenario() -> void:
	match scenario:
		"drive":
			_look_at(Vector3(-12, 4.5, -46), Vector3(-34, 1, -70))
			await _wait(3.2)
		"arrive":
			_look_at(Vector3(-10, 3.0, -30), Vector3(-24, 1, -46))
			await _wait(8.0)
		"explode":
			_look_at(Vector3(-11, 3.5, -30), Vector3(-25, 2, -46))
			await _wait(6.5)
			cars[0].explode()
			await _wait(0.4)
		"burn":
			_look_at(Vector3(-11, 3.5, -30), Vector3(-25, 2, -46))
			await _wait(6.5)
			cars[0].explode()
			await _wait(5.0)
		"heli":
			for c in cars: c.queue_free()
			cars.clear()
			var h := Heli.new(); h.configure("police"); add_child(h)
			h.global_position = Vector3(-22, 13, -34); h.hover_at(Vector3(-22, 13, -34))
			helis.append(h)
			_look_at(Vector3(-6, 2.0, -26), Vector3(-22, 11, -34))
			await _wait(4.0)
		"smoke":
			for c in cars: c.queue_free()
			cars.clear()
			var h := Heli.new(); h.configure("police"); add_child(h)
			h.global_position = Vector3(-24, 15, -36); h.hover_at(Vector3(-24, 15, -36))
			helis.append(h)
			_look_at(Vector3(-6, 2.0, -26), Vector3(-24, 13, -36))
			await _wait(1.0)
			var info := {position = h.global_position, velocity = Vector3.DOWN, source = "rifle", zone = "body"}
			for i in 8: h.on_bullet(info.duplicate())
			await _wait(3.0)
		"crash":
			for c in cars: c.queue_free()
			cars.clear()
			var h := Heli.new(); h.configure("police"); add_child(h)
			h.global_position = Vector3(-30, 18, -30); h.hover_at(Vector3(-30, 18, -30))
			helis.append(h)
			_look_at(Vector3(-8, 6.0, -4), Vector3(-40, 3, -18))
			await _wait(1.0)
			_kill(h)
			await h.crashed
			await _wait(0.35)
		"wreck":
			for c in cars: c.queue_free()
			cars.clear()
			var h := Heli.new(); h.configure("police"); add_child(h)
			h.global_position = Vector3(-30, 18, -30); h.hover_at(Vector3(-30, 18, -30))
			helis.append(h)
			_look_at(Vector3(-22, 4.0, -4), Vector3(-42, 1.5, -18))
			await _wait(1.0)
			_kill(h)
			await h.crashed
			await _wait(6.0)
		"gunship":
			for c in cars: c.queue_free()
			cars.clear()
			var h := Heli.new(); h.configure("gunship"); add_child(h)
			h.global_position = Vector3(-36, 18, -44); h.hover_at(Vector3(-36, 18, -44)); h.gun_cool = 0.5
			helis.append(h)
			_look_at(Vector3(-4, 2.0, -20), Vector3(-36, 15, -44))
			await _wait(3.0)
			while h.burst.is_empty(): await get_tree().physics_frame
			await _wait(0.6)
			print("[heli] трассеров в полёте: ", h.tracers.size())
		"selftest":
			# пули Ballistics по мотору УАЗа и по вертолёту
			var car := cars[0]
			await _wait(7.0)
			for i in 3:
				var e := car.engine_point()
				var from := e + Vector3(8, 0.2, 3)
				Ballistics.fire(from, (e - from).normalized() * 245.0, 0.0, 0.0, 1.0, "rifle")
				await _wait(0.3)
			print("[selftest] мотор: ", car.engine_hits, " взорван: ", car.is_exploded)
			var sw := cars[2]
			for i in 8:
				var e2 := sw.engine_point()
				var from2 := e2 + Vector3(8, 0.2, 3)
				Ballistics.fire(from2, (e2 - from2).normalized() * 245.0, 0.0, 0.0, 1.0, "rifle")
				await _wait(0.3)
			sw.explode()
			print("[selftest] SWAT после 8 пуль и explode(): взорван ", sw.is_exploded)
			var h := Heli.new(); h.configure("police"); add_child(h)
			h.global_position = Vector3(0, 20, 0); h.hover_at(Vector3(0, 20, 0)); h.weapons_free = false
			await _wait(0.5)
			for i in 12:
				var from := Vector3(10, 21, 6)
				Ballistics.fire(from, (h.global_position + Vector3(0, 1.4, 0) - from).normalized() * 245.0, 0.0, 0.0, 1.0, "rifle")
				await _wait(0.25)
			print("[selftest] вертолёт hp: ", h.health, " режим: ", h.mode)
			var g := Heli.new(); g.configure("gunship"); add_child(g)
			g.global_position = Vector3(30, 20, 0); g.hover_at(Vector3(30, 20, 0)); g.weapons_free = false
			await _wait(0.5)
			for i in 30:
				var from := Vector3(40, 21, 6)
				Ballistics.fire(from, (g.global_position + Vector3(0, 2, 0) - from).normalized() * 235.0, 0.0, 0.0, 1.0, "mg")
				await _wait(0.08)
			print("[selftest] ударный hp: ", g.health, " режим: ", g.mode)
			get_tree().quit()
			return
		"debris":
			for c in cars: c.queue_free()
			cars.clear()
			var m := StandardMaterial3D.new(); m.albedo_color = Color(0.3, 0.3, 0.3)
			var d := VehDebris.spawn(self, Vector3(-10, 2, -30), Vector3(0.6, 0.2, 0.6), m, Vector3.ZERO, Vector3(12, 9, 14), 30.0, 20.0)
			d.gravity_scale = 0.0
			var d2 := VehDebris.spawn(self, Vector3(-13, 2, -30), Vector3(0.6, 0.2, 0.6), m, Vector3.ZERO, Vector3(12, 9, 14), 30.0, 20.0)
			d2.gravity_scale = 0.0
			await get_tree().process_frame
			d2.fire.visible = false
			_look_at(Vector3(-11.5, 2.5, -25), Vector3(-11.5, 2, -30))
			await _wait(1.5)
		"helimodels":
			for c in cars: c.queue_free()
			cars.clear()
			var hp := Heli.new(); hp.configure("police"); add_child(hp)
			hp.global_position = Vector3(-16, 7, -34); hp.hover_at(hp.global_position); hp.weapons_free = false
			var hg := Heli.new(); hg.configure("gunship"); add_child(hg)
			hg.global_position = Vector3(-30, 8, -36); hg.hover_at(hg.global_position); hg.weapons_free = false
			helis.append_array([hp, hg])
			_look_at(Vector3(-4, 5.0, -22), Vector3(-22, 7, -38))
			await _wait(2.0)
		"models":
			for c in cars: c.queue_free()
			cars.clear()
			var a := Vehicle.new(); a.configure("uaz", 0); a.siren = false; add_child(a); a.park(Vector3(-14, 0, -34), -2.3)
			var b := Vehicle.new(); b.configure("swat", 1); b.siren = false; add_child(b); b.park(Vector3(-20.5, 0, -37), -2.0)
			_look_at(Vector3(-8, 2.6, -28), Vector3(-17, 1, -36))
			await _wait(1.0)
	await _snap()
