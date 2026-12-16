class_name VehModelSwap
extends RefCounted
## Замена визуала техники внешней моделью (glTF/GLB из assets/vehicles/…).
## Если файла нет — остаётся модель из примитивов (запасной вариант), API и хитбоксы не меняются.
## Модель вписывается в габариты хитбоксов: масштаб по длине, низ на земле, центр по X/Z.
## Поля конфига:
##   path      — res:// путь к .glb
##   yaw_deg   — поворот модели, чтобы её нос смотрел в +Z (координаты three.js внутри pivot)
##   hide      — какие примитивные части скрыть: "mesh","hood","doors","wheels","labels","rotors"
##   wheels    — имена узлов колёс в модели (будут крутиться вместо примитивных), иначе []
##   rotors    — подстроки имён узлов винтов модели: их прячем, крутим свои диски/лопасти
##   extra_scale — подстройка масштаба (1.0)

const ENABLED := true

const MODELS := {
	# УАЗ-469 (zhe_kan, Sketchfab): нос +Z. Красно-белый «Paint_body» → белый ППС, бампер тёмный, синяя полоса.
	"uaz": {path = "res://assets/vehicles/uaz/uaz.glb", yaw_deg = 0.0, extra_scale = 1.0,
		hide = ["mesh", "hood", "doors", "wheels"], wheels = [], rotors = [],
		paint_mats = {"Paint_body": Color(0.9, 0.91, 0.93), "Pain_bump": Color(0.12, 0.12, 0.13)},
		stripe = Color(0.1, 0.25, 0.75)},
	# ГАЗ-233014 «Тигр» (42manako, из Squad): длинная ось X, нос +X. Камуфляж → чёрный, без пулемёта «Корд» и дымовых гранат.
	"swat": {path = "res://assets/vehicles/swat/swat.glb", yaw_deg = -90.0, extra_scale = 1.0,
		hide = ["mesh", "hood", "doors", "wheels"], wheels = [], rotors = ["kordbase", "smokegrenades"],
		paint = Color(0.09, 0.1, 0.12)},
	# Airbus EC135 (CloudHub): нос +Z. Жёлтая ливрея → белая; лётчики-«призраки» в 30 м от модели спрятаны.
	"police": {path = "res://assets/vehicles/heli_police/heli_police.glb", yaw_deg = 0.0, extra_scale = 1.0,
		hide = ["hull"], wheels = [], rotors = ["ec135_rotor", "resucepilot", "body6", "shoes6", "cockpitbuttons"],
		paint_mats = {"EC135_Body_Outer_Mat": Color(0.93, 0.94, 0.97), "EC135_Body_Back_Mat": Color(0.93, 0.94, 0.97)},
		stripe = Color(0.1, 0.25, 0.75)},
	# Ми-35М (42manako, из Call to Arms): нос −Z → разворот 180°. Свой винт прячем, крутим наш.
	"gunship": {path = "res://assets/vehicles/heli_gunship/heli_gunship.glb", yaw_deg = 180.0, extra_scale = 1.0,
		hide = ["hull"], wheels = [], rotors = ["static_rotor"]},
}

## Подставить модель в pivot. parts — словарь частей (из VehModels/VehHeliModels).
## Возвращает true, если внешняя модель подключена.
const HEAVY_LOD_BIAS := 4.0
## Уровень графики (Quality): на Низком/Среднем берутся упрощённые модели *_low.glb (в 2–6 раз меньше треугольников).
static var low_detail := false

static func _low_path(path: String) -> String:
	return path.get_basename() + "_low." + path.get_extension()

## Quality вызывает при смене уровня: уже стоящие на карте машины получают меши другого качества
## (имена узлов в *_low.glb те же, меняем только mesh и заново красим).
static func set_low_detail(tree: SceneTree, low: bool) -> void:
	if low == low_detail: return
	low_detail = low
	if tree == null: return
	for holder in tree.get_nodes_in_group("ext_model"):
		var cfg: Dictionary = MODELS.get(String(holder.get_meta("kind", "")), {})
		if cfg.is_empty() or holder.get_child_count() == 0: continue
		var inst := holder.get_child(0) as Node3D
		var path := _model_path(cfg)
		if path == "" or not ResourceLoader.exists(path): continue
		var ps := load(path) as PackedScene
		if ps == null: continue
		var src := ps.instantiate() as Node3D
		var stack: Array = [inst]
		while not stack.is_empty():
			var n: Node = stack.pop_back()
			stack.append_array(n.get_children())
			if n is MeshInstance3D:
				var other := src.get_node_or_null(inst.get_path_to(n)) as MeshInstance3D
				if other == null or other.mesh == null: continue
				var mi := n as MeshInstance3D
				mi.mesh = other.mesh
				for i in mi.mesh.get_surface_count(): mi.set_surface_override_material(i, null)
		src.free()
		if cfg.has("paint"): _paint(inst, cfg.paint)
		if cfg.has("paint_mats"): _paint_mats(inst, cfg.paint_mats)

