extends Node3D
## Тест боевых анимаций NPC (поток «Анимации»): смерти от пуль с разных сторон, реакции на попадания,
## стрельба стоя / из приседа / с колена, перебежка и бег в панике.
## godot --path . res://scenes/actors/test_anims.tscn -- --mode=death|fire|hit|run --shots=/tmp/anims [--n=8 --dt=0.25]
## Рекомендуется запускать с --fixed-fps 30, чтобы время игры не зависело от скорости программного рендера.

const ACTOR := preload("res://scenes/actors/actor.tscn")
var mode := "death"
var shots := ""
var n := 8
var step := 0.25
var cam: Camera3D
var actors: Array = []
var target: Node3D
var log_lines: PackedStringArray = []

func _ready() -> void:
	Ballistics.clear()
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--mode="): mode = a.substr(7)
		elif a.begins_with("--shots="): shots = a.substr(8)
		elif a.begins_with("--n="): n = int(a.substr(4))
		elif a.begins_with("--dt="): step = float(a.substr(5))
	_env()
	_floor()
	cam = Camera3D.new(); cam.fov = 40; add_child(cam)
	await get_tree().physics_frame
	await get_tree().physics_frame
	call("_run_" + mode)

func _env() -> void:
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.45, 0.5, 0.58)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.7, 0.72, 0.78)
	env.ambient_light_energy = 0.7
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sun := DirectionalLight3D.new(); sun.rotation_degrees = Vector3(-50, -30, 0); sun.light_energy = 1.5
	sun.shadow_enabled = true; add_child(sun)

func _floor() -> void:
	var b := StaticBody3D.new()
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = Vector3(80, 1, 80); mi.mesh = bm
	var m := StandardMaterial3D.new(); m.albedo_color = Color(0.36, 0.38, 0.33); m.roughness = 0.95; mi.material_override = m
	b.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(80, 1, 80); cs.shape = sh; b.add_child(cs)
	add_child(b); b.position = Vector3(0, -0.5, 0)

func _spawn(kind: String, model: String, pos: Vector3, face: float) -> Node:
	var a: Node = ACTOR.instantiate()
	a.configure(kind, model)
	add_child(a)
	a.global_position = pos
	a.rotation.y = face
	a.yaw = face
	actors.append(a)
	return a

func _look(from: Vector3, at: Vector3) -> void:
	cam.global_position = from
	cam.look_at(at)

func _shoot(a: Node, dir: Vector3, dmg := 100.0, zone_bone := "Spine2") -> void:
	var hb: PhysicalBone3D = null
	for h in a.hitboxes:
		if h.bone_name == "Bip01 " + zone_bone: hb = h
	if hb == null: hb = a.hitboxes[2]
	var info := {"velocity": dir.normalized() * 80.0, "position": hb.global_position, "normal": -dir.normalized(), "damage": dmg}
	a.on_bullet(hb, info)

func _snap(i: int) -> void:
	await RenderingServer.frame_post_draw
	if shots != "":
		DirAccess.make_dir_recursive_absolute(shots)
		get_viewport().get_texture().get_image().save_png("%s/f%02d.png" % [shots, i])

func _wait(t: float) -> void:
	await get_tree().create_timer(t, false).timeout

# --- смерти: 4 человека, пули спереди / сзади / слева / справа
func _run_death() -> void:
	var models := ["Male_Adult_03", "Female_Adult_02", "Male_Adult_08", "Police_Male_01"]
	var kinds := ["civilian", "civilian", "civilian", "police"]
	var dirs := [Vector3(0, 0, 1), Vector3(0, 0, -1), Vector3(1, 0, 0), Vector3(-1, 0, 0.3)]
	for i in 4:
		_spawn(kinds[i], models[i], Vector3(-4.5 + i * 3.0, 0, 0), PI)   # лицом к камере (+Z)
	_look(Vector3(0, 1.7, 7.2), Vector3(0, 0.45, 0))
	await _wait(0.6)
	await _snap(0)
	for i in 4:
		_shoot(actors[i], dirs[i])
	for k in range(1, n):
		await _wait(step)
		await _snap(k)
		if OS.get_cmdline_user_args().has("--dbg"):
			var a0: Node = actors[0]
			var pb: int = a0.skel.find_bone("Bip01 Pelvis"); var hb: int = a0.skel.find_bone("Bip01 Head")
			print("[dbg] t=%.2f state=%s pelvis_y=%.2f head_y=%.2f bip=%s anim=%s pos=%.2f" % [k * step, a0.state, (a0.skel.global_transform * a0.skel.get_bone_global_pose(pb).origin).y, (a0.skel.global_transform * a0.skel.get_bone_global_pose(hb).origin).y, a0.skel.get_bone_pose_position(0), a0.anim.current_animation, a0.anim.current_animation_position])
	await _wait(2.0)
	await _snap(n)
	for a in actors:
		print("[death] ", a.variant, " state=", a.state, " alive=", a.alive, " anim=", a.death_anim)
	get_tree().quit()

# --- реакции на попадания (несмертельные)
func _run_hit() -> void:
	var zones := ["Spine2", "Head", "L UpperArm", "R Calf"]
	for i in 4:
		_spawn("civilian", ["Male_Adult_01", "Male_Adult_04", "Female_Adult_01", "Male_Adult_10"][i], Vector3(-4.5 + i * 3.0, 0, 0), PI)
		actors[i].hp = 500.0
	_look(Vector3(0, 1.8, 8.0), Vector3(0, 1.0, 0))
	await _wait(0.5)
	await _snap(0)
	for i in 4:
		_shoot(actors[i], Vector3(0, 0, -1), 10.0, zones[i])
	for k in range(1, n):
		await _wait(0.12)
		await _snap(k)
	get_tree().quit()

# --- стрельба: стоя / присед / колено, цель впереди
func _run_fire() -> void:
	target = Node3D.new(); target.name = "T"; add_child(target); target.position = Vector3(0, 1.3, -14)
	var cfg := [["Police_Male_01", false, false], ["Police_Male_03", true, false], ["Security_Male_01", true, true], ["Police_Male_02", false, false]]
	for i in 4:
		var kind := "swat" if i == 3 else "police"
		var a: Node = _spawn(kind, cfg[i][0], Vector3(-4.5 + i * 3.0, 0, 0), 0.0)
		a.crouch_wanted = cfg[i][1]
		a.kneel_pref = cfg[i][2]
		a.aim_at(target, true)
	_look(Vector3(-9.5, 1.5, -6.0), Vector3(-1.5, 0.85, 0.0))
	await _wait(1.0)
	await _snap(0)
	for a in actors: a.shoot_at(target)
	for k in range(1, n):
		await _wait(step)
		for a in actors:
			if a.burst_left == 0 and k % 3 == 0: a.shoot_at(target)
		await _snap(k)
	get_tree().quit()

# --- перебежка (полиция) и бег в панике (мирные)
func _run_run() -> void:
	for i in 3:
		var a: Node = _spawn("police", "Police_Male_01", Vector3(-9, 0, -4.0 + i * 1.6), -PI / 2)
		a.take_cover(Vector3(9, 0, -4.0 + i * 1.6))
	for i in 3:
		var c: Node = _spawn("civilian", ["Male_Adult_03", "Female_Adult_04", "Male_Adult_09"][i], Vector3(-9, 0, 1.5 + i * 1.8), -PI / 2)
		c.panic(Vector3(-30, 0, 1.5 + i * 1.8))
	_look(Vector3(0, 1.8, 12.0), Vector3(0, 0.9, 1.5))
	for k in n:
		await _wait(step)
		await _snap(k)
	get_tree().quit()
