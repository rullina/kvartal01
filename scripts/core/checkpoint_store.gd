extends RefCounted
## Один слот главы. В файле только значения, без ссылок на узлы и ресурсы.
const VERSION := 1
const NAMES := {
	"yard": "Блок А", "stairs": "Главная лестница", "roof": "Крыша",
	"call": "Ответ со стадиона", "heli": "Над кварталом", "hatch": "Люк",
	"run": "Коридор", "defense": "Кабинет 203",
}
const PHASE := {
	"yard": "sandbox", "stairs": "sandbox", "roof": "intro", "call": "wave1",
	"heli": "heli1", "hatch": "heli2", "run": "school", "defense": "school",
}
const FILE := "user://checkpoint.save"
const LIMIT := 1024 * 1024
static var slot_path := FILE

static func read(path: String = slot_path) -> Dictionary:
	if not FileAccess.file_exists(path): return {}
	var file := FileAccess.open(path, FileAccess.READ)
	if not file or file.get_length() < 40 or file.get_length() > LIMIT: return {}
	var digest := file.get_buffer(32)
	var bytes := file.get_buffer(file.get_length() - 32)
	if digest != _hash(bytes): return {}
	var data = bytes_to_var(bytes)
	return data if valid(data) else {}

static func write(data: Dictionary, path: String = slot_path) -> Error:
	if not valid(data): return ERR_INVALID_DATA
	var bytes := var_to_bytes(data)
	if bytes.size() + 32 > LIMIT: return ERR_OUT_OF_MEMORY
	var tmp := path + ".tmp"
	var file := FileAccess.open(tmp, FileAccess.WRITE)
	if not file: return FileAccess.get_open_error()
	file.store_buffer(_hash(bytes))
	file.store_buffer(bytes)
	file.flush()
	var result := file.get_error()
	file.close()
	if result != OK: return result
	if read(tmp).is_empty(): return ERR_FILE_CORRUPT
	return DirAccess.rename_absolute(ProjectSettings.globalize_path(tmp), ProjectSettings.globalize_path(path))

static func _hash(bytes: PackedByteArray) -> PackedByteArray:
	var h := HashingContext.new()
	h.start(HashingContext.HASH_SHA256)
	h.update(bytes)
	return h.finish()

static func valid(d: Variant) -> bool:
	if not d is Dictionary or d.get("version") != VERSION or not NAMES.has(d.get("id")): return false
	if d.get("phase") != PHASE[d.id]: return false
	if d.get("stage") != (d.id if d.id in ["run", "defense"] else "none"): return false
	for key in ["yarik", "car"]:
		if not d.get(key) is Transform3D or not d[key].is_finite(): return false
	if d.get("crate") not in ["none", "falling", "landed", "taken"]: return false
	for key in ["free_layout", "lid", "prone_wanted"]:
		if not d.get(key) is bool: return false
	if not d.get("position") is Vector3 or not d.position.is_finite(): return false
	if not d.get("hatch") is bool or not d.get("doors") is Dictionary: return false
	for key in ["hp", "yaw", "pitch", "sky", "prone", "crouch"]:
		if not d.get(key) is float or not is_finite(d[key]): return false
	if d.hp <= 0.0 or d.hp > 100.0 or absf(d.pitch) > PI: return false
	if not d.get("wave") is int or d.wave < 0 or d.wave > 3: return false
	if (d.id == "defense") != (d.wave > 0): return false
	for k in ["crouch", "prone", "sky"]:
		if d[k] < 0.0 or d[k] > 1.0: return false
	if not d.get("stats") is Dictionary: return false
	for key in ["seconds", "deaths", "distance", "damage"]:
		var v = d.stats.get(key)
		if not (v is int or v is float) or not is_finite(v) or v < 0: return false
	for at in d.doors:
		var leaf = d.doors[at]
		if not at is Vector3 or not at.is_finite() or not leaf is Vector2 or not leaf.is_finite(): return false
	if not d.get("inventory") is Dictionary: return false
	for id in d.inventory:
		var ammo = d.inventory[id]
		if id not in ["ak", "pm", "rifle", "mg", "rpg"] or not ammo is Vector2i: return false
		if ammo.x < 0 or ammo.y < 0: return false
	return d.has("selected") and (d.selected == "" or d.inventory.has(d.selected))
