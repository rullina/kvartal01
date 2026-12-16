extends Node
## Проверки реальных Control с изменением разрешения во время игры.
const Menu := preload("res://scripts/core/menu.gd")
const Store := preload("res://scripts/core/checkpoint_store.gd")
const SIZES := [
	Vector2i(640, 480), Vector2i(800, 600), Vector2i(1024, 576), Vector2i(1280, 720),
	Vector2i(1920, 1080), Vector2i(2560, 1080), Vector2i(3840, 2160), Vector2i(900, 1600),
]
var chapter: Node
var route := {"opening": null}
var quality: Node
var failures := 0

func check(ok: bool, label: String) -> void:
	if ok: return
	failures += 1
	print("[check] FAIL ", get_tree().root.size, " ", label)

func settle() -> void:
	for i in 4: await get_tree().process_frame

func fits(control: Control, label: String) -> void:
	var screen := get_viewport().get_visible_rect()
	var r := control.get_global_rect()
	check(screen.grow(1.0).encloses(r) and r.has_area(), label + " " + str(r))

func _ready() -> void:
	Store.slot_path = "user://test-layout-%d.save" % OS.get_process_id()
	Settings.config_path = "user://layout-%d.cfg" % OS.get_process_id()
	Settings.reset_keys()
	Settings.subtitles = true
	var menu := Menu.new()
	add_child(menu)
	chapter = preload("res://scripts/core/chapter.gd").new()
	add_child(chapter)
	chapter.set_process(false)
	chapter.game = self
	chapter.point = {"id": "stairs"}
	var player := preload("res://scripts/player.gd").new()
	add_child(player)
	player.set_physics_process(false)
	var ui := CanvasLayer.new()
	add_child(ui)
	var hud := preload("res://scripts/hud.gd").new()
	hud.player = player
	ui.add_child(hud)
	Objectives.set("goal", {"text":"Найдите кабинет 103 на первом этаже", "target": Vector3(12, 1, 3)})
	for size in SIZES:
		get_tree().root.size = size
		await settle()
		var extent := get_viewport().get_visible_rect().size
		print("[layout] ", size, " canvas=", extent)
		check(absf(extent.aspect() - float(size.x)/size.y) < 0.01, "пропорции")
		menu.game = null
		menu._build("title")
		await settle()
		fits(menu.stack, "название и кнопки")
		menu._settings()
		for i in 3:
			menu.options._show_page(i)
			await settle()
			fits(menu.options.get_child(0), "настройки " + str(i))
			check(menu.options.scroll.get_h_scroll_bar().max_value <= menu.options.scroll.size.x + 1, "прокрутка только вертикальная")
		menu.options.close()
		menu.game = self
		for screen in ["confirm", "pause", "death", "end"]:
			menu._build(screen)
			await settle()
			fits(menu.stack, screen)
		menu.hide()
		hud.subtitle("Стадион    Слышу вас. Всем семидесяти четырём найдём место.", 5.0)
		hud.notify_checkpoint("Ответ со стадиона")
		hud.show_hint("Подсказка действия")
		await settle()
		for label in [hud.captions, hud.checkpoint, hud.hint, hud.hp_label, Objectives.panel]:
			fits(label, "HUD " + str(label.name))
		check(not hud.checkpoint.get_global_rect().intersects(Objectives.panel.get_global_rect()), "цель и отметка сохранения")
		check(not hud.captions.get_global_rect().intersects(hud.hp_label.get_global_rect()), "текст и здоровье")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(Settings.config_path))
	if failures == 0: print("[check] OK layout")
	print("[layout] failures=", failures)
	get_tree().quit(failures)
