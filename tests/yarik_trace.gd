extends Node
## Золотая трасса Ярика для сверки с C# (unity/Kvartal.Story.Tests, YarikGoldenTests).
## Берёт настоящую школу и настоящий код yarik_leader.gd / yarik_actions.gd / hatch.gd. Ярик, игрок,
## пистолет, стёкла и цели в окнах заменены заглушками, пол — плита на высоте 2 этажа.
## godot --headless --fixed-fps 60 --path . res://tests/yarik_trace.tscn -- --out=tests/golden
const Leader := preload("res://scripts/yarik/yarik_leader.gd")
const Actions := preload("res://scripts/yarik/yarik_actions.gd")
const MAX_STEPS := 60 * 70
const REC_EVERY := 6

const YARIK_SRC := """extends Node3D
var ext_speed := 0.0
var crouch := 0.0
var target_yaw := 0.0
var yaw_lock := false
var look_target = null
var flying := false
var gun = null
var says: Array = []
var step := 0
func say(_v, text, _s): says.append([step, text])
"""
const GUN_SRC := """extends Node3D
var target = null
var target_groups: Array = []
var needs_los := true
var pause_scale := 1.0
var body_turn := true
func lower(): pass
"""
const GLASS_SRC := """extends Node3D
var broken := false
var shatter_step := -1
var step_ref = null
func shatter(_impulse): broken = true; shatter_step = step_ref.step
"""
const THREAT_SRC := """extends Node3D
var alive := true
"""
const PLAYER_SRC := """extends Node3D
var leader
var route_ref
var script_kind := "walk"      # walk | idle_far
var n := 0
var ps := 0.0
func _physics_process(_dt):
	n += 1
	if script_kind == "idle_far":
		return
	if n / 60.0 < 6.0:
		return
	if ps + 4.5 / 60.0 < leader.s - 2.0 or leader.state == "done":
		ps = min(ps + 4.5 / 60.0, leader.length())
	var pp: Vector3 = leader.sample(ps)
	global_position = Vector3(pp.x, pp.y + 0.05, pp.z)
"""
const REC_SRC := """extends Node
var leader
var yarik
var rows: Array = []
var events: Array = []
var n := 0
var last_state := ""
func _physics_process(_dt):
	n += 1
	yarik.step = n
	if leader.state != last_state:
		events.append(["state", n, leader.state])
		last_state = leader.state
	if n % REC_EVERY == 0 or leader.state == "done":
		var p: Vector3 = yarik.global_position
		rows.append([n, leader.state, leader.s, leader.player_s, p.x, p.y, p.z, yarik.ext_speed, yarik.crouch, yarik.target_yaw, leader.lateral])
"""

var out_dir := "tests/golden"
var failures := 0

func _stub(src: String) -> GDScript:
	var s := GDScript.new()
	s.source_code = src
	s.reload()
	return s

func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]

func _xf(t: Transform3D) -> Array:
	return [t.origin.x, t.origin.y, t.origin.z, t.basis.x.x, t.basis.x.y, t.basis.x.z,
		t.basis.y.x, t.basis.y.y, t.basis.y.z, t.basis.z.x, t.basis.z.y, t.basis.z.z]

func _save(name: String, data: Variant) -> void:
	DirAccess.make_dir_recursive_absolute(out_dir)
	var f := FileAccess.open(out_dir.path_join(name), FileAccess.WRITE)
	if f == null:
		failures += 1; printerr("[yarik_trace] cannot write ", name); return
	f.store_string(JSON.stringify(data, "", true, true))
	f.close()
	print("[yarik_trace] wrote ", name)

func _ready() -> void:
	_run()

func _run() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--out="): out_dir = a.substr(6)
	seed(1105)
	var school: Node3D = (load("res://scenes/school/school_interior.tscn") as PackedScene).instantiate()
	add_child(school)
	await get_tree().process_frame
	await get_tree().physics_frame
	await get_tree().physics_frame
	var hatch = school.hatch
	var F2: float = school.F2
	var hb: Vector3 = school.global_transform * (school.get_node("HatchBottom") as Node3D).position
	var golden := {"f2": F2, "hatch_bottom": _v(hb)}

	# ---- 1. carry_transform и точки люка
	golden["carry_default"] = _xf(Actions.carry_transform())
	golden["carry_grip"] = _xf(Actions.carry_transform(Vector3(0.1, -0.05, -0.4)))
	var plain: Node = Actions.new()
	golden["hatch"] = {"center": _v(hatch.center), "top_point": _v(hatch.top_point()),
		"lid_pivot": _v(hatch.lid_pivot.global_position), "lid_cover": _v(plain.lid_cover_point(hatch)),
		"descend": hatch.descend_path().size(), "path": [],
		"roof": []}
	for p in hatch.descend_path(): golden.hatch.path.append(_v(p))
	for xz in [Vector2(-23, -4.5), Vector2(-20, -3), Vector2(-26, -8), Vector2(-30, 0), Vector2(-18.95, -2.75), Vector2(-17.5, -1.65)]:
		var h: float = hatch.roof_height(xz.x, xz.y)
		golden.hatch.roof.append([xz.x, xz.y, h if h > -1e30 else null])   # вне крыши −INF: в JSON null
	plain.free()

	# ---- 2. маршрут, окна
	var ws: Array = []
	for w in school.windows:
		ws.append({"pos": _v(w.pos), "out": _v(w.out), "size": [w.size.x, w.size.y], "floor_y": w.floor_y})
	golden["windows"] = ws
	golden["routes"] = []
	for to_x in [18.0, 19.0, -20.0, 8.0]:
		var l: Node = Leader.new()
		var route := Leader.corridor_path(school, to_x)
		l.set_path(route)
		var stops: int = l.find_windows(school)
		var rec := {"to_x": to_x, "points": [], "length": l.length(), "samples": [], "tangents": [], "stops": []}
		for p in route: rec.points.append(_v(p))
		var d := 0.0
		while d <= l.length() + 1.0:
			rec.samples.append([d, _v(l.sample(d))])
			rec.tangents.append([d, _v(l.tangent(d))])
			d += 1.7
		for st in l.stops:
			rec.stops.append({"s": st.s, "pos": _v(st.pos), "out": _v(st.out), "size": [st.size.x, st.size.y]})
		golden.routes.append(rec)
		l.free()
		print("[yarik_trace] route to_x=%.1f points=%d length=%.2f stops=%d" % [to_x, route.size(), rec.length, stops])

	# ---- 3. симуляция ведущего
	var wins_data: Array = []
	for w in school.windows:
		wins_data.append({"pos": w.pos, "out": w.out, "size": w.size, "floor_y": w.floor_y})
	school.free()      # школа в дереве тормозит шаги (огонь, мебель); ведущему нужны только данные окон
	await get_tree().physics_frame
	golden["sims"] = []
	for variant in ["windows", "duck"]:
		golden.sims.append(await _simulate(variant, F2, hb, wins_data))
	_save("yarik_golden.json", golden)
	print("[yarik_trace] failures=", failures)
	get_tree().quit(failures)

