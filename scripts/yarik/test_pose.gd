extends Node3D
## Тест потока «Ярик»: поза с пистолетом на плоской площадке. Скриншоты:
## godot --path . res://tests/yarik_pose.tscn -- --shots=/tmp/yp   (xvfb + lavapipe)

const YarikScript := preload("res://scripts/story/yarik.gd")
const Gun := preload("res://scripts/yarik/yarik_gun.gd")

var y: Node3D
var cam: Camera3D

func _ready() -> void:
	Ballistics.clear()
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR; env.background_color = Color(0.55, 0.6, 0.68)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color(0.8, 0.82, 0.9); env.ambient_light_energy = 0.7
	var we := WorldEnvironment.new(); we.environment = env; add_child(we)
	var sun := DirectionalLight3D.new(); sun.rotation = Vector3(-0.8, 0.6, 0); sun.shadow_enabled = true; add_child(sun)
	var floor := StaticBody3D.new(); floor.collision_layer = 1
	var cs := CollisionShape3D.new(); var bs := BoxShape3D.new(); bs.size = Vector3(60, 0.2, 60); cs.shape = bs; cs.position.y = -0.1; floor.add_child(cs)
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = Vector3(60, 0.2, 60); mi.mesh = bm; mi.position.y = -0.1
	var fm := StandardMaterial3D.new(); fm.albedo_color = Color(0.35, 0.37, 0.36); mi.material_override = fm; floor.add_child(mi); add_child(floor)
	y = YarikScript.new(); add_child(y)
	cam = Camera3D.new(); cam.fov = 45; add_child(cam)
	await get_tree().physics_frame
	Gun.attach(y)
	y.gun.set_physics_process(false)
	var dir := ""
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="): dir = a.substr(8)
	if dir == "": return
	DirAccess.make_dir_recursive_absolute(dir)
	await _snap(dir, "idle", 3, Vector3(1.6, 1.1, 2.4))
	y.arm_aim = 1.0; y.arm_elev = 0.0
	await _snap(dir, "aim_side", 4, Vector3(2.8, 1.0, 0.2))
	await _snap(dir, "aim_front", 4, Vector3(0.7, 0.9, 2.4))
	await _snap(dir, "aim_back34", 4, Vector3(-1.8, 1.2, -1.5))
	y.recoil = 1.0; y.gun._flash.visible = true; y.gun._flash_light.light_energy = 3.0; y.gun._flash_t = 5.0
	await _snap(dir, "recoil_side", 1, Vector3(2.6, 1.0, 0.8))
	y.gun._flash.visible = false
	y.recoil = 0.0; y.ext_speed = 5.5
	await _snap(dir, "run", 6, Vector3(2.8, 1.0, 1.4))
	y.ext_speed = 0.0; y.crouch = 0.85; y.arm_elev = 0.2
	await _snap(dir, "crouch_aim", 8, Vector3(2.4, 0.8, 1.6))
	# передача винтовки: левое крыло вперёд, винтовка в «кисти»
	y.crouch = 0.0; y.arm_aim = 0.0; y.recoil = 0.0
	var rifle := Node3D.new(); var r = load("res://scripts/weapons/rifle.gd").new(); rifle.add_child(r)
	r.set_process(false); r.set_physics_process(false)
	y.hand_l.add_child(rifle)
	rifle.transform = load("res://scripts/yarik/yarik_actions.gd").carry_transform()
	y.pose_l = Vector3(-(PI * 0.5 + 0.12), -0.25, -0.05); y.pose_l_k = 1.0
	await _snap(dir, "handover_rifle_side", 4, Vector3(-2.6, 1.0, 0.8))
	await _snap(dir, "handover_rifle_front", 4, Vector3(-0.9, 1.0, 2.4))
	get_tree().quit()

func _snap(dir: String, name: String, frames: int, cam_pos: Vector3) -> void:
	cam.global_position = cam_pos
	cam.look_at(Vector3(0, 0.62, 0.15), Vector3.UP)
	for i in frames: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [dir, name])
	print("[shot] ", name)
