extends "res://tests/shots.gd"
## Экспорт точек снимков в JSON для Unity-раннера (задача U-03, tools/unity-parity/README.md).
##   sh tools/unity-parity/export_points.sh [выходной.json] [--with-prep]
## Без ключа берёт позы так, как их возвращает points() до prep (быстро, для большинства точек достаточно).
## С --with-prep по очереди запускает prep каждой точки, как это делает tests/shots.gd, и читает позы после:
## так резолвятся значения, которые prep дописывает сам (например, look_at у fire_203_collapse).
## Файл содержит только числа. Подготовку сцены (свет, двери, огонь, вертолёт) руками повторяют в Unity по полю "prep".

var dest := "res://tools/unity-parity/points.exported.json"
var with_prep := false

func _vec(v) -> Variant:
	if v is Vector3:
		return [snappedf(v.x, 0.0001), snappedf(v.y, 0.0001), snappedf(v.z, 0.0001)]
	return []   # без null: Unity JsonUtility его плохо читает

func _ready() -> void:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--dest="): dest = a.substr(7)
		elif a == "--with-prep": with_prep = true
	await _start_world()
	var list: Array = []
	var order := 0
	for p: Dictionary in _collect():
		var prep: Callable = p.get("prep", Callable())
		if with_prep and prep.is_valid():
			var sky = district.get("sky")
			if sky: sky.set_time(float(p.get("k", 0.0)))
			await prep.call(self)   # p может измениться: prep дописывает look_at
		var free: bool = p.has("look_at")
		list.append({
			"id": p.id, "src": p.src, "title": p.get("title", p.id), "order": order,
			"k": float(p.get("k", 0.0)),
			"mode": "free" if free else "player",
			"pos": _vec(p.pos),
			"yaw": snappedf(float(p.get("yaw", 0.0)), 0.0001),
			"pitch": snappedf(float(p.get("pitch", 0.0)), 0.0001),
			"look_at": _vec(p.get("look_at", null)),
			"fov": float(p.get("fov", 70.0)) if free else 0.0,
			"settle": int(p.get("settle", SETTLE)),
			"has_prep": prep.is_valid(),
			"prep_resolved": with_prep and prep.is_valid(),
		})
		order += 1
	var eye = player.get("EYE")   # константа Player; get() не падает, если её вдруг переименуют
	var cam = player.get("cam")
	var info := {
		"schema": 1, "source": "godot-export", "with_prep": with_prep,
		"godot": Engine.get_version_info().string, "size": [SIZE.x, SIZE.y],
		"eye_height": float(eye) if eye != null else 1.59,
		"player_fov_v": float(cam.fov) if cam != null else 62.2053, "free_fov_default": 70.0,
		"points": list,
	}
	var f := FileAccess.open(dest, FileAccess.WRITE)
	if f == null:
		printerr("[export_points] не открыть ", dest)
		get_tree().quit(1)
		return
	f.store_string(JSON.stringify(info, "\t"))
	f.close()
	print("[export_points] done: ", list.size(), " points → ", dest)
	get_tree().quit()
