extends "res://tests/integration.gd"
## Поток «Ярик»: пистолет, ведущий по коридору 2 этажа, окна, действия кат-сцен.
## godot --headless --fixed-fps 60 --path . res://tests/yarik_school.tscn -- --nomouse [--shots=/tmp/ys]
const ActorScene := preload("res://scenes/actors/actor.tscn")
const Combat := preload("res://scripts/yarik/yarik_combat.gd")
const Leader := preload("res://scripts/yarik/yarik_leader.gd")
var C: Dictionary
var shots_dir := ""

func spawn_actor(kind: String, p: Vector3) -> Node:
	var a := ActorScene.instantiate()
	a.configure(kind)
	add_child(a)
	a.global_position = p
	return a

func snap(name: String) -> void:
	if shots_dir == "": return
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png("%s/%s.png" % [shots_dir, name])
	print("[shot] ", name)

func wait_until(cond: Callable, frames: int) -> bool:
	for i in frames:
		if cond.call(): return true
		await get_tree().physics_frame
	return cond.call()

func _ready():
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="): shots_dir = a.substr(8); DirAccess.make_dir_recursive_absolute(shots_dir)
	await _start_world()
	story.rifle_item.visible = false
	story._set_phase("play")
	hud.hide()
	C = Combat.setup(self)
	var gun = C.gun; var leader = C.leader; var A = C.actions
	var F2: float = school.F2
	check(yarik.gun == gun and yarik.hand != null, "gun attached to yarik hand")
	check(gun.muzzle != null and gun.model.get_child_count() > 0, "pistol model built")
	player.hp = 100000.0

	# ---------- 1. стрельба: цель в конце коридора ----------
	yarik.global_position = Vector3(-8.0, F2, 3.5); yarik.look_target = null
	player.reset_to(Transform3D(Basis(), Vector3(-9.5, F2 + 0.05, 3.5)), PI * 0.5, 0.0)
	var cop := spawn_actor("police", Vector3(2.0, F2, 3.5))
	await wait_frames(20)
	gun.accuracy = 1.0
	var ok := await wait_until(func(): return not cop.alive, 60 * 14)
	print("[gun] shots=%d hits=%d kills=%d" % [gun.shots, gun.hits, gun.kills])
	check(ok and gun.kills >= 1, "yarik kills police in corridor")
	check(gun.shots >= 3 and gun.shots <= 24, "shots in sane range (%d)" % gun.shots)
	await wait_frames(30)
	check(gun.is_reloading() or gun.ammo <= gun.MAG, "ammo spent")
	cop.queue_free()

	# ---------- 2. SWAT тоже умирает ----------
	var swat := spawn_actor("swat", Vector3(1.0, F2, 3.5))
	var okk := await wait_until(func(): return not swat.alive, 60 * 40)
	print("[gun] swat dead=%s hp=%.0f shots=%d" % [not swat.alive, swat.hp, gun.shots])
	check(okk, "yarik kills swat (hp 300) eventually")
	swat.queue_free()
	gun.enabled = false; gun.lower()
	await wait_frames(30)

	# ---------- 3. ведущий + окна ----------
	var outs := []
	for x in [-12.0, -6.0, -1.0]:
		var o: Node = spawn_actor("swat", Vector3(x, 0.2, -8.0))
		outs.append(o)
	player.reset_to(Transform3D(Basis(), Vector3(-19.4, F2 + 0.05, -1.5)), -PI * 0.5, 0.0)
	var route := Leader.corridor_path(school, 18.0)
	leader.set_path(route)
	var n_win: int = leader.find_windows(school)
	print("[leader] route len %.1f, stops %d" % [leader.length(), n_win])
	check(n_win >= 2, "windows found along corridor (%d)" % n_win)
	leader.window_chance = 1.0
	var win_hits := [0]
	leader.stopped_at_window.connect(func(_w): win_hits[0] += 1)
	var waited := [false]
	leader.waiting_for_player.connect(func(): waited[0] = true)
	gun.enabled = true; gun.needs_los = true
	leader.go()
	gun.enabled = true
	# игрок стоит: Ярик убегает вперёд и ждёт
	await wait_frames(60 * 6)
	check(waited[0], "yarik waits when the player stays behind")
	var lead0: float = leader.s - leader.player_s
	check(lead0 <= leader.LEAD_MAX + 2.5 and lead0 > 2.0, "lead distance bounded while player idle (%.1f)" % lead0)
	await snap("leader_wait")
	# игрок идёт по маршруту шагом 4.5 м/с; Ярик впереди
	var ps := 0.0
	var behind := 0
	for i in 60 * 50:
		if leader.state == "done": break
		if ps + 4.5 / 60.0 < leader.s - 2.0 or leader.state == "done": ps = min(ps + 4.5 / 60.0, leader.length())
		var pp: Vector3 = leader.sample(ps)
		player.global_position = Vector3(pp.x, pp.y + 0.05, pp.z)
		player.velocity = Vector3.ZERO
		await get_tree().physics_frame
		if leader.s < leader.player_s - 0.2: behind += 1
		if i % 90 == 0 and leader.state == "window":
			var st: Dictionary = leader.stops[leader._cur_stop]
			print("[dbg] i=%d yarik=%s stop=%s left=%.2f phase=%s target=%s ammo=%d reload=%s" % [i, yarik.global_position, st.pos, leader._window_left, st.phase, gun.target, gun.ammo, gun.is_reloading()])
		if i == 60 * 12 and shots_dir != "": await snap("leader_run")
		if gun.target != null and i % 120 == 0 and shots_dir != "": await snap("window_fire_%d" % i)
	print("[leader] state=%s s=%.1f player_s=%.1f windows=%d gun shots=%d hits=%d" % [leader.state, leader.s, leader.player_s, win_hits[0], gun.shots, gun.hits])
	check(leader.state == "done", "leader reached the end of the corridor")
	check(behind < 30, "yarik stayed ahead of the player (behind frames %d)" % behind)
	check(win_hits[0] >= 1, "yarik stopped at a window (%d)" % win_hits[0])
	var broken := 0
	for w in school.windows:
		if w.glass.broken and w.floor_y > 4.0 and w.pos.z < 3.0: broken += 1
	check(broken >= 1, "window glass shot out (%d)" % broken)
	var dead := 0
	for o in outs:
		if not o.alive: dead += 1
	var hp_left := 0.0
	for o in outs: hp_left += max(o.hp, 0.0)
	print("[leader] swat outside dead=%d/3, total hp left %.0f of 900" % [dead, hp_left])
	check(hp_left < 900.0, "bullets from the window hit the outside targets")
	check(gun.shots >= 4, "shots fired from windows")

	# ---------- 4. действия: люк, укрытие, парта ----------
	story.rifle_item.visible = false
	var hatch: SchoolHatch = school.hatch
	player.reset_to(Transform3D(Basis(), hatch.top_point() + Vector3(0.0, 0.3, -1.5)), PI, 0.0)
	yarik.global_position = hatch.top_point() + Vector3(-1.5, 0.0, -3.0)
	await wait_frames(30)
	A.open_hatch(hatch)
	check(await wait_until(func(): return A.busy == "", 60 * 8) and hatch.is_open, "open_hatch opens the lid")
	var lid = load("res://scripts/yarik/yarik_lid.gd").install(hatch)
	A.cover_behind_hatch(hatch, hatch.lid_pivot.global_position + Vector3(10, 3, 0), 2.5)
	await wait_frames(60 * 2)
	check(yarik.crouch > 0.5, "yarik crouches behind the lid (%.2f)" % yarik.crouch)
	# очередь по крышке с востока
	var lp: Vector3 = hatch.lid_pivot.global_position
	for i in 6:
		Ballistics.fire(lp + Vector3(8, 0.8 + i * 0.12, 0.0), Vector3(-200, 0, 0), 0.0, 0.0, 20.0, "heli", true)
		await wait_frames(3)
	await wait_frames(30)
	print("[lid] hits=%d" % lid.hits)
	check(lid.hits >= 1, "lid takes helicopter bullets")
	await snap("cover_hatch")
	await wait_until(func(): return A.busy == "", 60 * 6)
	A.descend_hatch(hatch)
	check(await wait_until(func(): return A.busy == "", 60 * 8), "descend finished")
	check(abs(yarik.global_position.y - F2) < 0.4, "yarik landed on 2nd floor (y=%.2f)" % yarik.global_position.y)

	# передача оружия
	var granted := [false]
	var prop := Node3D.new(); add_child(prop)
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = Vector3(0.08, 0.1, 0.8); mi.mesh = bm; prop.add_child(mi)
	player.reset_to(Transform3D(Basis(), Vector3(-10.0, F2 + 0.05, 3.5)), -PI * 0.5, 0.0)
	yarik.global_position = Vector3(-4.0, F2, 3.5)
	A.hand_over(prop, "rifle", func(): granted[0] = true)
	await wait_frames(60 * 2)
	await snap("hand_over")
	check(await wait_until(func(): return granted[0], 60 * 10), "hand_over grants the item")
	check(not prop.visible, "prop vanished after handover")
	await wait_until(func(): return A.busy == "", 60 * 3)

	# парта
	var desk: RigidBody3D = null
	for n in get_tree().get_nodes_in_group("school_furniture"):
		if n is RigidBody3D and n.mass > 8.0 and n.global_position.y > 4.0 and n.global_position.z < 12.0 and n.global_position.z > 5.5:
			desk = n; break
	check(desk != null, "found a desk upstairs")
	if desk:
		var start := desk.global_position
		var dir := Vector3(0, 0, -1)
		yarik.global_position = start + Vector3(0, 0, 1.6)
		A.push_desk(desk, dir, 1.0)
		check(await wait_until(func(): return A.busy == "", 60 * 12), "push_desk finished")
		var moved := (desk.global_position - start).dot(dir)
		print("[desk] moved %.2f" % moved)
		check(moved > 0.6, "desk pushed %.2f m" % moved)
		await snap("push_desk")
	print("[yarik] failures=", failures)
	get_tree().quit(failures)
