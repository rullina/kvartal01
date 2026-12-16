extends Node3D
## Проходы в школе (пункт 16 аудита, свод 2 и 3.3): капсула игрока (радиус 0,29, рост 1,74)
## ходит по сетке 0,1 м внутри каждой комнаты среди парт, стульев и стен. Считаем, какая доля
## свободного пола (для узкой капсулы радиусом 0,12) достижима от дверей для обычной капсулы.
## godot --headless --fixed-fps 60 --path . res://tests/furniture_gaps.tscn

const R_PLAYER := 0.29
const R_THIN := 0.12
const STEP := 0.1
var failures := 0
var school: Node

func check(ok: bool, what: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", what)

func _free(space: PhysicsDirectSpaceState3D, p: Vector3, r: float, q: PhysicsShapeQueryParameters3D, shape: CapsuleShape3D) -> bool:
	shape.radius = r; shape.height = 1.74
	# поднимаем на 6 см: пол и ступеньки ниже 6 см не мешают
	q.transform = Transform3D(Basis.IDENTITY, p + Vector3(0, 0.87 + 0.06, 0))
	return space.intersect_shape(q, 1).is_empty()

func _ready() -> void:
	seed(1105)
	school = (load("res://scenes/school/school_interior.tscn") as PackedScene).instantiate()
	add_child(school)
	for i in 30: await get_tree().physics_frame
	var space := get_world_3d().direct_space_state
	var shape := CapsuleShape3D.new()
	var q := PhysicsShapeQueryParameters3D.new()
	q.shape = shape; q.collision_mask = 1
	for r in school.rooms:
		var rect: Rect2 = r.rect
		var y: float = r.y0
		var nx := int(rect.size.x / STEP); var nz := int(rect.size.y / STEP)
		var thin := {}; var wide := {}
		for ix in nx:
			for iz in nz:
				var p := Vector3(rect.position.x + (ix + 0.5) * STEP, y, rect.position.y + (iz + 0.5) * STEP)
				if _free(space, p, R_THIN, q, shape):
					thin[Vector2i(ix, iz)] = true
					if _free(space, p, R_PLAYER, q, shape): wide[Vector2i(ix, iz)] = true
		# компоненты широкой сетки
		var seen := {}; var comps: Array[int] = []; var comp_of := {}
		for c in wide:
			if seen.has(c): continue
			var stack := [c]; seen[c] = true; var n := 0
			while not stack.is_empty():
				var cur: Vector2i = stack.pop_back(); n += 1
				comp_of[cur] = comps.size()
				for d in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
					var nb: Vector2i = cur + d
					if wide.has(nb) and not seen.has(nb):
						seen[nb] = true; stack.append(nb)
			comps.append(n)
		if OS.get_cmdline_user_args().has("--map") and (OS.get_cmdline_user_args().has("--all") or r.name in ["Столовая", "Учительская", "Раздевалка мальчиков"]):
			print("[gaps] карта ", r.name, " x0=", rect.position.x, " z0=", rect.position.y, " (строка = z, столбец = x)")
			for iz in nz:
				var line := ""
				for ix in nx:
					var c := Vector2i(ix, iz)
					line += "." if wide.has(c) else ("+" if thin.has(c) else "#")
				print("[gaps] ", line)
		# двери комнаты: у каждой есть свободная клетка игрока рядом, и все они в одной области
		var door_comps := {}; var blocked := 0; var door_n := 0
		for d in school.doors:
			var dp: Vector3 = d.pos
			if "лестница" in r.name: continue   # у лестницы дверь упирается в ступени, проход проверяют тесты навигации
			if not rect.grow(0.6).has_point(Vector2(dp.x, dp.z)) or dp.y < y - 0.5 or dp.y > y + 3.0: continue
			door_n += 1
			var found := -1
			for dx in range(-9, 10):
				for dz in range(-9, 10):
					var cc := Vector2i(int((dp.x - rect.position.x) / STEP) + dx, int((dp.z - rect.position.y) / STEP) + dz)
					if Vector2(dx, dz).length() <= 9.0 and comp_of.has(cc): found = comp_of[cc]
			if found < 0: blocked += 1
			else: door_comps[found] = true
		var main_idx := 0
		var sizes: Array[int] = []
		for i in comps.size(): sizes.append(comps[i])
		for i in comps.size():
			if comps[i] > comps[main_idx]: main_idx = i
		var pockets := 0
		for i in comps.size():
			if i != main_idx: pockets += comps[i]
		check(blocked == 0, "%s: у всех %d дверей есть проход шириной под игрока" % [r.name, door_n])
		check(door_comps.size() <= 1, "%s: двери ведут в одну область (%d)" % [r.name, door_comps.size()])
		check(pockets * STEP * STEP < 1.0, "%s: недоступных игроку закутков не больше 1 м² (%.2f м²)" % [r.name, pockets * STEP * STEP])
		comps.sort(); comps.reverse()
		var area_thin := thin.size() * STEP * STEP
		var area_main: float = (comps[0] if comps.size() > 0 else 0) * STEP * STEP
		print("[gaps] %-22s пол %.1f м², тонкая капсула %.1f м², игрок в главной области %.1f м² (%.0f%%), областей %d%s" % [
			r.name, rect.size.x * rect.size.y, area_thin, area_main, 100.0 * area_main / maxf(area_thin, 0.01), comps.size(),
			"  " + str(comps.slice(0, 4)) if comps.size() > 1 else ""])
	print("[gaps] failures=", failures)
	get_tree().quit(failures)