func _simulate(variant: String, f2: float, hb: Vector3, wins_data: Array) -> Dictionary:
	var holder := Node3D.new()
	get_tree().root.add_child(holder)
	var floor_body := StaticBody3D.new()
	floor_body.collision_layer = 1
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new(); sh.size = Vector3(200, 1, 200)
	cs.shape = sh
	floor_body.add_child(cs)
	floor_body.position = Vector3(0, f2 - 0.5, 0)
	holder.add_child(floor_body)
	var yarik: Node3D = _stub(YARIK_SRC).new()
	holder.add_child(yarik)
	var gun: Node = _stub(GUN_SRC).new()
	yarik.gun = gun
	holder.add_child(gun)
	var glass_script := _stub(GLASS_SRC)
	# окна для find_windows: те же данные, стёкла-заглушки
	var win_node := Node3D.new()
	var wins: Array = []
	var glasses: Array = []
	var i := 0
	for w in wins_data:
		var g: Node3D = glass_script.new()
		g.step_ref = yarik
		holder.add_child(g)
		glasses.append(g)
		wins.append({"pos": w.pos, "out": w.out, "size": w.size, "glass": g, "floor_y": w.floor_y})
		i += 1
	win_node.set_script(_stub("extends Node3D\nvar windows: Array = []\n"))
	win_node.windows = wins
	holder.add_child(win_node)
	var threats: Array = []
	if variant == "windows":
		var threat_script := _stub(THREAT_SRC)
		for x in [-12.0, -6.0, -1.0]:
			var t: Node3D = threat_script.new()
			holder.add_child(t)
			t.global_position = Vector3(x, 0.2, -8.0)
			t.add_to_group("swat")
			threats.append(t)
	var player: Node3D = _stub(PLAYER_SRC).new()
	holder.add_child(player)           # порядок _physics_process по дереву: Ярик с ведущим, затем игрок, затем запись (так же в C#)
	var route := _route(f2, hb, 18.0)
	var leader: Node = Leader.attach(yarik, player, route)
	player.leader = leader
	yarik.global_position = route[0]
	player.global_position = route[0] + Vector3(0, 0.05, 0)
	leader.window_chance = 1.0 if variant == "windows" else 0.0
	leader.window_time = Vector2(3.0, 3.0)
	var n_win: int = leader.find_windows(win_node)
	var rec: Node = _stub(REC_SRC.replace("REC_EVERY", str(REC_EVERY))).new()
	rec.leader = leader; rec.yarik = yarik
	holder.add_child(rec)
	var ev: Array = rec.events
	leader.waiting_for_player.connect(func(): ev.append(["waiting", rec.n]))
	leader.stopped_at_window.connect(func(st): ev.append(["window", rec.n, leader.stops.find(st)]))
	leader.waypoint.connect(func(k): ev.append(["waypoint", rec.n, k]))
	leader.finished.connect(func(): ev.append(["finished", rec.n]))
	if variant == "duck":
		player.script_kind = "walk"
	leader.go()
	var steps := 0
	while leader.state != "done" and steps < MAX_STEPS:
		await get_tree().physics_frame
		steps += 1
		if variant == "duck" and steps == 900:
			leader.duck(1.2)
			ev.append(["duck", rec.n])
	var shattered: Array = []
	for k in glasses.size():
		if glasses[k].broken: shattered.append([k, glasses[k].shatter_step])
	var result := {"variant": variant, "stops": n_win, "steps": steps, "state": leader.state, "events": ev, "rows": rec.rows,
		"says": yarik.says.map(func(s): return s[0]), "say_texts_ok": yarik.says.all(func(s): return s[1] in Leader.CALLS),
		"shattered": shattered, "final": _v(yarik.global_position)}
	holder.queue_free()
	await get_tree().process_frame
	return result

func _route(f2: float, hb: Vector3, to_x: float) -> Array[Vector3]:
	var out: Array[Vector3] = []
	out.append(Vector3(hb.x, f2, hb.z))
	out.append(Vector3(hb.x, f2, 2.0))
	out.append(Vector3(hb.x + 0.6, f2, 3.5))
	var step := 4.0 if to_x > hb.x else -4.0
	var x := hb.x + 0.6
	while abs(to_x - x) > 4.0:
		x += step
		out.append(Vector3(x, f2, 3.5))
	out.append(Vector3(to_x, f2, 3.5))
	return out