static func _model_path(cfg: Dictionary) -> String:
	var path := _find(cfg.path)
	if low_detail and path != "":
		var lp := _low_path(path)
		if ResourceLoader.exists(lp): return lp
	return path

static func apply(pivot: Node3D, kind: String, parts: Dictionary) -> bool:
	if not ENABLED or not MODELS.has(kind): return false
	var cfg: Dictionary = MODELS[kind]
	var path := _model_path(cfg)
	if path == "": return false
	var ps := load(path) as PackedScene
	if ps == null: return false
	var inst := ps.instantiate() as Node3D
	var holder := Node3D.new(); holder.name = "ExternalModel"
	pivot.add_child(holder)
	holder.add_child(inst)
	holder.set_meta("kind", kind)
	holder.add_to_group("ext_model")
	inst.rotation.y = deg_to_rad(cfg.yaw_deg)
	# модели тяжёлые (до 200 тыс. треугольников): LOD из импорта включаем раньше обычного
	for mi in inst.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).lod_bias = HEAVY_LOD_BIAS
	# прятать винты модели (крутим свои)
	for sub in cfg.rotors: _hide_named(inst, String(sub).to_lower())
	# вписать в габариты хитбоксов
	var target := _union(parts.hitboxes)
	var box := _aabb(inst)
	if box.size.z > 0.01:
		var s: float = target.size.z / box.size.z * cfg.extra_scale
		holder.scale = Vector3.ONE * s
		var c := box.get_center() * s
		holder.position = Vector3(target.get_center().x - c.x, target.position.y - box.position.y * s, target.get_center().z - c.z)
	# перекраска: светлые/цветные материалы корпуса → цвет paint (стекло, фары и тёмные детали не трогаем)
	if cfg.has("paint"): _paint(inst, cfg.paint)
	if cfg.has("paint_mats"): _paint_mats(inst, cfg.paint_mats)
	# надписи переносим на борта внешней модели
	var real := _aabb(inst)
	if not real.has_volume(): real = box
	var half: float = real.size.x * holder.scale.x * 0.5 + 0.02
	for l in parts.get("labels", []):
		var lb := l as Node3D
		if lb.get_parent() == pivot and absf(lb.position.x) > 0.3:
			lb.position.x = signf(lb.position.x) * half
	# полоса вдоль бортов (ППС/полиция) — под надписями
	if cfg.has("stripe"):
		var sm := StandardMaterial3D.new(); sm.albedo_color = cfg.stripe; sm.roughness = 0.5
		var ly := INF
		for l in parts.get("labels", []):
			if (l as Node3D).get_parent() == pivot and absf((l as Node3D).position.x) > 0.3: ly = minf(ly, (l as Node3D).position.y)
		if ly == INF: ly = target.position.y + target.size.y * 0.45
		for sgn in [-1.0, 1.0]:
			var st := MeshInstance3D.new(); st.name = "Stripe"
			var bm := BoxMesh.new(); bm.size = Vector3(0.01, 0.16, real.size.z * holder.scale.z * 0.62)
			st.mesh = bm; st.material_override = sm
			st.position = Vector3(sgn * (half - 0.005), ly - 0.22, target.get_center().z)
			pivot.add_child(st)
	# скрыть примитивы
	for h in cfg.hide:
		match h:
			"mesh", "hull":
				for key in ["mesh", "hull"]:
					if parts.has(key) and parts[key] is Node3D: (parts[key] as Node3D).visible = false
				if h == "hull": _hide_hull_kit(pivot, holder)
			"hood": if parts.has("hood"): (parts.hood as Node3D).visible = false
			"doors": for d in parts.get("doors", []): (d.hinge as Node3D).visible = false
			"wheels": for w in parts.get("wheels", []): (w as Node3D).visible = false
			"labels": for l in parts.get("labels", []): (l as Node3D).visible = false
	# колёса модели
	if not (cfg.wheels as Array).is_empty():
		var ws: Array = []
		for n in cfg.wheels:
			var w := inst.find_child(n, true, false) as Node3D
			if w: ws.append(w)
		if not ws.is_empty(): parts["wheels_glb"] = ws
	parts["glb"] = holder
	return true

