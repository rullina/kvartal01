extends RefCounted
## Режем только затронутые прямоугольники плиты и покрытия. Лестницы, фундамент
## и крыша не участвуют. На целое перекрытие по-прежнему один бокс на участок.
const MAX_HOLES := 16
var pieces: Array[Dictionary] = []
var holes := 0
var room_holes: Dictionary[String, Rect2] = {}

func track(rect: Rect2, mesh: MeshInstance3D, shape: CollisionShape3D = null) -> void:
	pieces.append({"rect": rect, "mesh": mesh, "shape": shape})

func collapse(school: School, rect: Rect2, room: String) -> bool:
	if holes >= MAX_HOLES or room_holes.has(room):
		return false
	# Не режем уже отсутствующее перекрытие или соседние провалы.
	for hole: Rect2 in room_holes.values():
		if hole.grow(0.5).intersects(rect):
			return false
	var supported := false
	for piece in pieces:
		if piece.shape and (piece.rect as Rect2).encloses(rect):
			supported = true
			break
	if not supported:
		return false
	room_holes[room] = rect
	holes += 1
	for i in range(pieces.size() - 1, -1, -1):
		var piece := pieces[i]
		var original: Rect2 = piece.rect
		if not original.intersects(rect):
			continue
		var mesh: MeshInstance3D = piece.mesh
		var shape: CollisionShape3D = piece.shape
		pieces.remove_at(i)
		mesh.hide()
		mesh.queue_free()
		if shape:
			shape.disabled = true
			shape.queue_free()
		for part: Rect2 in school._rect_minus(original, [rect]):
			if minf(part.size.x, part.size.y) < 0.001:
				continue
			var center := part.get_center()
			var p := Vector3(center.x, mesh.position.y, center.y)
			if shape:
				var size := Vector3(part.size.x, school.F2 - school.C1, part.size.y)
				var slab := school._solid(p, size, mesh.material_override)
				track(part, slab, school.static_body.get_child(-1))
			else:
				var cover := MeshInstance3D.new()
				var plane := PlaneMesh.new()
				plane.size = part.size
				cover.mesh = plane
				cover.material_override = mesh.material_override
				cover.position = p
				school.add_child(cover)
				track(part, cover)
	var center := rect.get_center()
	var p := Vector3(center.x, (school.F2 + school.C1) * 0.5, center.y)
	school.spawn_chunk([[p, Vector3(rect.size.x, school.F2 - school.C1, rect.size.y) * 0.94]],
		Basis.IDENTITY, p + Vector3.UP, 0.4, false)
	var chunk: RigidBody3D = school.debris.back()
	chunk.continuous_cd = true
	chunk.add_to_group("school_floor_chunk")
	return true
