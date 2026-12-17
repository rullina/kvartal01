extends SceneTree
## Данные района для Unity и проверка порядка случайных чисел (задача U-20).
##
## Что выгружается (формат v1):
##  - blocks: 132 дома из scripts/district/blocks_data.gd в порядке BLOCKS и цвета из house_colors.gd;
##  - rng: параметры генератора района (LCG, сид 5245) и первые состояния для проверки арифметики;
##  - rng_marks: состояние rnd() после каждого этапа построения района (district.gd, _mark);
##  - houses: что выбрал house() для каждого дома: цвет стены, цвет крыши, seed, состояние rnd() после него.
## Рядом пишется DistrictBlocksData.cs: те же 132 дома готовым C#-кодом, чтобы Unity не разбирал JSON.
##
## Запуск (без окна, из корня; проект должен быть импортирован, иначе район не построится):
##   godot --headless --path . -s tools/unity-export/district/export_district.gd -- --write
##   godot --headless --path . -s tools/unity-export/district/export_district.gd -- --check
## Аргументы после `--`:
##   --write         перезаписать файлы в unity/Kvartal01/Assets/Kvartal/World/District/
##   --check         (по умолчанию) сравнить заново построенное с записанным; любое расхождение — FAIL
##   --data-only     не строить район: сверять только blocks и цвета (быстро, импорт не нужен)

const Blocks := preload("res://scripts/district/blocks_data.gd")
const HouseColors := preload("res://scripts/district/house_colors.gd")
const DISTRICT_SCENE := "res://scenes/district/district.tscn"
const DIR := "res://unity/Kvartal01/Assets/Kvartal/World/District/"
const JSON_FILE := "Data/district_data.json"
const CS_FILE := "DistrictBlocksData.cs"
const FORMAT := 1
const LCG_SEED := 5245
const LCG_MUL := 1664525
const LCG_ADD := 1013904223

var failures := 0

func _initialize() -> void:
	_run()

