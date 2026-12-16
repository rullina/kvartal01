extends "res://tests/integration.gd"
## Утечки при перезапуске (B): сцена пересоздаётся 6 раз, печатаются объекты, узлы, сироты, память.

static var round := 0
static var base := {}

func snap() -> Dictionary:
	var P := Performance
	return {"obj": P.get_monitor(Performance.OBJECT_COUNT), "nodes": P.get_monitor(Performance.OBJECT_NODE_COUNT),
		"orphans": P.get_monitor(Performance.OBJECT_ORPHAN_NODE_COUNT), "res": P.get_monitor(Performance.OBJECT_RESOURCE_COUNT),
		"mem": P.get_monitor(Performance.MEMORY_STATIC) / 1048576.0}

func _ready():
	await _start_world()
	await wait_frames(60)
	var s := snap()
	print("[reload] round=%d obj=%d nodes=%d orphans=%d res=%d mem=%.0fMB streams=%d" % [round, s.obj, s.nodes, s.orphans, s.res, s.mem, get_tree().get_nodes_in_group("sfx_player").size()])
	if round == 0: base = s
	round += 1
	if round < 6:
		Engine.time_scale = 1.0
		get_tree().reload_current_scene()
		return
	var grow_nodes: int = s.nodes - base.nodes
	var grow_obj: int = s.obj - base.obj
	print("[reload] growth over 5 reloads: nodes=%d objects=%d mem=%.0fMB" % [grow_nodes, grow_obj, s.mem - base.mem])
	check(grow_nodes < 80 and s.orphans < 100, "no node leak")
	print("[reload] failures=", failures)
	get_tree().quit(failures)
