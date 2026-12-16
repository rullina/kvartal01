extends "res://tests/integration.gd"
## Достижимость на улице: обход в ширину сеткой 0,5 м от точки спавна на уровне земли.
## Маркеры на земле (кроме HeliPath и точек на крыше/в школе) должны быть достижимы.

const STEP := 0.5
const X0 := -90.0
const X1 := 90.0
const Z0 := -90.0
const Z1 := 90.0

func _ready():
	await _start_world()
	await wait_frames(10)
	player.global_position = Vector3(0, 100, 0)
	var nx := int((X1 - X0) / STEP) + 1
	var nz := int((Z1 - Z0) / STEP) + 1
	var sp: Vector3 = _mk("PlayerSpawn").global_position
	var start := Vector2i(roundi((sp.x - X0) / STEP), roundi((sp.z - Z0) / STEP))
	var seen := {start: true}
	var queue: Array[Vector2i] = [start]
	var tr := player.global_transform
	var head := 0
	while head < queue.size():
		var c: Vector2i = queue[head]; head += 1
		var p := Vector3(X0 + c.x * STEP, 0.06, Z0 + c.y * STEP)
		for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
			var n: Vector2i = c + d
			if n.x < 0 or n.y < 0 or n.x >= nx or n.y >= nz or seen.has(n): continue
			tr.origin = p
			if player.test_move(tr, Vector3(d.x, 0, d.y) * STEP): continue
			seen[n] = true; queue.append(n)
	print("[outdoor] reachable cells ", seen.size(), " of ", nx * nz, " (", snappedf(seen.size() * STEP * STEP, 1.0), " m2)")
	var bad := 0
	var total := 0
	for m in district.get_node("Markers").find_children("*", "Marker3D", true, false):
		var p: Vector3 = m.global_position
		if str(m.name).begins_with("HeliPath") or p.y > 1.5: continue
		if p.x < X0 + 2.0 or p.x > X1 - 2.0 or p.z < Z0 + 2.0 or p.z > Z1 - 2.0: continue   # точки выезда машин за пределами карты
		total += 1
		var cell := Vector2i(roundi((p.x - X0) / STEP), roundi((p.z - Z0) / STEP))
		var ok := false
		for dx in range(-3, 4):
			for dz in range(-3, 4):
				if seen.has(cell + Vector2i(dx, dz)): ok = true
		if not ok:
			bad += 1
			print("[outdoor] unreachable marker ", m.name, " at ", p)
	check(bad == 0, "ground markers reachable (%d of %d)" % [total - bad, total])
	print("[outdoor] failures=", failures)
	get_tree().quit(failures)
