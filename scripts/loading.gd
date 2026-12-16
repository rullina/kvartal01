extends Node
## Экран загрузки между меню и игрой. Этапы с прогресс-баром:
##  1) предзагрузка ресурсов в потоках (модели, сцены, звуки) — ResourceLoader.load_threaded_*
##  2) построение мира (scenes/game.tscn)
##  3) прогрев: показ видеокарте всех материалов и эффектов (warmup.gd) — кэш конвейеров сохраняется движком
## Игра начинается (вступление Ярика, управление) только когда всё готово.
## Выключено при --headless, --shot, --noauto, --noload (тогда сразу scenes/game.tscn).

const FINAL_STATUS_SECONDS := 0.8
const GAME_SCENE := "res://scenes/game.tscn"
const DIRS := ["res://assets/vehicles", "res://assets/characters", "res://assets/weapons", "res://assets/env/props", "res://audio",
	"res://scenes/actors", "res://scenes/district", "res://scenes/school"]
const EXTS := ["glb", "gltf", "fbx", "tscn", "scn", "ogg", "mp3", "wav", "res", "tres"]
const SKIP := ["test_", "/tests/"]

var layer: CanvasLayer
var bar: ProgressBar
var title: Label
var status: Label
var tip: Label
var kept: Array = []
var game: Node
var saved := {}
var opening: Node

static func wanted() -> bool:
	if "--test-warm" in OS.get_cmdline_user_args(): return true
	if DisplayServer.get_name() == "headless": return false
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shot") or a in ["--noauto", "--noload", "--nowarm"]: return false
	return true

func _arrival_requested() -> bool:
	if get_tree().has_meta("chapter_launch"): return true
	var args := OS.get_cmdline_user_args()
	if "--arrival" in args: return true
	if DisplayServer.get_name()=="headless": return false
	for a in args:
		if a in ["--roof","--episode","--cell","--sandbox","--police","--wave2","--finale","--school","--computers","--give","--falltest","--crash","--uaz","--rpgtest","--climb","--aim"]: return false
		if a.begins_with("--at=") or a.begins_with("--shot=") or a.begins_with("--look") or a.begins_with("--fire=") or a.begins_with("--weapon="): return false
	return true

func _opening() -> Node:
	if OS.get_cmdline_user_args().has("--rollcall"):
		return preload("res://scripts/arrival/prologue.gd").new()
	return preload("res://scripts/arrival/free_roam.gd").new()

func _prepare_chapter() -> void:
	if saved.is_empty() or saved.phase == "sandbox":
		opening = _opening()
		opening.prepare(game)
	game.prepare_chapter(opening, saved)

func _start() -> void:
	get_tree().set_meta("loader", false)
	if not saved.is_empty(): game.chapter.continue_game()
	elif opening: opening.start()
	else: game.start_after_loading()

func _ready() -> void:
	if get_tree().get_meta("chapter_launch", "") == "continue":
		saved = preload("res://scripts/core/checkpoint_store.gd").read()
		if saved.is_empty():
			get_tree().remove_meta("chapter_launch")
			get_tree().set_meta("return_to_title", true)
			get_tree().change_scene_to_file.call_deferred("res://scenes/main_menu.tscn")
			return
	var free: bool = saved.get("free_layout", _arrival_requested() and not OS.get_cmdline_user_args().has("--rollcall"))
	get_tree().set_meta("free_arrival", free)
	get_tree().set_meta("rollcall_opening",_arrival_requested())
	if not wanted() and _arrival_requested():
		get_tree().set_meta("loader",true)
		game = (load(GAME_SCENE) as PackedScene).instantiate()
		get_tree().root.add_child.call_deferred(game)
		await game.ready_done
		get_tree().current_scene = game
		get_tree().set_meta("warming",false)
		_prepare_chapter()
		_start()
		queue_free()
		return
	if not wanted():
		get_tree().change_scene_to_file.call_deferred(GAME_SCENE)
		return
	_build_ui()
	_run()

func _build_ui() -> void:
	layer = CanvasLayer.new(); layer.layer = 100; layer.name = "LoadingScreen"
	var bg := ColorRect.new(); bg.color = Color(0.03, 0.035, 0.045)
	bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	layer.add_child(bg)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	bg.add_child(center)
	var box := VBoxContainer.new()
	box.custom_minimum_size = Vector2(640, 0)
	box.add_theme_constant_override("separation", 14)
	center.add_child(box)
	title = Label.new(); title.text = "КВАРТАЛ 01"
	title.add_theme_font_size_override("font_size", 44)
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	box.add_child(title)
	bar = ProgressBar.new(); bar.min_value = 0.0; bar.max_value = 1.0; bar.value = 0.0
	bar.custom_minimum_size = Vector2(640, 22); bar.show_percentage = false
	var fg := StyleBoxFlat.new(); fg.bg_color = Color(0.85, 0.7, 0.3)
	var bgs := StyleBoxFlat.new(); bgs.bg_color = Color(0.12, 0.13, 0.16)
	bar.add_theme_stylebox_override("fill", fg); bar.add_theme_stylebox_override("background", bgs)
	box.add_child(bar)
	status = Label.new(); status.text = "Прогрев ресурсов…"
	status.add_theme_font_size_override("font_size", 20)
	status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	box.add_child(status)
	tip = Label.new()
	tip.text = "Прогрев движка — подготовка ресурсов и шейдеров для плавной игры."
	tip.add_theme_font_size_override("font_size", 15); tip.modulate = Color(1, 1, 1, 0.55)
	tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	tip.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	box.add_child(tip)
	get_tree().root.add_child.call_deferred(layer)

