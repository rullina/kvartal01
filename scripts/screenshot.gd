extends Node
## Автоскриншот для проверки: godot -- --shot=путь.png [--frames=N]

func _ready() -> void:
	var path := ""; var frames := 30
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--shot="): path = a.substr(7)
		elif a.begins_with("--frames="): frames = int(a.substr(9))
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--quit="):
			for i in int(a.substr(7)): await get_tree().physics_frame
			get_tree().quit()
	if path == "": return
	for i in frames: await get_tree().process_frame
	await RenderingServer.frame_post_draw
	get_viewport().get_texture().get_image().save_png(path)
	print("[shot] ", path)
	get_tree().quit()
