extends SceneTree
## Генератор district.tscn: маркеры + запечённая навигация.
## Запуск: godot --headless --path . --script res://scripts/district/make_scene.gd
## Перезапускать после правок геометрии district.gd (навмеш пересчитается).

const DistrictScript := preload("res://scripts/district/district.gd")
const NAV_PATH := "res://assets/env/district_nav.tres"
const NAV_OPEN_PATH := "res://assets/env/district_nav_open.tres"
const SCENE_PATH := "res://scenes/district/district.tscn"

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	# 1. живой квартал для запекания навигации
	var live: Node3D = DistrictScript.new()
	live.with_sky = false
	root.add_child(live)
	await process_frame
	await physics_frame
	var nm := NavigationMesh.new()
	nm.agent_radius = 0.5
	nm.agent_height = 1.8
	nm.agent_max_climb = 0.3
	nm.agent_max_slope = 32.0
	nm.cell_size = 0.25
	nm.cell_height = 0.25
	nm.region_min_size = 4.0
	nm.geometry_parsed_geometry_type = NavigationMesh.PARSED_GEOMETRY_STATIC_COLLIDERS
	nm.geometry_collision_mask = 1
	nm.filter_baking_aabb = AABB(Vector3(-205, -1, -124), Vector3(345, 30, 256))
	var src := NavigationMeshSourceGeometryData3D.new()
	var t0 := Time.get_ticks_msec()
	NavigationServer3D.parse_source_geometry_data(nm, src, live)
	NavigationServer3D.bake_from_source_geometry_data(nm, src)
	print("[nav] полигонов: ", nm.get_polygon_count(), ", вершин: ", nm.get_vertices().size(), ", ", Time.get_ticks_msec() - t0, " мс")
	ResourceSaver.save(nm, NAV_PATH)
	# второй навмеш — с открытым проломом (district.open_breach() подменяет)
	for sp in live.breach_spans: sp.free()
	var nm2: NavigationMesh = nm.duplicate()
	nm2.clear()
	var src2 := NavigationMeshSourceGeometryData3D.new()
	NavigationServer3D.parse_source_geometry_data(nm2, src2, live)
	NavigationServer3D.bake_from_source_geometry_data(nm2, src2)
	print("[nav] с проломом: полигонов ", nm2.get_polygon_count())
	ResourceSaver.save(nm2, NAV_OPEN_PATH)
	live.queue_free()
	await process_frame
	# 2. чистая сцена: корень со скриптом, маркеры, навигация
	var d := Node3D.new(); d.name = "District"; d.set_script(DistrictScript)
	var nav := NavigationRegion3D.new(); nav.name = "Navigation"
	nav.navigation_mesh = load(NAV_PATH)
	d.add_child(nav); nav.owner = d
	var mk := Node3D.new(); mk.name = "Markers"; d.add_child(mk); mk.owner = d
	_markers(mk, d)
	var ps := PackedScene.new(); ps.pack(d)
	ResourceSaver.save(ps, SCENE_PATH)
	print("[scene] ", SCENE_PATH)
	d.free()
	quit()

func _m(parent: Node3D, owner_: Node, n: String, p: Vector3, fwd := Vector3.ZERO) -> void:
	var m := Marker3D.new(); m.name = n
	var b := Basis()
	if fwd.length() > 0.01:
		var f := fwd.normalized()
		b = Basis.looking_at(f, Vector3.UP if absf(f.y) < 0.99 else Vector3.FORWARD)
	m.transform = Transform3D(b, p)
	parent.add_child(m); m.owner = owner_

func _roof_h(x: float, z: float) -> float:
	var q := DistrictScript.ROOF
	var u: float = q.a - absf(x - q.x); var v: float = q.b - absf(z - q.z)
	return q.h + q.r * maxf(0.0, minf(u / q.a, v / q.k))

func _yaw_dir(y: float) -> Vector3:
	return Vector3(sin(y), 0, cos(y))

