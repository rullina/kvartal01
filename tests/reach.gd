extends "res://tests/integration.gd"
## Достижимость в школе: обход в ширину сеткой 0,3 м капсулой игрока на уровне каждого этажа
## (лестницы не учитываются, их проверяет routes.tscn). Каждое помещение должно быть доступно
## хотя бы на 8 % площади (мебель плотная, у столовой всего одна дорожка 0,9 м), лестничные клетки пропускаем, а ключевые точки (маркеры) — достижимы с входа.

const STEP := 0.3
const X0 := -28.2
const X1 := 22.5
const Z0 := -18.2
const Z1 := 14.0

func flood(start: Vector3, floor_y: float) -> Dictionary:
	var nx := int((X1 - X0) / STEP) + 1
	var nz := int((Z1 - Z0) / STEP) + 1
	var seen := {}
	var space := get_world_3d().direct_space_state
	var queue: Array[Vector2i] = []
	var s := Vector2i(roundi((start.x - X0) / STEP), roundi((start.z - Z0) / STEP))
	queue.append(s); seen[s] = true
	var tr := player.global_transform
	var head := 0
	while head < queue.size():
		var c: Vector2i = queue[head]; head += 1
		var p := Vector3(X0 + c.x * STEP, floor_y + 0.04, Z0 + c.y * STEP)
		for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
			var n: Vector2i = c + d
			if n.x < 0 or n.y < 0 or n.x >= nx or n.y >= nz or seen.has(n): continue
			var q := Vector3(X0 + n.x * STEP, floor_y + 0.04, Z0 + n.y * STEP)
			tr.origin = p
			if player.test_move(tr, q - p): continue
			# под ногами должен быть пол (не шахта и не проём)
			# луч ровно по шву между плитами пола может пройти насквозь: берём ещё два со смещением 5 см
			var hit := {}
			for dx: float in [0.0, 0.05, -0.05]:
				hit = space.intersect_ray(PhysicsRayQueryParameters3D.create(q + Vector3(dx, 0.3, 0), q + Vector3(dx, -0.35, 0), 1))
				if not hit.is_empty(): break
			if hit.is_empty(): continue
			seen[n] = true; queue.append(n)
	return seen

func cell_of(p: Vector3) -> Vector2i:
	return Vector2i(roundi((p.x - X0) / STEP), roundi((p.z - Z0) / STEP))

func report(floor_name: String, seen: Dictionary, floor_y: float) -> void:
	var bad := 0
	for r in school.rooms:
		if absf(r.y0 - floor_y) > 0.1: continue
		var rect: Rect2 = r.rect
		var total := 0; var ok := 0
		var x := rect.position.x + 0.3
		while x < rect.end.x - 0.3:
			var z := rect.position.y + 0.3
			while z < rect.end.y - 0.3:
				total += 1
				if seen.has(cell_of(Vector3(x, 0, z))): ok += 1
				z += STEP
			x += STEP
		var frac := float(ok) / maxf(total, 1.0)
		print("[reach] %s %-34s %3d%%" % [floor_name, r.name, int(frac * 100.0)])
		if frac < 0.08 and not (r.name as String).contains("лестница"):
			bad += 1
			check(false, "room reachable: " + r.name)
	check(bad == 0, floor_name + " rooms reachable")

func _ready():
	await _start_world()
	await wait_frames(10)
	player.global_position = Vector3(0, 100, 0)
	var f1: float = school.F1
	var f2: float = school.F2
	var s1: Dictionary = await_flood(school.find_child("SchoolEntrance", true, false).global_position, f1)
	report("1F", s1, f1)
	var s2: Dictionary = await_flood(school.find_child("Corridor2Window", true, false).global_position, f2)
	report("2F", s2, f2)
	for m in ["SchoolBackDoorInside", "GymCenter"]:
		var p: Vector3 = school.find_child(m, true, false).global_position
		check(s1.has(cell_of(p)), "marker reachable: " + m)
	check(s2.has(cell_of(school.find_child("HatchBottom", true, false).global_position)), "marker reachable: HatchBottom")
	print("[reach] failures=", failures)
	get_tree().quit(failures)

func await_flood(start: Vector3, fy: float) -> Dictionary:
	return flood(start, fy)
