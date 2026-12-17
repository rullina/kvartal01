extends SceneTree
## U-02: выгрузка анимаций Rocketbox из бинарных .res Godot в JSON для Unity.
## Unity .res не читает, поэтому каждый клип пишется кривыми по костям (позиция, поворот, масштаб),
## плюс скелет эталонной модели (родитель и поза покоя каждой кости).
##
##   godot --headless --path . -s res://tools/unity-assets/godot/export_clips.gd -- --out=/абсолютный/путь
##   (необязательно: --model=Male_Adult_01 — модель, у которой берётся скелет)
##
## Результат: <out>/clips_<библиотека>.json и <out>/skeleton.json. Формат описан в tools/unity-assets/README.md.
## Скелет берётся из импортированного FBX, поэтому нужен готовый кэш импорта (godot --headless --import).
## Все числа округляются до 1e-6, ключи сортируются: два запуска дают одинаковые файлы.

const LIBS := [
	"res://assets/characters/anims/rocketbox_anims.res",
	"res://assets/characters/anims/rocketbox_combat.res",
]
const CHAR_DIR := "res://assets/characters/"

func _r(v: float) -> float:
	return snappedf(v, 0.000001)

func _vec(v: Vector3) -> Array:
	return [_r(v.x), _r(v.y), _r(v.z)]

func _quat(q: Quaternion) -> Array:
	return [_r(q.x), _r(q.y), _r(q.z), _r(q.w)]

func _arg(name: String, def: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--" + name + "="):
			return a.substr(name.length() + 3)
	return def

func _write(path: String, data: Variant) -> bool:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		push_error("не открыть для записи: %s (ошибка %d)" % [path, FileAccess.get_open_error()])
		return false
	f.store_string(JSON.stringify(data, "", true) + "\n")
	return true

func _track_json(an: Animation, t: int) -> Dictionary:
	var ty := an.track_get_type(t)
	var path := str(an.track_get_path(t))
	var tr := {"path": path, "interp": an.track_get_interpolation_type(t), "loop_wrap": an.track_get_interpolation_loop_wrap(t)}
	var colon := path.rfind(":")
	tr["bone"] = path.substr(colon + 1) if colon >= 0 else path
	var times: Array = []
	var vals: Array = []  # плоский список: x,y,z (или x,y,z,w) подряд; JsonUtility в Unity не читает вложенные массивы
	match ty:
		Animation.TYPE_POSITION_3D:
			tr["type"] = "position"
		Animation.TYPE_ROTATION_3D:
			tr["type"] = "rotation"
		Animation.TYPE_SCALE_3D:
			tr["type"] = "scale"
		_:
			tr["type"] = "other:%d" % ty  # метод/значение/звук: в Unity не переносятся
			tr["keys"] = an.track_get_key_count(t)
			return tr
	for k in an.track_get_key_count(t):
		times.append(_r(an.track_get_key_time(t, k)))
		var v: Variant = an.track_get_key_value(t, k)
		vals.append_array(_quat(v) if ty == Animation.TYPE_ROTATION_3D else _vec(v))
	tr["stride"] = 4 if ty == Animation.TYPE_ROTATION_3D else 3
	tr["times"] = times
	tr["values"] = vals
	return tr

func _skeleton(model: String) -> Dictionary:
	var ps := load(CHAR_DIR + model + "/" + model + ".fbx") as PackedScene
	if ps == null:
		return {}
	var root := ps.instantiate()
	var sk: Skeleton3D = root.find_children("*", "Skeleton3D", true, false)[0]
	var bones: Array = []
	for i in sk.get_bone_count():
		var p := sk.get_bone_parent(i)
		var rest := sk.get_bone_rest(i)
		bones.append({
			"name": sk.get_bone_name(i),
			"parent": sk.get_bone_name(p) if p >= 0 else "",
			"rest_position": _vec(rest.origin),
			"rest_rotation": _quat(rest.basis.get_rotation_quaternion()),
			"rest_scale": _vec(rest.basis.get_scale()),
		})
	var res := {"model": model, "bones": bones, "up_axis": "Y", "handedness": "right (Godot)", "unit": "m"}
	root.free()
	return res

func _init() -> void:
	var out := _arg("out", "")
	if out == "":
		push_error("нужен --out=<папка>")
		quit(2)
		return
	DirAccess.make_dir_recursive_absolute(out)
	var failed := false
	for lp in LIBS:
		var lib := load(lp) as AnimationLibrary
		if lib == null:
			push_error("не загрузилась библиотека " + lp)
			failed = true
			continue
		var clips: Array = []
		for name in lib.get_animation_list():
			var an := lib.get_animation(name)
			var tracks: Array = []
			for t in an.get_track_count():
				tracks.append(_track_json(an, t))
			# meta "speed" — скорость шага м/с, записана bake_anims.gd (0, если не задана)
			clips.append({"name": str(name), "length": _r(an.length), "loop_mode": an.loop_mode,
				"speed": _r(float(an.get_meta("speed", 0.0))), "tracks": tracks})
		var lib_name: String = lp.get_file().get_basename()
		if not _write(out.path_join("clips_%s.json" % lib_name), {"library": lib_name, "source": lp, "clips": clips}):
			failed = true
		print("%s: клипов %d" % [lib_name, clips.size()])
	var sk := _skeleton(_arg("model", "Male_Adult_01"))
	if sk.is_empty():
		push_error("скелет не загрузился (нужен импорт проекта)")
		failed = true
	elif not _write(out.path_join("skeleton.json"), sk):
		failed = true
	else:
		print("скелет: костей %d" % sk["bones"].size())
	quit(1 if failed else 0)
