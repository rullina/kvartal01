extends SceneTree
## U-32: золотая сверка ИИ полиции и толпы. Берёт настоящие scripts/actors/police_ai.gd и crowd.gd,
## подменяет в их копиях только источник случайных чисел (xrng.gd), создание бойцов (заглушка stub_actor.gd),
## луч видимости, таймеры и звук. Логика, порядок обращений к генератору и числа остаются из оригинала.
## Сценарии идут вручную по кадрам 1/60 с (движок не тикает), результат пишется в JSON.
##
##   godot --headless --path . -s res://tools/unity-ai/godot/export_trace.gd -- --out=/абсолютный/путь/ai_trace.json
##
## Ту же трассу воспроизводит Tests~/AI (C#, золотая сверка) с теми же сценариями и тем же генератором.

const Rng := preload("res://tools/unity-ai/godot/xrng.gd")
const STUB := "res://tools/unity-ai/godot/stub_actor.tscn"
const DT := 1.0 / 60.0

func _arg(name: String, def: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--" + name + "="): return a.substr(name.length() + 3)
	return def

func _r(v: float) -> float:
	return snappedf(v, 0.001)

func _patched(path: String, edits: Array, extra: String) -> GDScript:
	var src := FileAccess.get_file_as_string(path)
	var lines := src.split("\n")
	# вторая строка файла — после "extends Node3D": вставить ссылку на генератор
	var head := lines[0] + "\nconst Rng := preload(\"res://tools/unity-ai/godot/xrng.gd\")\n"
	var body := "\n".join(lines.slice(1))
	body = body.replace("randf_range(", "Rng.rr(").replace("randf()", "Rng.f()")
	for e in edits:
		if not body.contains(e[0]):
			push_error("нет фрагмента для замены: " + e[0]); quit(2); return null
		body = body.replace(e[0], e[1])
	var s := GDScript.new()
	s.source_code = head + body + "\n" + extra
	var err := s.reload()
	if err != OK:
		push_error("не скомпилировалась копия " + path + ": " + str(err)); quit(2); return null
	return s

func _police_script() -> GDScript:
	return _patched("res://scripts/actors/police_ai.gd", [
		["ActorPool.take(get_tree(), kind, self)", "_take_stub(kind)"],
		["func _clear_shot(a: Node, tgt: Node3D) -> bool:", "func _clear_shot_real(a: Node, tgt: Node3D) -> bool:"],
	], """
var los_clear := true
func _clear_shot(_a: Node, _tgt: Node3D) -> bool:
	return los_clear
func _take_stub(kind: String) -> Node3D:
	var a: Node3D = (load("%s") as PackedScene).instantiate()
	a.kind = kind
	add_child(a)
	return a
""" % STUB)

func _crowd_script() -> GDScript:
	return _patched("res://scripts/actors/crowd.gd", [
		["const ActorScene := preload(\"res://scenes/actors/actor.tscn\")", "const ActorScene := preload(\"%s\")" % STUB],
		["get_tree().create_timer(delay, false).timeout.connect(func():", "_tmr(delay, func():"],
		["Sfx.play(\"panic\", -60.0, true)", "AudioStreamPlayer.new()"],
		["a.queue_free()", "a.free()"],
		["func _physics_process(dt: float) -> void:\n", "func _physics_process(dt: float) -> void:\n\t_tick_timers(dt)\n"],
	], """
var _timers: Array = []
func _tmr(delay: float, cb: Callable) -> void:
	_timers.append([delay, cb])
func _tick_timers(dt: float) -> void:
	for t in _timers: t[0] -= dt
	for t in _timers.duplicate():
		if t[0] <= 0.0:
			_timers.erase(t)
			t[1].call()
""")

func _node(name: String, pos: Vector3, parent: Node = null) -> Node3D:
	var n := Node3D.new(); n.name = name
	(parent if parent else root).add_child(n)
	n.global_position = pos
	return n

func _clear_world() -> void:
	for c in root.get_children():
		if c.name.begins_with("T_"):
			c.free()

func _units(actors: Array) -> Array:
	var out := []
	for a in actors:
		if not is_instance_valid(a): out.append(null); continue
		out.append({"x": _r(a.global_position.x), "z": _r(a.global_position.z), "goal": a.has_goal, "crouch": a.crouch_wanted,
			"hold": a.aim_hold, "aim": a.aim_node != null, "shots": a.shots})
	return out

func _scenario_police_cover() -> Dictionary:
	_clear_world()
	Rng.seed_with(20260101)
	var player := _node("T_Player", Vector3.ZERO); player.add_to_group("player")
	var covers := []
	for p in [Vector3(6, 0, 4), Vector3(-7, 0, 6), Vector3(10, 0, -5), Vector3(-3, 0, 12), Vector3(14, 0, 9)]:
		var c := _node("T_Cover%d" % covers.size(), p); c.add_to_group("cover"); covers.append(c)
	covers[1].set_meta("cover_radius", 1.2)
	var ai = _police_script().new(); ai.name = "T_Police"; root.add_child(ai); ai.set_physics_process(false)
	ai.setup()
	var actors: Array = ai.deploy("police", [Vector3(-30, 0, -20), Vector3(-28, 0, -18)], [Vector3(10, 0, 10)])
	actors += ai.deploy("swat", [Vector3(30, 0, 25)], [])
	var frames := []
	for f in range(1, 2401):
		if f == 700: covers[1].remove_from_group("cover")
		if f == 1000: actors[0].state = "down"
		if f == 1060: actors[0].state = "rising"
		if f == 1100: actors[0].state = "idle"; actors[0].got_up.emit(actors[0])
		if f == 1500: ai.los_clear = false
		if f == 1800: ai.los_clear = true
		if f == 2000: actors[2].alive = false
		ai._physics_process(DT)
		for a in actors: if is_instance_valid(a): a.step(DT)
		if f % 20 == 0:
			var rec := {"f": f, "units": _units(actors), "n_units": ai.units.size()}
			var st := []
			for u in ai.units: st.append(u.state)
			rec["states"] = st
			frames.append(rec)
	var res := {"seed": 20260101, "frames": frames}
	ai.free()
	return res

func _scenario_police_wave() -> Dictionary:
	_clear_world()
	Rng.seed_with(777)
	var player := _node("T_Player", Vector3(0, 0, 0)); player.add_to_group("player")
	var map := _node("T_Map", Vector3.ZERO)
	_node("PoliceEntry", Vector3(40, 0, -30), map)
	_node("SwatEntry", Vector3(-40, 0, 30), map)
	for i in 4:
		_node("PoliceStop%d" % (i + 1), Vector3(12 + i * 3, 0, -8 + i * 4), map)
		_node("SwatStop%d" % (i + 1), Vector3(-12 - i * 3, 0, 8 - i * 4), map)
	for i in 6:
		var c := _node("T_Cover%d" % i, Vector3(-15 + i * 6, 0, -10 + (i % 3) * 8)); c.add_to_group("cover")
	var ai = _police_script().new(); ai.name = "T_Police"; root.add_child(ai); ai.set_physics_process(false)
	ai.setup(map)
	var frames := []
	var all: Array = []
	for f in range(1, 1201):
		if f == 1: all += ai.start_wave(1)
		if f == 601: all += ai.start_wave(2)
		ai._physics_process(DT)
		for a in all: if is_instance_valid(a): a.step(DT)
		if f % 60 == 0 or f == 1:
			var cov := 0
			for u in ai.units: if u.state == "cover": cov += 1
			frames.append({"f": f, "units": _units(all), "in_cover": cov})
	var res := {"seed": 777, "frames": frames}
	ai.free()
	return res

func _scenario_crowd() -> Dictionary:
	_clear_world()
	Rng.seed_with(4242)
	var map := _node("T_Map", Vector3.ZERO)
	_node("CrowdCenter", Vector3(100, 0, 100), map)
	_node("Breach", Vector3(100, 0, 130), map)
	_node("BackDoor", Vector3(80, 0, 95), map)
	var crowd = _crowd_script().new(); crowd.name = "T_Crowd"; root.add_child(crowd); crowd.set_physics_process(false)
	var escaped := [0]
	crowd.escaped.connect(func(_a): escaped[0] += 1)
	var panics := [0]
	crowd.panic_started.connect(func(): panics[0] += 1)
	crowd.setup(map, 24, 12)
	var first: Array = crowd.people.duplicate()
	var frames := []
	for f in range(1, 3001):
		if f == 30: crowd.start_panic(Vector3(95, 0, 70))
		if f == 400: crowd.open_breach()
		if f == 250: first[3].alive = false
		if f == 200: first[5].state = "down"
		crowd._physics_process(DT)
		for a in crowd.people.duplicate(): a.step(DT)
		if f % 60 == 0 or f == 1:
			var sx := 0.0; var sz := 0.0; var fl := 0
			for a in crowd.people:
				sx += a.global_position.x; sz += a.global_position.z
				if a.fleeing: fl += 1
			var head := []
			for i in 3:
				if is_instance_valid(first[i]): head.append({"x": _r(first[i].global_position.x), "z": _r(first[i].global_position.z)})
				else: head.append(null)
			frames.append({"f": f, "people": crowd.people.size(), "fleeing": fl, "panicking": crowd.panicking, "runners_left": crowd.runners_left,
				"escaped": escaped[0], "panics": panics[0], "bed_db": _r(crowd.bed_db), "sum_x": _r(sx), "sum_z": _r(sz), "head": head})
	var res := {"seed": 4242, "frames": frames}
	crowd.free()
	return res

var _ran := false

## Корень сцены входит в дерево только к первому кадру, поэтому работаем здесь, а не в _init.
func _process(_delta: float) -> bool:
	if _ran: return true
	_ran = true
	_run()
	return true

func _run() -> void:
	var out := _arg("out", "")
	if out == "":
		push_error("нужен --out=<файл.json>"); quit(2); return
	var data := {
		"police_cover": _scenario_police_cover(),
		"police_wave": _scenario_police_wave(),
		"crowd": _scenario_crowd(),
	}
	var f := FileAccess.open(out, FileAccess.WRITE)
	if f == null:
		push_error("не открыть для записи: " + out); quit(2); return
	f.store_string(JSON.stringify(data, "", true) + "\n")
	f.close()
	print("[ai_trace] записано: ", out)
	quit(0)