func _markers(mk: Node3D, o: Node) -> void:
	var lx := DistrictScript.LADDER_X; var lz := DistrictScript.LADDER_Z
	# игрок начинает на земле у пожарной лестницы, лицом к ней (roofStart)
	_m(mk, o, "PlayerSpawn", Vector3(lx + 7.45, 0, lz), Vector3.LEFT)
	var land := Vector3(lx - 1.34, 0, lz)
	_m(mk, o, "RiflePickup", Vector3(land.x - 2.03, _roof_h(land.x - 2.03, lz), lz), Vector3.LEFT)
	_m(mk, o, "RoofSpawn", Vector3(land.x, _roof_h(land.x, lz), lz), Vector3.LEFT)
	_m(mk, o, "LadderBottom", Vector3(lx + 0.55, 0, lz), Vector3.LEFT)
	_m(mk, o, "LadderTop", land + Vector3(0, _roof_h(land.x, lz), 0), Vector3.LEFT)
	var rz := -4.5 - 7.02
	_m(mk, o, "YarikPerch", Vector3(-23 + 2.22, _roof_h(-20.78, rz + 3.44), rz + 3.44), Vector3.BACK)
	_m(mk, o, "YarikDrop", Vector3(-23, _roof_h(-23, rz + 2.96), rz + 2.96), Vector3.BACK)
	_m(mk, o, "CrowdCenter", Vector3(-25, 0, -32))
	_m(mk, o, "Breach", Vector3(-25.2, 0, -57.4), Vector3.FORWARD)
	_m(mk, o, "BreachEscape", Vector3(-25.2, 0, -80), Vector3.FORWARD)
	_m(mk, o, "BackDoor", Vector3(-23, 0, -11.05), Vector3.FORWARD)
	_m(mk, o, "StadiumField", Vector3(-24, 0, -30))
	_m(mk, o, "HeliCrash", Vector3(-42, 0, -30))
	# полиция: маршруты из POLICE_PATHS kvartal-12 (x, z, t), финальные курсы POLICE_FINAL_YAW
	var paths := [
		[[-68.0, -72.8], [-42.0, -72.0], [-25.8, -71.3], [-24.8, -65.4], [-25.0, -58.0], [-25.9, -51.0], [-26.8, -45.5]],
		[[-82.0, -73.3], [-56.0, -72.5], [-30.0, -71.6], [-24.2, -69.8], [-23.2, -63.2], [-22.6, -56.5], [-21.1, -50.6], [-19.2, -46.8]],
		[[-74.0, -72.8], [-46.0, -72.0], [-27.5, -70.8], [-27.8, -62.0], [-30.8, -53.5], [-34.2, -46.8]],
		[[-86.0, -73.2], [-56.0, -72.4], [-26.5, -71.2], [-21.0, -63.0], [-15.8, -54.2], [-11.8, -47.4]],
	]
	var yaws := [0.62, -0.48, 0.85, -0.82]
	var swat := [
		[[-96.0, -73.0], [-62.0, -72.2], [-31.0, -71.0], [-26.5, -63.0], [-28.8, -51.0], [-31.6, -38.4]],
		[[-108.0, -73.4], [-72.0, -72.5], [-34.0, -71.4], [-22.8, -64.2], [-18.2, -51.5], [-14.6, -39.2]],
		[[-120.0, -73.6], [-80.0, -72.7], [-36.0, -71.6], [-25.5, -63.5], [-27.5, -55.0], [-35.0, -50.0], [-39.5, -47.5]],
		[[-132.0, -73.8], [-90.0, -72.9], [-38.0, -71.8], [-24.0, -64.5], [-22.0, -55.5], [-13.0, -49.5], [-6.0, -43.0]],
	]
	var swat_yaws := [0.52, -0.50, 0.95, -0.75]
	_m(mk, o, "PoliceEntry", Vector3(-68, 0, -72.8), Vector3.RIGHT)
	_m(mk, o, "SwatEntry", Vector3(-96, 0, -73), Vector3.RIGHT)
	for i in 4:
		var p: Array = paths[i]
		var last: Array = p[p.size() - 1]
		_m(mk, o, "PoliceStop%d" % (i + 1), Vector3(last[0], 0, last[1]), _yaw_dir(yaws[i]))
		var route := Node3D.new(); route.name = "PoliceRoute%d" % (i + 1); mk.add_child(route); route.owner = o
		for j in p.size(): _m(route, o, "P%d" % j, Vector3(p[j][0], 0, p[j][1]))
		var s: Array = swat[i]
		var sl: Array = s[s.size() - 1]
		_m(mk, o, "SwatStop%d" % (i + 1), Vector3(sl[0], 0, sl[1]), _yaw_dir(swat_yaws[i]))
		var sr := Node3D.new(); sr.name = "SwatRoute%d" % (i + 1); mk.add_child(sr); sr.owner = o
		for j in s.size(): _m(sr, o, "P%d" % j, Vector3(s[j][0], 0, s[j][1]))
	# вертолёты: маршрут подлёта из heli-flight.js (spawn), центр — наша крыша
	var roof := Vector3(-23, 8.5, -4.5)
	for hk in 2:
		var dir := (Vector3(-0.62, 0, -0.78) if hk == 0 else Vector3(0.55, 0, -0.84)).normalized()
		var side := Vector3(-dir.z, 0, dir.x)
		var far := 230.0 if hk == 0 else 260.0
		var pts := [
			roof + dir * far + Vector3(0, 26, 0),
			roof + dir * 90 - side * 10 + Vector3(0, 16, 0),
			roof + dir * 25 - side * 4 + Vector3(0, 11, 0),
			roof + side * 3 + Vector3(0, 10.5 if hk == 0 else 13.0, 0),
			roof - dir * 30 + side * 12 + Vector3(0, 15, 0),
		]
		for j in pts.size():
			var nxt: Vector3 = pts[mini(j + 1, pts.size() - 1)] - pts[j]
			_m(mk, o, "HeliPath%d_%d" % [hk + 1, j], pts[j], nxt if j < pts.size() - 1 else -dir)
	_m(mk, o, "HeliOrbitCenter", Vector3(-23, 0, -21))
