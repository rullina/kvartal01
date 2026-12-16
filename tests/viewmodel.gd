extends Node3D
## Руки и оружие от первого лица: все модели грузятся, анимации на месте, muzzle есть.
## Для снимков: godot --rendering-driver vulkan -- --weapon=rifle --anim=idle --t=0.5 --shot=/tmp/a.png [--aim]
## (роли анимаций: idle, walk, run, draw, shot, reload; --t — секунда анимации)

const WEAPONS := {
	"rifle": "res://scripts/weapons/rifle.gd",
	"mg": "res://scripts/weapons/mg.gd",
	"rpg": "res://scripts/weapons/rpg.gd",
	"ak": "res://scripts/weapons/ak.gd",
	"pm": "res://scripts/weapons/pm.gd",
}
var failures := 0

func check(ok: bool, msg: String) -> void:
	if not ok:
		failures += 1
		print("[viewmodel] FAIL: ", msg)

func _ready() -> void:
	var weapon := ""; var role := "idle"; var t := 0.0; var shot := ""; var aim := false; var zoomv := 1.0; var hip := Vector3.INF; var aimp := Vector3.INF; var rot := Vector3.ZERO
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--weapon="): weapon = a.substr(9)
		elif a.begins_with("--anim="): role = a.substr(7)
		elif a.begins_with("--t="): t = float(a.substr(4))
		elif a.begins_with("--shot="): shot = a.substr(7)
		elif a == "--aim": aim = true
		elif a.begins_with("--zoom="): zoomv = float(a.substr(7))
		elif a.begins_with("--hip="): hip = _v3(a.substr(6))
		elif a.begins_with("--aimpos="): aimp = _v3(a.substr(9))
	_scene()
	if OS.get_cmdline_user_args().has("--flash"):
		(get_child(0) as WorldEnvironment).environment.background_color = Color(0.05, 0.05, 0.06)
		get_child(2).visible = false
	if shot != "":
		await _snap(weapon, role, t, shot, aim, hip, aimp, zoomv)
	else:
		await _check_all()
	print("[viewmodel] failures=", failures)
	get_tree().quit(failures)

func _scene() -> void:
	var env := WorldEnvironment.new(); env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_COLOR
	env.environment.background_color = Color(0.5, 0.6, 0.7)
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color(0.75, 0.78, 0.8)
	add_child(env)
	var sun := DirectionalLight3D.new(); sun.rotation = Vector3(-0.9, 0.6, 0); add_child(sun)
	var floor_ := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(80, 80)
	floor_.mesh = pm; add_child(floor_)

func _player() -> CharacterBody3D:
	var p: CharacterBody3D = preload("res://scripts/player.gd").new()
	add_child(p)
	return p

func _check_all() -> void:
	var p := _player()
	for id in WEAPONS:
		var w: Node3D = load(WEAPONS[id]).new()
		p.give_weapon(id, w)
		await get_tree().process_frame
		check(w.muzzle != null, "%s: muzzle" % id)
		if not w.has_method("vm_config"):
			print("[viewmodel] ", id, " пока без анимированных рук")
			continue
		if w.get("vm") == null:
			check(false, "%s: нет анимированных рук" % id)
			continue
		var vm: Node3D = w.vm
		for r in ["idle", "shot"]:
			check(vm.has_role(r), "%s: анимация %s" % [id, r])
		print("[viewmodel] ", id, " anims=", vm.roles.size())
		w.draw_t = 1.0
		w.trigger()
		w.hold()
		await get_tree().process_frame
		check(vm.role == "shot", "%s: выстрел запускает анимацию shot (сейчас %s)" % [id, vm.role])
		await get_tree().process_frame

func _v3(s: String) -> Vector3:
	var p := s.split(",")
	return Vector3(float(p[0]), float(p[1]), float(p[2]))

func _snap(id: String, role: String, t: float, path: String, aim: bool, hip: Vector3, aimp: Vector3, zoomv: float) -> void:
	var p := _player()
	var w: Node3D = load(WEAPONS[id]).new()
	p.give_weapon(id, w)
	if hip != Vector3.INF: w.hip_pos = hip
	if aimp != Vector3.INF: w.aim_pos = aimp
	p.zoom = zoomv if aim else 0.0
	p.set_physics_process(false)   # zoom держим как задан
	await get_tree().process_frame
	await get_tree().process_frame
	w.draw_t = 1.0
	var vm: Node3D = w.vm
	if vm and vm.has_role(role):
		vm.play(role); vm.lock = 99.0
		vm.ap.play(vm._anim(role), 0.0)   # целиком и без перехода: отрезок после seek не применяется
		if vm.roles[role] is Dictionary: t += float(vm.roles[role].get("from", 0.0))
		vm.ap.seek(t, true)
		vm.ap.pause()
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--marker="):
			var mk := MeshInstance3D.new(); var sph := SphereMesh.new(); sph.radius = 0.012; sph.height = 0.024
			mk.mesh = sph; mk.position = _v3(a.substr(9)); w.model.add_child(mk)
	if OS.get_cmdline_user_args().has("--flash"): w.flash_t = 0.5; w.flash_mesh.visible = true
	for i in 6: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(path)
	if vm and OS.get_cmdline_user_args().has("--bounds"):
		for mi in vm.find_children("*", "MeshInstance3D", true, false):
			var m := mi as MeshInstance3D
			var bb: AABB = w.model.global_transform.affine_inverse() * m.global_transform * m.get_aabb()
			print("[viewmodel] mesh ", m.get_parent().name, "/", m.name, " min=", bb.position, " max=", bb.end)
	if vm and OS.get_cmdline_user_args().has("--bones"):
		for i in vm.skel.get_bone_count():
			var bn: String = vm.skel.get_bone_name(i)
			if bn.begins_with("weapon") or bn.contains("missile") or bn.begins_with("body") or bn.begins_with("hand_") or bn.begins_with("head") or bn.contains("muzzle") or bn.begins_with("Rif") or bn.begins_with("Hand_"):
				print("[viewmodel] bone ", bn, " ", w.model.global_transform.affine_inverse() * vm.skel.global_transform * vm.skel.get_bone_global_pose(i).origin)
	print("[viewmodel] shot ", path)
