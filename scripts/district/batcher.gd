extends RefCounted
## Сборщик экземпляров в MultiMesh по плиткам (для отсечения): add() — один экземпляр.
## Мелочь (< 0.6 м) собирается в плитки 24 м и пропадает дальше SMALL_RANGE.

const SMALL_RANGE := 55.0
const FAR_RANGE := 420.0

var root: Node3D
var groups := {}
## Для сверки с портом на C# (U-20): каждый вызов add() по порядку. Выключено по умолчанию.
var trace_on := false
var trace: Array = []

func _init(r: Node3D) -> void:
	root = r

func add(mesh: Mesh, mat: Material, xf: Transform3D, col: Color, shadow := true, custom := Color(0, 0, 0, 0)) -> void:
	if trace_on: trace.append([mesh, mat, xf, col, shadow, custom])
	var s := xf.basis.get_scale()
	var small := maxf(s.x, maxf(s.y, s.z)) < 0.6
	var tile := 24.0 if small else 64.0
	var key := "%d_%d_%d_%d_%d_%d" % [roundi(xf.origin.x / tile), roundi(xf.origin.z / tile), int(small),
		mesh.get_instance_id(), mat.get_instance_id(), int(shadow)]
	var g: Dictionary = groups.get(key, {})
	if g.is_empty():
		g = {"mesh": mesh, "mat": mat, "shadow": shadow, "small": small, "xf": [], "col": [], "cust": []}
		groups[key] = g
	g.xf.append(xf); g.col.append(col); g.cust.append(custom)

func flush(name_prefix := "Batch") -> void:
	var i := 0
	for g: Dictionary in groups.values():
		var mm := MultiMesh.new()
		mm.transform_format = MultiMesh.TRANSFORM_3D
		mm.use_colors = true
		mm.use_custom_data = true
		mm.mesh = g.mesh
		var n: int = g.xf.size()
		mm.instance_count = n
		for k in n:
			mm.set_instance_transform(k, g.xf[k])
			mm.set_instance_color(k, g.col[k])
			mm.set_instance_custom_data(k, g.cust[k])
		var mi := MultiMeshInstance3D.new()
		mi.name = "%s%d" % [name_prefix, i]; i += 1
		mi.multimesh = mm
		mi.material_override = g.mat
		mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if g.shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		mi.visibility_range_end = SMALL_RANGE if g.small else FAR_RANGE
		mi.visibility_range_end_margin = 6.0
		mi.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_DISABLED
		root.add_child(mi)
	groups.clear()
