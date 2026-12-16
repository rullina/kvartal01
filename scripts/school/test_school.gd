extends Node3D
## Тест интерьера школы. Свободная камера: WASD + мышь, Shift — быстро, Q/E — вниз/вверх.
## G — взрыв (РПГ) в точке прицела, L — свет, H — люк, 1..8 — ракурсы, N — ночь/рассвет.
## Аргументы: --view=имя  --time=night|dawn|day  --blast  --lights  --hatch

const SchoolScript := preload("res://scripts/school/school.gd")

var school: School
var cam: Camera3D
var moon: DirectionalLight3D
var env: Environment
var yaw := 0.0
var pitch := 0.0
var time_k := 0.0

const VIEWS := {
	"corridor2": [Vector3(-14, 5.95, 3.4), Vector3(4, 5.6, 3.6)],
	"corridor2w": [Vector3(4, 5.95, 3.6), Vector3(-14, 5.6, 3.3)],
	"class": [Vector3(-9.0, 2.3, 7.0), Vector3(-17.8, 1.5, 10.0)],
	"chem": [Vector3(-19.4, 6.1, 6.4), Vector3(-27, 5.2, 10.5)],
	"gym": [Vector3(14.2, 4.2, 1.0), Vector3(20.5, 1.2, -14.0)],
	"vestibule": [Vector3(15.5, 2.3, 13.0), Vector3(12.0, 1.4, 4.0)],
	"foyer": [Vector3(12.0, 2.3, 4.0), Vector3(20.5, 1.2, 12.0)],
	"stairs": [Vector3(12.5, 2.4, 6.6), Vector3(8.4, 3.0, 11.0)],
	"hatch": [Vector3(-20.2, 5.9, 1.3), Vector3(-18.6, 6.3, -2.2)],
	"library": [Vector3(-21.6, 6.1, 1.4), Vector3(-27, 5.0, -4.0)],
	"canteen": [Vector3(-21.6, 2.3, 1.6), Vector3(-27, 1.0, -4.0)],
	"computers": [Vector3(20.8, 6.1, 6.0), Vector3(12.0, 5.0, 11.0)],
	"outside": [Vector3(-3, 6.0, 30.0), Vector3(-3, 4.0, 8.0)],
	"court": [Vector3(-3, 7.0, -14.0), Vector3(-6, 4.0, 2.0)],
	"top": [Vector3(-3, 60, -2.0), Vector3(-3, 0, -2.0)],
	"blastout": [Vector3(-3, 3.0, -9.0), Vector3(-3, 2.0, 2.0)],
	"blastin": [Vector3(-3, 2.0, 4.4), Vector3(-3, 2.0, 2.0)],
}

func _ready() -> void:
	_env()
	var ground := StaticBody3D.new()
	var gm := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(300, 300); gm.mesh = pm
	var gmat := StandardMaterial3D.new(); gmat.albedo_color = Color(0.2, 0.21, 0.2); gmat.roughness = 0.4
	gm.material_override = gmat; ground.add_child(gm)
	var gs := CollisionShape3D.new(); var wb := WorldBoundaryShape3D.new(); gs.shape = wb; ground.add_child(gs)
	add_child(ground)
	school = SchoolScript.new(); school.name = "School"; add_child(school)
	_roof_stubs()
	cam = Camera3D.new(); cam.fov = 70; cam.near = 0.05; cam.far = 600; add_child(cam); cam.current = true
	var view := "corridor2"
	var t := "night"
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--view="): view = a.substr(7)
		elif a.begins_with("--time="): t = a.substr(7)
		elif a.begins_with("--lights="): school.set_lights(float(a.substr(9)))
		elif a == "--hatch": school.hatch.open(0.01)
		elif a == "--nofog": env.volumetric_fog_enabled = false
		elif a.begins_with("--cut="):
			# план этажа сверху: ортокамера, всё выше отметки отрезано ближней плоскостью
			cam.projection = Camera3D.PROJECTION_ORTHOGONAL; cam.size = 56.0
			cam.near = 60.0 - float(a.substr(6)); view = "top"
	_set_time({"night": 0.0, "dawn": 0.6, "day": 1.0}.get(t, 0.0))
	_view(view)
	if OS.get_cmdline_user_args().has("--blast"):
		await get_tree().physics_frame
		school.blast(Vector3(-3, 1.9, 2.19), 1.5, 12.0)
		for i in 50: await get_tree().physics_frame
	if OS.get_cmdline_user_args().has("--stats"):
		for i in 4: await get_tree().process_frame
		print("[stats] draw calls %d, objects %d, primitives %d, nodes %d" % [
			Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME),
			Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME),
			Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME),
			Performance.get_monitor(Performance.OBJECT_NODE_COUNT)])
	if not OS.get_cmdline_user_args().has("--nomouse"): Input.mouse_mode = Input.MOUSE_MODE_CAPTURED

