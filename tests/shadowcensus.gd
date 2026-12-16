extends "res://tests/integration.gd"
## Перепись теней: сколько треугольников бросает тени (одиночные меши и мультимеши), кто главные.
func _tri(m: Mesh) -> int:
	if m == null: return 0
	var t := 0
	for s in m.get_surface_count():
		var a := m.surface_get_arrays(s)
		if a[Mesh.ARRAY_INDEX] != null: t += a[Mesh.ARRAY_INDEX].size() / 3
		elif a[Mesh.ARRAY_VERTEX] != null: t += a[Mesh.ARRAY_VERTEX].size() / 3
	return t
func _ready():
	print("[shadows] start"); await _start_world(); print("[shadows] world")
	await wait_frames(30)
	var total := 0; var shadow := 0
	var cache := {}
	var by := {}
	var stack: Array[Node] = [get_tree().root]
	while stack.size():
		var n: Node = stack.pop_back()
		for c in n.get_children(): stack.append(c)
		var cnt := 0; var m: Mesh = null; var gi := n as GeometryInstance3D
		if n is MeshInstance3D: m = n.mesh; cnt = 1
		elif n is MultiMeshInstance3D and n.multimesh: m = n.multimesh.mesh; cnt = n.multimesh.instance_count
		if m == null: continue
		if not cache.has(m): cache[m] = _tri(m)
		var tr: int = cache[m] * cnt
		total += tr
		if gi.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF:
			shadow += tr
			var key := "%s/%s" % [n.get_parent().name, n.name.rstrip("0123456789")]
			by[key] = by.get(key, 0) + tr
	print("[shadows] total tris %d, shadow casters %d" % [total, shadow])
	var keys := by.keys(); keys.sort_custom(func(a, b): return by[a] > by[b])
	for k in keys.slice(0, 18): print("[shadows]   %-50s %d" % [k, by[k]])
	get_tree().quit()