## Путь к модели: сам path, либо любой .glb/.gltf в той же папке (как скачалось с Sketchfab: scene.gltf).
static func _find(path: String) -> String:
	if ResourceLoader.exists(path): return path
	var dir := path.get_base_dir()
	if not DirAccess.dir_exists_absolute(dir): return ""
	for f in ResourceLoader.list_directory(dir):
		if f.ends_with(".glb") or f.ends_with(".gltf"): return dir + "/" + f
	for sub in ResourceLoader.list_directory(dir):
		if sub.ends_with("/"):
			for f in ResourceLoader.list_directory(dir + "/" + sub.trim_suffix("/")):
				if f.ends_with(".glb") or f.ends_with(".gltf"): return dir + "/" + sub + f
	return ""

static func _paint(n: Node, col: Color) -> void:
	for c in n.get_children():
		if c is MeshInstance3D and (c as MeshInstance3D).mesh:
			var mi := c as MeshInstance3D
			for i in mi.mesh.get_surface_count():
				var m := mi.get_active_material(i) as StandardMaterial3D
				if m == null: continue
				if m.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED or m.emission_enabled: continue
				var a := m.albedo_color
				if a.get_luminance() < 0.12 and m.albedo_texture == null: continue   # резина, чёрные детали
				var nm := m.duplicate() as StandardMaterial3D
				nm.albedo_color = col
				nm.albedo_texture = null if col.get_luminance() < 0.2 else m.albedo_texture
				mi.set_surface_override_material(i, nm)
		_paint(c, col)

## Обуглить внешнюю модель (после взрыва).
static func char_model(n: Node, m: Material) -> void:
	for c in n.get_children():
		if c is MeshInstance3D: (c as MeshInstance3D).material_override = m
		char_model(c, m)

## Прятать узлы, у которых имя или имя материала содержит sub (в моделях Sketchfab узлы часто «Object_N»).
static func _hide_named(n: Node, sub: String) -> void:
	for c in n.get_children():
		if c is Node3D and (String(c.name).to_lower().contains(sub) or _mat_has(c, sub)):
			(c as Node3D).visible = false
		else:
			_hide_named(c, sub)

static func _mat_has(n: Node, sub: String) -> bool:
	if not (n is MeshInstance3D) or (n as MeshInstance3D).mesh == null: return false
	var mi := n as MeshInstance3D
	for i in mi.mesh.get_surface_count():
		var m := mi.mesh.surface_get_material(i)
		if m and m.resource_name.to_lower().contains(sub): return true
	return false

## Перекрасить только материалы с указанными именами (без текстуры ливреи; карты нормалей/шероховатости остаются).
static func _paint_mats(n: Node, map: Dictionary) -> void:
	for c in n.get_children():
		if c is MeshInstance3D and (c as MeshInstance3D).mesh:
			var mi := c as MeshInstance3D
			for i in mi.mesh.get_surface_count():
				var m := mi.get_active_material(i) as StandardMaterial3D
				if m == null: continue
				var key := m.resource_name
				if not map.has(key): continue
				var nm := m.duplicate() as StandardMaterial3D
				nm.albedo_color = map[key]
				nm.albedo_texture = null
				nm.metallic = 0.0
				nm.roughness = 0.45
				mi.set_surface_override_material(i, nm)
		_paint_mats(c, map)

## У вертолёта корпус — hull + сетки капота/деталей: прячем все сетки body, кроме винтов, огней, стрелка.
static func _hide_hull_kit(pivot: Node3D, keep: Node3D) -> void:
	for c in pivot.get_children():
		if c == keep: continue
		if c is MeshInstance3D:
			var mi := c as MeshInstance3D
			var sm := mi.material_override as StandardMaterial3D
			if sm == null or sm.blend_mode != BaseMaterial3D.BLEND_MODE_ADD: mi.visible = false

static func _union(hitboxes: Array) -> AABB:
	var a := AABB()
	var first := true
	for hb in hitboxes:
		var b := AABB(hb.min, hb.max - hb.min)
		a = b if first else a.merge(b)
		first = false
	return a

static func _aabb(root: Node3D) -> AABB:
	var out := AABB(); var first := true
	var stack: Array = [root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		if n is Node3D and not (n as Node3D).visible: continue
		stack.append_array(n.get_children())
		if n is MeshInstance3D and (n as MeshInstance3D).mesh:
			var mi := n as MeshInstance3D
			var xf := _rel(mi, root)
			var b: AABB = xf * mi.mesh.get_aabb()
			out = b if first else out.merge(b)
			first = false
	# root.rotation учитываем отдельно
	return Transform3D(root.basis, Vector3.ZERO) * out if not first else AABB()

static func _rel(n: Node3D, root: Node3D) -> Transform3D:
	var xf := Transform3D()
	var cur: Node = n
	while cur and cur != root:
		if cur is Node3D: xf = (cur as Node3D).transform * xf
		cur = cur.get_parent()
	return xf
