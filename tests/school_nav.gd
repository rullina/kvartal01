extends Node3D
## Навигация школы: запекание, связность этажей и маршрутов обороны.
## godot --headless --fixed-fps 60 --path . res://tests/school_nav.tscn

var failures := 0

func check(ok: bool, what: String) -> void:
	if not ok: failures += 1
	print("[check] ", "OK " if ok else "FAIL ", what)

func _ready() -> void:
	seed(1105)
	var school := (load("res://scenes/school/school_interior.tscn") as PackedScene).instantiate()
	add_child(school)
	for i in 20: await get_tree().physics_frame
	var nav: SchoolNav = school.nav
	var w := 0
	while not nav.is_synced() and w < 600:
		await get_tree().physics_frame; w += 1
	check(nav != null and nav.navigation_mesh != null and nav.navigation_mesh.get_polygon_count() > 50, "навмеш запечён")
	var F1: float = school.F1
	var F2: float = school.F2
	var pairs := {
		"вход → верх главной лестницы": [Vector3(15.0, F1, 12.4), Vector3(8.35, F2, 6.4)],
		"верх лестницы → коридор у 203": [Vector3(8.35, F2, 6.4), Vector3(1.5, F2, 4.4)],
		"чёрная лестница → главный коридор": [Vector3(-19.4, F2, -9.4), Vector3(-2.0, F2, 4.2)],
		"коридор → внутри 203": [Vector3(1.5, F2, 4.4), Vector3(1.5, F2, 9.0)],
		"вход → спортзал": [Vector3(15.0, F1, 12.4), Vector3(17.7, F1, -7.9)],
		"1 этаж → кабинет 101": [Vector3(15.0, F1, 12.4), Vector3(-22.0, F1, 9.0)],
	}
	for k in pairs:
		var a: Vector3 = pairs[k][0]; var b: Vector3 = pairs[k][1]
		var len := nav.path_length(a, b)
		var straight := a.distance_to(b)
		print("[school_nav] %s: путь %.1f м, по прямой %.1f м" % [k, len, straight])
		check(len > 0.0 and len < straight * 3.0 + 10.0, "путь есть: " + k)
	# цель должна быть на сетке рядом с заданной точкой
	var off := nav.snap(Vector3(1.5, F2, 9.0)).distance_to(Vector3(1.5, F2, 9.0))
	check(off < 0.6, "203 проходима (%.2f м до сетки)" % off)
	# пробоина в перегородке 102/103 даёт короткий путь вместо обхода через коридор
	var ra := Vector3(-9.5, F1, 9.0)
	var rb := Vector3(-5.9, F1, 9.0)
	var before := nav.path_length(ra, rb)
	var polys0 := nav.navigation_mesh.get_polygon_count()
	var nb: int = school.blast(Vector3(-7.7, F1 + 0.8, 9.0), 2.0, 12.0)
	print("[school_nav] выбито ячеек ", nb, " polys ", polys0, " t ", Time.get_ticks_msec())
	var t := 0
	while nav.rebakes == 0 and t < 900:
		await get_tree().physics_frame; t += 1
	var it0 := NavigationServer3D.map_get_iteration_id(nav.map)
	t = 0
	while NavigationServer3D.map_get_iteration_id(nav.map) == it0 and t < 300:
		await get_tree().physics_frame; t += 1
	for k in 120: await get_tree().physics_frame
	var after := nav.path_length(ra, rb)
	print("[school_nav] t ", Time.get_ticks_msec(), " rebakes ", nav.rebakes)
	var q := PhysicsRayQueryParameters3D.create(Vector3(-9.5, F1 + 1.0, 9.0), Vector3(-5.9, F1 + 1.0, 9.0), 1)
	print("[school_nav] луч через пробоину: ", get_world_3d().direct_space_state.intersect_ray(q).get('position', 'свободно'), " polys ", nav.navigation_mesh.get_polygon_count())
	print("[school_nav] перегородка 102/103: путь %.1f м → %.1f м, пересборка за %d кадров" % [before, after, t])
	check(nav.rebakes > 0 and before > 6.0 and after > 0.0 and after < before * 0.6, "пробоина открыла проход (%.1f → %.1f м)" % [before, after])
	print("[school_nav] failures=", failures)
	get_tree().quit(failures)