var _shot_done := false
func _set_progress(v: float, text := "") -> void:
	if bar: bar.value = clampf(v, 0.0, 1.0)
	if not _shot_done and v >= 0.75:
		for a in OS.get_cmdline_user_args():
			if a.begins_with("--loadshot="):
				_shot_done = true
				get_viewport().get_texture().get_image().save_png(a.substr(11))
	if text != "" and status: status.text = text

func _collect(dir: String, out: Array) -> void:
	for f in ResourceLoader.list_directory(dir):
		if f.ends_with("/"):
			_collect(dir.path_join(f.trim_suffix("/")), out)
			continue
		var ext := f.get_extension().to_lower()
		if ext in EXTS and not f.begins_with("test_"):
			out.append(dir.path_join(f))

func _run() -> void:
	await get_tree().process_frame
	await get_tree().process_frame
	# Для свободного вступления строим только реальный мир. Не держим все
	# FBX, материалы и пробные сцены одновременно с актёрами в здании.
	var args := OS.get_cmdline_user_args()
	var full: bool = not get_tree().get_meta("free_arrival",false) or "--full-warmup" in args or "--test-warm" in args
	print("[startup] R8.5 full=",full," renderer=",RenderingServer.get_current_rendering_method()," gpu=",RenderingServer.get_video_adapter_name())
	if full: await _preload_resources()
	await _launch(full)

func _preload_resources() -> void:
	var paths: Array = []
	for d in DIRS: _collect(d, paths)
	paths.append(GAME_SCENE)
	var asked: Array = []
	for p in paths:
		if ResourceLoader.load_threaded_request(p, "", true) == OK: asked.append(p)
	var prog := []
	var t0 := Time.get_ticks_msec()
	var finished := {}
	while finished.size() < asked.size() and Time.get_ticks_msec() - t0 < 180000:
		var sum := 0.0
		for p in asked:
			if finished.has(p): sum += 1.0; continue
			var st := ResourceLoader.load_threaded_get_status(p, prog)
			if st == ResourceLoader.THREAD_LOAD_LOADED:
				finished[p] = true
				var r = ResourceLoader.load_threaded_get(p)
				if r: kept.append(r)
				sum += 1.0
			elif st == ResourceLoader.THREAD_LOAD_FAILED or st == ResourceLoader.THREAD_LOAD_INVALID_RESOURCE:
				finished[p] = true; sum += 1.0
			elif prog.size() > 0:
				sum += float(prog[0])
		_set_progress(0.45 * sum / maxf(1.0, float(asked.size())), "Прогрев ресурсов… %d / %d" % [finished.size(), asked.size()])
		await get_tree().process_frame
	print("[loading] resources: ", finished.size(), "/", asked.size(), " in ", Time.get_ticks_msec() - t0, " ms")

func _launch(full: bool) -> void:
	# --- 2) мир
	_set_progress(0.46, "Прогрев мира…")
	await get_tree().process_frame
	await get_tree().process_frame
	get_tree().set_meta("warming", true)
	get_tree().set_meta("loader", true)
	game = (load(GAME_SCENE) as PackedScene).instantiate()
	var root := get_tree().root
	root.add_child(game)
	get_tree().current_scene = game
	if game.get("world_ready") != true:
		await game.ready_done
	if full:
		_set_progress(0.6, "Прогрев шейдеров и эффектов…")
		# --- 3) прогрев
		var wu := Warmup.new(); wu.name = "Warmup"
		game.add_child(wu)
		await wu.run(
			game,
			func(v): _set_progress(lerpf(0.6, 0.98, v)),
			func(phase): status.text = "Прогрев %s…" % phase
		)
		wu.queue_free()
	else:
		_set_progress(0.8, "Подготовка района…")
		await get_tree().process_frame
	if _arrival_requested():
		_set_progress(0.99, "Прогрев вступления…")
		await get_tree().process_frame
		await get_tree().process_frame
		_prepare_chapter()
	_set_progress(1.0, "Прогрев гоев")
	await get_tree().create_timer(FINAL_STATUS_SECONDS).timeout
	# --- запуск
	get_tree().set_meta("warming", false)
	var tw := create_tween()
	tw.tween_property(layer.get_child(0), "modulate:a", 0.0, 0.6)
	await tw.finished
	layer.queue_free()
	_start()
	print("[loading] done")
	queue_free()
