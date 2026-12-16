extends "res://tests/integration.gd"
## Снимки ключевых точек и замеры нагрузки для CI и для себя.
##   sh tools/shots.sh /tmp/shots              (xvfb + программный Vulkan, см. tools/shots.sh)
##   godot --path . tests/shots.tscn -- --shots=/tmp/shots [--only=id1,id2] [--list]
## Точки описаны в tests/shots/*.gd (по файлу на направление), инструкция в AGENTS.md, раздел «Снимки».
## Результат: <dir>/<id>.png (1024x576) и <dir>/metrics.json. Время кадра на программном рендере
## ничего не говорит о видеокарте: сравнивать можно только «до» и «после» на одной и той же машине.

const POINTS_DIR := "res://tests/shots/"
const SIZE := Vector2i(1024, 576)
const SETTLE := 30       # физических кадров на то, чтобы мир устоялся после перемещения
const MEASURE := 6       # кадров для среднего времени кадра

var out := "/tmp/shots"
var only: PackedStringArray = []
var free_cam: Camera3D
var results: Array = []

func _collect() -> Array:
	var pts: Array = []
	var files := Array(DirAccess.get_files_at(POINTS_DIR))
	files.sort()
	for f: String in files:
		if not f.ends_with(".gd"): continue
		var src = load(POINTS_DIR + f).new()
		for p: Dictionary in src.points(self):
			p["src"] = f.get_basename()
			pts.append(p)
	return pts

func _ready() -> void:
	var list_only := false
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shots="): out = a.substr(8)
		elif a.begins_with("--only="): only = a.substr(7).split(",")
		elif a == "--list": list_only = true
	DirAccess.make_dir_recursive_absolute(out)
	await _start_world()
	var pts := _collect()
	if list_only:
		for p: Dictionary in pts: print("[shots] ", p.src, "/", p.id, " — ", p.get("title", ""))
		get_tree().quit()
		return
	story.rifle_item.visible = false
	story._set_phase("play")
	player.invulnerable = true
	hud.visible = false
	if yarik: yarik.visible = false
	free_cam = Camera3D.new(); free_cam.near = 0.05; free_cam.far = 1500; add_child(free_cam)
	var sky = district.get("sky")
	if sky: sky.freeze = true
	for p: Dictionary in pts:
		if only.size() > 0 and not only.has(p.id): continue
		await _shoot(p)
	var info := {
		"adapter": RenderingServer.get_video_adapter_name(),
		"godot": Engine.get_version_info().string,
		"size": [SIZE.x, SIZE.y],
		"points": results,
	}
	var f := FileAccess.open(out + "/metrics.json", FileAccess.WRITE)
	f.store_string(JSON.stringify(info, "\t"))
	f.close()
	print("[shots] done: ", results.size(), " points → ", out)
	get_tree().quit()

func _shoot(p: Dictionary) -> void:
	var sky = district.get("sky")
	if sky: sky.set_time(float(p.get("k", 0.0)))
	player.global_position = Vector3(0, 50, 0)   # сброс: не оставляем игрока в прошлой точке
	var prep: Callable = p.get("prep", Callable())
	if prep.is_valid(): await prep.call(self)
	free_cam.current = false
	if p.has("look_at"):
		# свободная камера: игрок остаётся у камеры, чтобы школа знала, внутри ли он
		player.reset_to(Transform3D(Basis(), p.pos - Vector3(0, 1.6, 0)), 0.0, 0.0)
		free_cam.fov = p.get("fov", 70.0)
		free_cam.look_at_from_position(p.pos, p.look_at)
		free_cam.current = true
	else:
		player.reset_to(Transform3D(Basis(), p.pos), p.get("yaw", 0.0), p.get("pitch", 0.0))
	await wait_frames(int(p.get("settle", SETTLE)))
	var t0 := Time.get_ticks_usec()
	for i in MEASURE: await get_tree().process_frame
	var ms := (Time.get_ticks_usec() - t0) / 1000.0 / MEASURE
	await RenderingServer.frame_post_draw
	var P := Performance
	var img := get_viewport().get_texture().get_image()
	if img.get_size() != SIZE: img.resize(SIZE.x, SIZE.y, Image.INTERPOLATE_LANCZOS)
	img.save_png("%s/%s.png" % [out, p.id])
	var r := {
		"id": p.id, "src": p.src, "title": p.get("title", p.id),
		"ms": snappedf(ms, 0.1),
		"draws": int(P.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)),
		"prims": int(P.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)),
		"objects": int(P.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME)),
		"vram_mb": snappedf(P.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0, 0.1),
		"mem_mb": snappedf(P.get_monitor(Performance.MEMORY_STATIC) / 1048576.0, 0.1),
		"nodes": int(P.get_monitor(Performance.OBJECT_NODE_COUNT)),
	}
	results.append(r)
	print("[shots] %-18s %6.1f ms  draws=%d prims=%d vram=%.0f MB mem=%.0f MB" % [p.id, ms, r.draws, r.prims, r.vram_mb, r.mem_mb])
