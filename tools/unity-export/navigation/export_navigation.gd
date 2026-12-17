extends SceneTree
## U-32. Снимок двух состояний района и исходного интерьера школы.
## После импорта проекта: godot --headless --path . -s tools/unity-export/navigation/export_navigation.gd -- --write
## По умолчанию только сверяет байты с файлами в Git.

const DATA := "res://unity/Kvartal01/Assets/Kvartal/Actors/Navigation/Data/"
const SCHOOL := "res://scenes/school/school_interior.tscn"
var failures := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	for id in ["district_nav", "district_nav_open"]:
		_export(id, load("res://assets/env/%s.tres" % id) as NavigationMesh)
	# Так же, как tests/school_nav.gd. SchoolNav.bake_from запекает первый снимок синхронно.
	seed(1105)
	var school := (load(SCHOOL) as PackedScene).instantiate()
	root.add_child(school)
	var nav := school.get_node_or_null("Nav") as NavigationRegion3D
	_export("school_nav", nav.navigation_mesh if nav else null)
	school.queue_free()
	print("[navigation] failures=", failures)
	quit(1 if failures else 0)

func _fail(message: String) -> void:
	failures += 1
	push_error(message)

func _export(id: String, mesh: NavigationMesh) -> void:
	if mesh == null or mesh.get_polygon_count() == 0:
		_fail(id + ": нет сетки")
		return
	var vertices := PackedFloat32Array()
	for v in mesh.get_vertices():
		vertices.append(v.x)
		vertices.append(v.y)
		vertices.append(v.z)
	# Плоские массивы для JsonUtility. Сохраняем исходный порядок граней и общие вершины.
	var sizes := PackedInt32Array()
	var indices := PackedInt32Array()
	for i in mesh.get_polygon_count():
		var polygon := mesh.get_polygon(i)
		sizes.append(polygon.size())
		indices.append_array(polygon)
	var data := {
		"version": 1, "id": id, "vertices": vertices, "sizes": sizes, "indices": indices,
		"cellSize": mesh.cell_size, "cellHeight": mesh.cell_height,
		"agentRadius": mesh.agent_radius, "agentHeight": mesh.agent_height,
		"agentClimb": mesh.agent_max_climb, "agentSlope": mesh.agent_max_slope,
	}
	var bytes := (JSON.stringify(data, "", true, true) + "\n").to_utf8_buffer()
	var path := DATA + id + ".json"
	print("[navigation] %s: %d вершин, %d полигонов, %d байт" % [id, vertices.size() / 3, sizes.size(), bytes.size()])
	if bytes.size() >= 50000000:
		_fail(path + ": больше лимита 50 МБ")
		return
	if "--write" in OS.get_cmdline_user_args():
		var file := FileAccess.open(path, FileAccess.WRITE)
		if file == null:
			_fail(path + ": не удалось открыть для записи")
			return
		file.store_buffer(bytes)
		file.close()
	if not FileAccess.file_exists(path) or FileAccess.get_file_as_bytes(path) != bytes:
		_fail(path + ": отличается от выгрузки Godot")