func check(ok: bool, what: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", what)

func _run() -> void:
	var write := "--write" in OS.get_cmdline_user_args()
	var data_only := "--data-only" in OS.get_cmdline_user_args()
	var doc := _blocks_doc()
	doc["rng"] = _rng_doc()
	if not data_only:
		var built := await _build_district()
		doc["rng_marks"] = built["marks"]
		doc["houses"] = built["houses"]
	var json_text := JSON.stringify(doc, "\t", false) + "\n"
	var cs_text := _cs_text(doc["blocks"])
	if write:
		if data_only:
			push_error("--write без построения района не нужен: уберите --data-only")
			quit(2)
			return
		_save(JSON_FILE, json_text)
		_save(CS_FILE, cs_text)
		print("[district_data] записано: ", JSON_FILE, ", ", CS_FILE)
		quit(0)
		return
	_verify(doc, json_text, cs_text, data_only)
	print("[district_data] failures=", failures)
	quit(1 if failures else 0)

func _blocks_doc() -> Dictionary:
	var rows: Array = []
	var colors_ok := HouseColors.COLORS.size() == Blocks.BLOCKS.size()
	for i in Blocks.BLOCKS.size():
		var q: Array = Blocks.BLOCKS[i]
		# Как в district.gd _houses(): без совпадения длин краска не применяется вовсе.
		var paint: Array = HouseColors.COLORS[i] if colors_ok else []
		rows.append({"i": i, "x": q[0], "z": q[1], "w": q[2], "d": q[3], "a": q[4], "f": int(q[5]),
			"wall": paint[0] if paint.size() == 2 else "", "roof": paint[1] if paint.size() == 2 else ""})
	return {"format": FORMAT, "count": rows.size(), "colors_match": colors_ok, "blocks": rows}

func _rng_doc() -> Dictionary:
	var s := LCG_SEED
	var states: Array = []
	var values: Array = []
	for i in 16:
		s = (s * LCG_MUL + LCG_ADD) & 0xffffffff
		states.append(s)
		values.append(float(s) / 4294967296.0)
	return {"kind": "lcg32", "seed": LCG_SEED, "mul": LCG_MUL, "add": LCG_ADD, "first_states": states, "first_values": values}

func _build_district() -> Dictionary:
	var d: Node = (load(DISTRICT_SCENE) as PackedScene).instantiate()
	root.add_child(d)
	await process_frame
	var houses: Array = []
	var i := 0
	for e: Array in d.house_log:
		houses.append({"i": i, "wall": e[0], "roof": e[1], "seed": e[2], "state": e[3]})
		i += 1
	var marks: Dictionary = d.rng_marks.duplicate()
	d.queue_free()
	return {"marks": marks, "houses": houses}

func _verify(doc: Dictionary, json_text: String, cs_text: String, data_only: bool) -> void:
	check(Blocks.BLOCKS.size() == 132, "в районе 132 дома (сейчас %d)" % Blocks.BLOCKS.size())
	check(doc["colors_match"], "цветов столько же, сколько домов (иначе краска не применяется)")
	var json_path := ProjectSettings.globalize_path(DIR + JSON_FILE)
	var cs_path := ProjectSettings.globalize_path(DIR + CS_FILE)
	check(FileAccess.file_exists(json_path), "есть файл " + JSON_FILE)
	if not FileAccess.file_exists(json_path): return
	var saved: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(json_path))
	# Свежие данные тоже пропускаем через текст: после разбора числа становятся float, и строки сравнимы.
	doc = JSON.parse_string(json_text)
	check(int(saved.get("format")) == FORMAT, "формат файла v%d" % FORMAT)
	# Данные: порядок, значения и цвета домов.
	check(JSON.stringify(saved["blocks"]) == JSON.stringify(doc["blocks"]),
		"blocks в JSON совпадают с blocks_data.gd и house_colors.gd (порядок и значения); перезапись: см. шапку скрипта")
	check(JSON.stringify(saved["rng"]) == JSON.stringify(doc["rng"]), "параметры и первые состояния генератора")
	check(FileAccess.get_file_as_string(cs_path) == cs_text, "DistrictBlocksData.cs совпадает с данными")
	if data_only: return
	# Случайные числа: состояние после каждого этапа и по каждому дому.
	var marks: Dictionary = doc["rng_marks"]
	check(int(marks.get("start")) == LCG_SEED, "район стартует с сидом %d" % LCG_SEED)
	check(JSON.stringify(saved["rng_marks"]) == JSON.stringify(marks),
		"состояние rnd() после каждого этапа построения не изменилось")
	check(doc["houses"].size() == Blocks.BLOCKS.size(), "house() вызван для каждого дома")
	check(JSON.stringify(saved["houses"]) == JSON.stringify(doc["houses"]),
		"выбор цветов и seed по каждому дому и состояние rnd() не изменились")
	check(FileAccess.get_file_as_string(json_path) == json_text, "JSON байт в байт как свежая выгрузка")

func _save(rel: String, text: String) -> void:
	var path := ProjectSettings.globalize_path(DIR + rel)
	DirAccess.make_dir_recursive_absolute(path.get_base_dir())
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(text)
	f.close()

func _cs_text(rows: Array) -> String:
	var t := "// <auto-generated>\n"
	t += "// Создано tools/unity-export/district/export_district.gd (U-20) из scripts/district/blocks_data.gd и house_colors.gd.\n"
	t += "// Не править руками: после изменения данных в Godot перезапустите скрипт с --write.\n"
	t += "// Дома квартала из kvartal-12 (OpenStreetMap contributors, ODbL 1.0).\n"
	t += "// </auto-generated>\n"
	t += "namespace Kvartal.World.District\n{\n"
	t += "    public static class DistrictBlocksData\n    {\n"
	t += "        /// <summary>Дома в порядке BLOCKS: x, z, ширина, глубина, угол, этажи, цвет стены, цвет крыши (пусто: не менять).</summary>\n"
	t += "        public static readonly HouseBlock[] All =\n        {\n"
	for r: Dictionary in rows:
		t += "            new HouseBlock(%s, %s, %s, %s, %s, %d, \"%s\", \"%s\"),\n" % [
			str(r["x"]), str(r["z"]), str(r["w"]), str(r["d"]), str(r["a"]), r["f"], r["wall"], r["roof"]]
	t += "        };\n    }\n}\n"
	return t