func _roof_stubs() -> void:
	# плоские заглушки крыш (в игре крыши даёт поток «Карта»)
	var m := StandardMaterial3D.new(); m.albedo_color = Color(0.4, 0.42, 0.42)
	for r in [[Rect2(-28.5, 1.5, 51, 13), 8.5], [Rect2(-28.5, -11.5, 11, 13), 8.5], [Rect2(12.5, -18.5, 10.5, 21), 8.52], [Rect2(6.1, -5.3, 7.4, 7.4), 6.0]]:
		var rc: Rect2 = r[0]
		var mi := MeshInstance3D.new(); var bm := BoxMesh.new()
		bm.size = Vector3(rc.size.x, 0.2, rc.size.y); mi.mesh = bm; mi.material_override = m
		mi.position = Vector3(rc.get_center().x, r[1] + 0.1, rc.get_center().y)
		add_child(mi)
	# дыра под люк в заглушке не нужна: проверяем люк изнутри

func _env() -> void:
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.08, 0.1, 0.16)
	sky_mat.sky_horizon_color = Color(0.25, 0.28, 0.34)
	sky_mat.ground_horizon_color = Color(0.1, 0.1, 0.12)
	sky_mat.ground_bottom_color = Color(0.03, 0.03, 0.04)
	var sky := Sky.new(); sky.sky_material = sky_mat
	env = Environment.new()
	env.background_mode = Environment.BG_SKY; env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.42, 0.47, 0.58)
	env.ambient_light_energy = 0.6
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.6
	env.ssao_enabled = true
	env.glow_enabled = true
	env.volumetric_fog_enabled = true
	env.volumetric_fog_density = 0.0
	env.volumetric_fog_albedo = Color(0.85, 0.85, 0.9)
	env.volumetric_fog_ambient_inject = 0.1
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	moon = DirectionalLight3D.new()
	moon.shadow_enabled = true
	moon.directional_shadow_max_distance = 120
	moon.light_volumetric_fog_energy = 3.0
	add_child(moon)

## k: 0 — ночь (луна на северо-северо-западе, как moonAxis в kvartal-12), 1 — утро (солнце на северо-востоке).
func _set_time(k: float) -> void:
	time_k = k
	var moon_dir := Vector3(-0.43, 0.36, -1.0).normalized()
	var sun_dir := Vector3(0.82, 0.32, -0.52).normalized()
	var d := moon_dir.lerp(sun_dir, smoothstep(0.3, 0.8, k)).normalized()
	moon.look_at_from_position(d * 100.0, Vector3.ZERO, Vector3.UP)
	moon.light_color = Color(0.62, 0.72, 0.95).lerp(Color(1.0, 0.82, 0.62), smoothstep(0.3, 0.8, k))
	moon.light_energy = lerp(1.1, 2.2, k)
	env.ambient_light_energy = lerp(0.6, 1.1, k)
	(env.sky.sky_material as ProceduralSkyMaterial).sky_top_color = Color(0.08, 0.1, 0.16).lerp(Color(0.45, 0.52, 0.6), k)
	(env.sky.sky_material as ProceduralSkyMaterial).sky_horizon_color = Color(0.25, 0.28, 0.34).lerp(Color(0.85, 0.7, 0.6), k)

func _view(name: String) -> void:
	var v: Array = VIEWS.get(name, VIEWS["corridor2"])
	cam.look_at_from_position(v[0], v[1], Vector3.UP if name != "top" else Vector3.FORWARD)
	if name == "top": cam.rotation = Vector3(-PI / 2, 0, 0)
	yaw = cam.rotation.y; pitch = cam.rotation.x

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		yaw -= e.relative.x * 0.003; pitch = clamp(pitch - e.relative.y * 0.003, -1.5, 1.5)
		cam.rotation = Vector3(pitch, yaw, 0)
	elif e is InputEventKey and e.pressed:
		match e.physical_keycode:
			KEY_G:
				var from := cam.global_position; var to := from - cam.global_basis.z * 60.0
				var hit := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(from, to))
				if hit: school.blast(hit.position, 1.5, 12.0)
			KEY_L: school.set_lights([0.0, 0.3, 1.0][(int(school.light_level * 10) + 1) % 3 if false else (0 if school.light_level > 0.9 else (2 if school.light_level > 0.2 else 1))])
			KEY_H:
				if school.hatch.is_open: school.hatch.close()
				else: school.hatch.open()
			KEY_N: _set_time(1.0 if time_k < 0.5 else 0.0)
			KEY_ESCAPE: Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		var keys := VIEWS.keys()
		if e.physical_keycode >= KEY_1 and e.physical_keycode <= KEY_9:
			_view(keys[(e.physical_keycode - KEY_1) % keys.size()])
	elif e is InputEventMouseButton and e.pressed:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED

func _process(dt: float) -> void:
	var v := Vector3.ZERO
	if Input.is_physical_key_pressed(KEY_W): v.z -= 1
	if Input.is_physical_key_pressed(KEY_S): v.z += 1
	if Input.is_physical_key_pressed(KEY_A): v.x -= 1
	if Input.is_physical_key_pressed(KEY_D): v.x += 1
	if Input.is_physical_key_pressed(KEY_Q): v.y -= 1
	if Input.is_physical_key_pressed(KEY_E): v.y += 1
	var sp := 12.0 if Input.is_physical_key_pressed(KEY_SHIFT) else 4.0
	cam.global_position += cam.global_basis * v * sp * dt
