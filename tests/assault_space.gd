extends "res://tests/integration.gd"
## Настоящие окна и проёмы школы. Без подмены запросов физики и камеры.
const Plan := preload("res://scripts/school/assault/plan.gd")
const Dormers := preload("res://scripts/school/assault/dormers.gd")
const Cues := preload("res://scripts/school/assault/cues.gd")
const Effects := preload("res://scripts/school/assault/effects.gd")

class Source extends Node3D:
	var alive := true
	func is_down() -> bool: return not alive

func _ready() -> void:
	await _start_world()
	story.rifle_item.hide()
	story._set_phase("school")
	var dormers := Dormers.new()
	add_child(dormers)
	dormers.build(school.props_mat)
	var cues := Cues.new()
	cues.setup(self)
	var fx := Effects.new()
	add_child(fx)
	fx.setup(cues)
	player.reset_to(Transform3D(Basis(), SchoolDefense.PLAYER_SPOT), 0.0, 0.0)
	await wait_frames(8)
	for key in Cues.RADIO:
		var stream := Sfx.get_stream("assault_" + key)
		check(stream != null and stream.get_length() > 0.4, "voice " + key)
	check(Plan.prefer(1, 0, Vector3(-6, 4, 9)) == "front" and Plan.prefer(1, 0, Vector3(4, 4, 9)) == "back", "player changes direction")
	check(Plan.prefer(2, 0, player.position) != Plan.prefer(2, 1, player.position), "second squad uses other side")
	for side in ["front", "back"]:
		var spawn := Plan.spawn_point(self, side)
		check(spawn.is_finite() and spawn.distance_to(player.position) >= 15.0, "concealed %s spawn %s" % [side, spawn])
		var route := NavigationServer3D.map_get_path(school.nav.map, spawn, Plan.DOOR, true)
		check(not route.is_empty() and route[-1].distance_to(Plan.DOOR) < 0.55, "path from " + side)
	check(not Plan.concealed(player.cam, Plan.DOOR), "no nearby spawn")
	player.reset_to(Transform3D(Basis(), Vector3(15.0, 0.67, 11.0)), 0.0, 0.0)
	await wait_frames(6)
	check(Plan.spawn_point(self, "front") == Vector3.INF, "lobby occupied")
	player.reset_to(Transform3D(Basis(), Vector3(-19.4, 4.4, -8.0)), PI, 0.0)
	await wait_frames(6)
	check(Plan.spawn_point(self, "back") == Vector3.INF, "back stairs occupied")
	player.reset_to(Transform3D(Basis(), SchoolDefense.PLAYER_SPOT), PI, 0.0)
	await wait_frames(6)
	for post: Vector3 in Dormers.POSTS:
		check(Plan.concealed(player.cam, post + Dormers.HIDE), "spawn behind window frame")
		var head := post + Vector3.UP * 1.48
		var start := Vector3(post.x, 5.9, 12.9)
		var space := get_world_3d().direct_space_state
		var query := PhysicsRayQueryParameters3D.create(start, head, 1)
		var glass := space.intersect_ray(query)
		check(not glass.is_empty() and glass.collider.has_method("shatter"), "window from 203 at " + str(post))
		if glass and glass.collider.has_method("shatter"): glass.collider.shatter()
		await wait_frames(3)
		check(fx.clear_path(start, head), "visible post " + str(post))
		check(not fx.clear_path(start, head + Dormers.HIDE), "solid reveal " + str(post))
	var actor := Source.new()
	add_child(actor)
	actor.position = Vector3(1.5, 4.35, 5.0)
	var point := Vector3(1.5, 5.5, 5.5)
	cues.yarik("test", "Проверка", 1.0)
	check(not cues.shout("pair", point), "radio cannot interrupt Yarik")
	var p: Vector3 = player.cam.global_position
	check(not fx.announce(actor, "flash", Vector3(-4, 5.5, 8)), "wall cancels effect")
	fx.smoke_left = 2.0
	fx.at = point - Vector3.UP * 0.75
	check(fx.blocked(p, point) and not fx.blocked(p, p + Vector3(0, 0, 2)), "smoke blocks only crossing sightlines")
	check(not fx.ready_for_effect(), "no stacking effects")
	fx.reset()
	check(fx.announce(actor, "flash", point), "flash warning, looking away")
	await wait_frames(115)
	check(cues.flash == 0.0 and fx.grace > 0.0, "looking away avoids flash")
	fx.reset()
	player.yaw = 0.0
	await wait_frames(5)
	check(fx.announce(actor, "flash", point), "flash warning, in view")
	await wait_frames(90)
	check(cues.flash == 0.0 and fx.marker.visible, "visible warning before flash")
	await wait_frames(25)
	check(cues.flash > 0.0 and cues.flash <= 0.42 and fx.grace > 0.9, "brief flash and protected recovery")
	await wait_frames(35)
	check(cues.flash == 0.0 and player.hp == player.MAX_HP and player.controls_enabled, "no damage or control lock")
	fx.reset()
	check(fx.announce(actor, "smoke", point), "smoke warning")
	actor.alive = false
	await wait_frames(125)
	check(fx.ready_for_effect() and not fx.marker.visible, "cancel if interrupted before release")
	actor.alive = true
	check(fx.announce(actor, "smoke", point), "second smoke warning")
	await wait_frames(120)
	check(fx.smoke_left > 3.0 and fx.cloud.visible and fx.blocked(p, point), "smoke visible with blocked line")
	await wait_frames(230)
	check(fx.ready_for_effect() and not fx.blocked(p, point), "smoke clears")
	cues.dismiss()
	print("[assault_space] failures=", failures)
	get_tree().quit(failures)
