extends RefCounted

const MAP_PATH := "res://unity/Kvartal01/Assets/Kvartal/Actors/Bodies/rocketbox-joint-map.json"

var failures := 0
var _bodies := {}
var _profiles := {}


func _init(rag: Array) -> void:
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(MAP_PATH))
	if not _expect(data is Dictionary, "нужен JSON-объект в " + MAP_PATH):
		return
	_expect(data.get("version") == 1, "версия схемы")
	_expect(data.get("source") == "scripts/actors/actor.gd", "источник таблицы")
	_bodies = _index(data.get("bones"), "bone")
	_profiles = _index(data.get("profiles"), "name")
	var used_profiles := {}
	_expect(_bodies.size() == rag.size(), "число костей совпадает с Actor.RAG")
	for source_row in rag:
		var bone: String = source_row[0]
		var profile: String = source_row[6]
		used_profiles[profile] = true
		if _expect(_bodies.has(bone), bone + " есть в таблице"):
			var row: Dictionary = _bodies[bone]
			_expect(row.get("endBone") == source_row[1], bone + " кость конца")
			_expect(row.get("profile") == profile, bone + " профиль")
	_expect(_profiles.size() == used_profiles.size(), "число профилей совпадает с Actor.RAG")
	for profile in used_profiles:
		_expect(_profiles.has(profile), "профиль " + profile + " есть в таблице")


func check_model(model: String, skeleton: Skeleton3D, bodies: Array[PhysicalBone3D]) -> void:
	_expect(bodies.size() == _bodies.size(), model + ": число физических костей")
	var instantiated := {}
	for body in bodies:
		instantiated[body.bone_name] = true
	for bone in _bodies:
		_expect(instantiated.has(bone), model + ": физическая кость " + bone)
	for body in bodies:
		var bone: String = body.bone_name
		var label := model + "/" + bone
		if not _expect(_bodies.has(bone), label + " есть в таблице"):
			continue
		var row: Dictionary = _bodies[bone]
		_check_number(row, "massKg", body.mass, label)
		var bone_id := skeleton.find_bone(bone)
		if _expect(bone_id != -1, label + " есть в скелете"):
			var parent_id := skeleton.get_bone_parent(bone_id)
			while parent_id != -1 and not instantiated.has(skeleton.get_bone_name(parent_id)):
				parent_id = skeleton.get_bone_parent(parent_id)
			var parent := skeleton.get_bone_name(parent_id) if parent_id != -1 else ""
			_expect(row.get("connectedBone") == parent, label + " физический родитель «" + parent + "»")
		var end_bone: Variant = row.get("endBone")
		_expect(end_bone is String and (end_bone == "" or skeleton.find_bone(end_bone) != -1),
			label + " кость конца есть в скелете")
		_check_joint(body, _profiles.get(row.get("profile"), {}), label)


func _check_joint(body: PhysicalBone3D, profile: Dictionary, label: String) -> void:
	match body.joint_type:
		PhysicalBone3D.JOINT_TYPE_NONE:
			_expect(profile.get("godotType") == "none", label + " без сустава")
			return
		PhysicalBone3D.JOINT_TYPE_HINGE:
			_expect(profile.get("godotType") == "hinge", label + " шарнир")
			_expect(body.get("joint_constraints/angular_limit_enabled"), label + " пределы шарнира включены")
			_check_motion(profile, "Z", "X", "Locked", label)
			_check_number(profile, "lowAngularXLimitDeg", body.get("joint_constraints/angular_limit_lower"), label)
			_check_number(profile, "highAngularXLimitDeg", body.get("joint_constraints/angular_limit_upper"), label)
			_check_number(profile, "angularYLimitDeg", 0.0, label)
			_check_number(profile, "angularZLimitDeg", 0.0, label)
		PhysicalBone3D.JOINT_TYPE_CONE:
			_expect(profile.get("godotType") == "cone", label + " конус")
			_check_motion(profile, "X", "Y", "Limited", label)
			var twist: float = body.get("joint_constraints/twist_span")
			var swing: float = body.get("joint_constraints/swing_span")
			_check_number(profile, "lowAngularXLimitDeg", -twist, label)
			_check_number(profile, "highAngularXLimitDeg", twist, label)
			_check_number(profile, "angularYLimitDeg", swing, label)
			_check_number(profile, "angularZLimitDeg", swing, label)
		_:
			_expect(false, label + " неизвестный тип сустава Godot")


func _check_motion(profile: Dictionary, primary: String, secondary: String, swing: String, label: String) -> void:
	_expect(profile.get("godotPrimaryAxis") == primary, label + " основная ось Godot")
	_expect(profile.get("godotSecondaryAxis") == secondary, label + " вторая ось Godot")
	_expect(profile.get("angularXMotion") == "Limited", label + " ось Unity X ограничена")
	_expect(profile.get("angularYMotion") == swing, label + " режим оси Unity Y")
	_expect(profile.get("angularZMotion") == swing, label + " режим оси Unity Z")


func _check_number(record: Dictionary, key: String, expected: float, label: String) -> void:
	var value: Variant = record.get(key)
	_expect(value is float and is_equal_approx(value, expected), "%s %s: ожидалось %s, найдено %s" % [label, key, expected, value])


func _index(rows: Variant, key: String) -> Dictionary:
	var result := {}
	if not _expect(rows is Array, "нужен список записей с ключом " + key):
		return result
	for row in rows:
		if not _expect(row is Dictionary and row.get(key) is String and row[key] != "", "нет ключа " + key):
			continue
		if _expect(not result.has(row[key]), "повтор «" + row[key] + "»"):
			result[row[key]] = row
	return result


func _expect(condition: bool, message: String) -> bool:
	if not condition:
		failures += 1
		printerr("[rocketbox_joint_map] ", message)
	return condition
