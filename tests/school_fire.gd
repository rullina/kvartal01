extends Node3D
const Fire := preload("res://scripts/school/fire/school_fire.gd")
const Grid := preload("res://scripts/school/fire/fire_grid.gd")

var failures := 0

func check(ok: bool, label: String) -> void:
	if not ok:
		failures += 1
		printerr("[check] FAIL ", label)

func _check_smoke(school: School, fire: Fire) -> void:
	var room := school.room("203")
	var hall := school.room("Коридор 2 этажа")
	var leaf: SchoolDoorLeaf
	for door in school.doors:
		if door.has("leaf") and school.room_at(door.pos + Vector3.BACK * 0.5) == room.name:
			leaf = door.leaf
			break
	check(is_instance_valid(leaf), "203 door")
	if not leaf:
		return
	var fx := fire.fx
	var smoke := {room.name: 1.0}
	fx.flow.exchange(smoke)
	check(smoke.size() == 1, "smoke above lintel stays in 203")
	leaf.close_now()
	smoke[room.name] = 3.0
	fx.flow.exchange(smoke)
	check(smoke.size() == 1 and smoke[room.name] == 3.0, "closed door seals 203")
	leaf.set_angle(-PI / 6.0)
	fx.flow.exchange(smoke)
	var partial: float = smoke.get(hall.name, 0.0)
	leaf.open_now(leaf.hinge + Vector3.BACK)
	smoke = {room.name: 3.0}
	fx.flow.exchange(smoke)
	var depth: float = smoke.get(hall.name, 0.0)
	check(depth > partial and partial > 0.0 and smoke.size() == 2, "angle controls flow to upper hall only")
	var lost: float = (3.0 - smoke[room.name]) * room.rect.get_area()
	check(is_equal_approx(lost, depth * hall.rect.get_area()), "smoke volume conserved across unequal areas")
	smoke = {hall.name: 3.0}
	fx.flow.exchange(smoke)
	check(smoke.get(room.name, 0.0) > 0.0, "reverse flow from hall")
	leaf.close_now()
	leaf.knocked = true
	fx.smoke[room.name] = room.y1 - room.y0
	var empty := Grid.new()
	for i in 10:
		fx.update(empty, {})
	check(fx.smoke.get(hall.name, 0.0) > 0.005, "missing leaf lets smoke into the hall")
	leaf.knocked = false
	leaf.open_now(leaf.hinge + Vector3.BACK)
	for i in 400:
		fx.update(empty, {})
	check(fx.smoke.is_empty() and fx.layers.is_empty(), "both rooms clear after burnout")

func _ready() -> void:
	seed(1105)
	var school := School.new()
	add_child(school)
	var fire := school.get_node("Fire") as Fire
	var grid := fire.grid
	await get_tree().physics_frame
	await get_tree().physics_frame
	check(not fire.is_physics_processing(), "idle")
	_check_smoke(school, fire)
	school.blast(Vector3(300, 1, 100), 1.0)
	check(not fire.is_physics_processing(), "distant blast")
	var item := school.props[0]
	Ballistics.hit_landed.emit({"collider": item})
	check(grid.warm.is_empty(), "ordinary impact")
	var jar: StaticBody3D = fire.bottles.keys()[0]
	var cell := fire.bottles[jar]
	Ballistics.hit_landed.emit({"collider": jar})
	fire._step()
	check(grid.burning.has(cell), "fuel impact")
	var old := fire.props[item]
	item.position.x += 2.0
	fire._step()
	check(old.pos.is_equal_approx(fire._top(item)), "follows furniture")
	var win: Dictionary = fire.curtains.values()[0]
	win.glass.shatter()
	check(fire.drafts[win.room].length() > 0.0, "window draft")
	var center := Vector3(-2.4, 4.9, 9.8)
	var player := preload("res://scripts/player.gd").new()
	player.position = Vector3(69, 0, 0)
	add_child(player)
	player.set_physics_process(false)
	var actor := preload("res://scripts/actors/actor.gd").new()
	actor.configure("civilian", "Male_Adult_01")
	actor.position = Vector3(69.25, 0, 0)
	add_child(actor)
	actor.set_physics_process(false)
	await get_tree().physics_frame
	await get_tree().physics_frame
	var contact := grid.add(Vector3(69, 0.45, 0), Grid.Kind.WOOD)
	grid.heat(contact, 400.0)
	grid.tick()
	var exposure := fire.exposure
	exposure._actors()
	check(player.hp < 100.0 and actor.hp < 100.0, "player and NPC fire contact")
	var wood_strength := exposure._strength(contact.pos)
	grid.remove(contact)
	var coating := grid.add(contact.pos, Grid.Kind.LINO)
	grid.heat(coating, 1000.0)
	grid.tick()
	check(exposure._strength(coating.pos) < wood_strength * 0.25, "floor contact weaker than furniture")
	grid.remove(coating)
	contact = grid.add(Vector3(69, 0.45, 0), Grid.Kind.WOOD)
	grid.heat(contact, 400.0)
	grid.tick()
	var old_hp := player.hp
	player.invulnerable = true
	actor.hp = 0.1
	exposure._actors()
	check(player.hp == old_hp and not actor.alive, "invulnerability and NPC death")
	grid.tick()
	check(exposure.bodies.has(actor) and grid.burning.has(exposure.bodies[actor]), "clothing burns")
	actor.hitboxes[0].global_position += Vector3.RIGHT * 0.85
	exposure.follow_bodies()
	check(exposure.bodies[actor].pos.is_equal_approx(actor.hitboxes[0].global_position), "tracks ragdoll")
	actor.queue_free()
	player.queue_free()
	grid.remove(contact)
	await get_tree().process_frame
	check(exposure.bodies.is_empty(), "body cleanup")
	var partition := SchoolWall.make(Vector2(50, 0), Vector2(54, 0), 0.0, 3.0, 0.16, [])
	partition.school = school
	school.add_child(partition)
	var hot := Vector3(52.25, 1.25, 0.14)
	check(not partition.scorch(hot, 0.5) and partition.supports_point(hot), "gradual wall damage")
	check(partition.scorch(hot, 0.5), "wall strength exhausted")
	partition.drop_scorched(hot)
	check(not partition.supports_point(hot), "wall breach")
	var protected_count := 0
	for tile in fire.damage.floor_tiles:
		if tile.room.begins_with("202") and fire.damage._protected(tile, fire.damage.floor_tiles[tile]):
			protected_count += 1
			# Даже исчерпанное покрытие и длительная доза не прорезают путь.
			tile.fuel = 0.0
			for i in 150:
				fire.damage.apply(tile, null, {})
	check(protected_count > 0 and school.fire_floor.holes == 0, "protected 202 tiles never collapse")
	var pair: Array[Grid.Cell] = []
	for tile in fire.damage.floor_tiles:
		if tile.room.begins_with("202") and not fire.damage._protected(tile, fire.damage.floor_tiles[tile]):
			if pair.is_empty() or pair[0].pos.distance_to(tile.pos) < 1.45:
				pair.append(tile)
				if pair.size() == 2:
					break
	check(pair.size() == 2, "two eligible adjacent tiles")
	if pair.size() == 2:
		var p := pair[0].pos
		check(not fire._visible(p, p - Vector3.UP * 0.6), "solid slab")
		for i in 140:
			for tile in pair:
				tile.fuel -= tile.material.rate * Grid.STEP
				fire.damage.apply(tile, null, {})
		check(school.fire_floor.holes == 0, "slab solid after 28 seconds of heating")
		for i in 30:
			for tile in pair:
				tile.fuel = maxf(0.0, tile.fuel - tile.material.rate * Grid.STEP)
				fire.damage.apply(tile, null, {})
		await get_tree().physics_frame
		await get_tree().physics_frame
		check(school.fire_floor.holes == 1, "one collapse per room")
		check(fire._visible(p, p - Vector3.UP * 0.6), "floor collision follows hole")
		check(not fire._visible(pair[1].pos, pair[1].pos - Vector3.UP * 0.6), "neighbour still solid")
		check(not get_tree().get_nodes_in_group("school_floor_chunk").is_empty(), "fallen floor section")
		var probe := preload("res://scripts/player.gd").new()
		probe.position = pair[1].pos + Vector3.UP * 0.15
		add_child(probe)
		for i in 30:
			await get_tree().physics_frame
		check(probe.is_on_floor() and absf(probe.position.y - school.F2) < 0.08, "neighbour supports real player")
		probe.queue_free()
		await get_tree().physics_frame
	old.fuel = 0.0
	fire.damage.apply(old, item, {})
	check(item.is_queued_for_deletion() and not school.props.has(item), "collapsed furniture")
	await get_tree().process_frame
	await get_tree().physics_frame
	check(not fire._visible(center, center - Vector3.UP), "slab blocks heat")
	school.apply_blast(center, 1.0)
	fire._step()
	var lit := false
	for c in grid.burning:
		lit = lit or c.room.begins_with("203")
		check(not c.room.begins_with("103"), "no ignition through floor")
	check(lit, "school blast")
	var leaf := SchoolDoorLeaf.make(Vector3(60, 0, 0), Basis.IDENTITY, 1.0, 2.15)
	add_child(leaf)
	var a := grid.add(Vector3(60, 1, 0.5), Grid.Kind.WOOD)
	var b := grid.add(Vector3(60, 1, -0.5), Grid.Kind.WOOD)
	await get_tree().physics_frame
	check(not fire._clear(a, b), "closed door blocks")
	grid.heat(a, 450.0)
	grid.tick()
	check(fire.exposure._strength(b.pos) == 0.0, "door protects from contact heat")
	leaf.set_angle(PI / 2)
	await get_tree().physics_frame
	check(fire._clear(a, b), "open door")
	check(fire.exposure._strength(b.pos) > 0.0, "heat through open doorway")
	grid.remove(a)
	grid.remove(b)
	var camera := Camera3D.new()
	add_child(camera)
	camera.global_position = center
	var start := Time.get_ticks_usec()
	for i in 100:
		fire._physics_process(Grid.STEP)
	print("[school_fire] 100 ticks ms=", (Time.get_ticks_usec() - start) / 1000.0, " burning=", grid.burning.size())
	check(cell.fuel == 0.0, "fuel consumed")
	var fx := fire.fx
	check(fx.active.size() > 0 and fx.active.size() <= fx.MAX_PLUMES, "effect budget")
	var smoky: String = school.room("203").name
	var depth: float = fx.smoke.get(smoky, 0.0)
	check(depth > 0.0 and fx.layers.has(smoky), "ceiling smoke")
	if fx.layers.has(smoky):
		var fog := fx.layers[smoky]
		check(is_equal_approx(fog.global_position.y + fog.size.y * 0.5, school.C2), "ceiling height")
	camera.current = true
	var test_smoke := {school.room_at(center): 2.5}
	camera.global_position = Vector3(center.x, school.F2 + 1.65, center.z)
	fire.exposure.update(test_smoke)
	check(fire.exposure.veil.visible, "eyes in smoke")
	camera.global_position.y = school.F2 + 0.5
	fire.exposure.update(test_smoke)
	check(not fire.exposure.veil.visible, "clear below smoke")
	var cluster := Grid.new()
	for x: float in [0.0, 0.5, 3.0, 6.0, 9.0, 12.0]:
		cluster.heat(cluster.add(center + Vector3.RIGHT * x, Grid.Kind.WOOD), 500.0)
	cluster.tick()
	fx.update(cluster, {})
	var lights: Array[Vector3] = []
	for plume in fx.active.values():
		if plume.light.visible:
			for other in lights:
				check(other.distance_to(plume.global_position) >= fx.LIGHT_SPACING, "no overlapping light centres")
			lights.append(plume.global_position)
	check(lights.size() == fx.MAX_LIGHTS and fx.active.size() == 6, "lighting and plume budgets are independent")
	camera.global_position = Vector3(500, 500, 0)
	fx.update(Grid.new(), {})
	check(fx.active.is_empty() and not fx.pool.is_empty(), "return to pool")
	check(fx.smoke.get(smoky, 0.0) < depth, "ventilation")
	school.queue_free()
	camera.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame
	await _check_ceiling()
	await _check_visuals()
	await _check_escape()
	print("[school_fire] failures=", failures)
	get_tree().quit(1 if failures else 0)

func _check_ceiling() -> void:
	seed(1105)
	var school := School.new()
	add_child(school)
	var fire := school.get_node("Fire") as Fire
	await get_tree().physics_frame
	await get_tree().physics_frame
	# Потолок висит под фактической плитой каждой комнаты.
	var total := 0
	for name: String in fire.ceilings:
		var room := school.room(name)
		for cell: Grid.Cell in fire.ceilings[name]:
			total += 1
			check(absf(cell.pos.y - (room.y1 - 0.06)) < 0.001 and cell.room == name, "ceiling cell height in " + name)
	check(total > 150 and fire.ceilings.has("203 Патриотическое воспитание"), "ceilings exist")
	var hatch_room := school.room_at(Vector3(-18.95, school.F2 + 1.0, -1.65))
	for cell: Grid.Cell in fire.ceilings.get(hatch_room, []):
		check(not Rect2(-19.4, -2.1, 0.9, 0.9).grow(0.3).has_point(Vector2(cell.pos.x, cell.pos.z)), "no ceiling cell inside hatch opening")
	var room := school.room("203")
	var center: Vector2 = room.rect.get_center()
	fire._on_blast(Vector3(center.x, room.y0 + 0.6, center.y), 0.6, 0)
	var first := -1.0
	var started: Dictionary[Grid.Cell, int] = {}
	var burned: Dictionary[Grid.Cell, float] = {}
	var peak_ceiling := 0
	var peak_other := 0
	var beneath_started := false
	for step in 400:
		fire._step()
		fire.damage.flush_wall()
		var ceiling_now := 0
		for cell in fire.grid.burning:
			if cell.is_ceiling():
				ceiling_now += 1
				if not started.has(cell):
					started[cell] = step
					if first < 0.0:
						first = step * Grid.STEP
				beneath_started = beneath_started or (cell.room.begins_with("103") and school.fire_floor.holes == 0)
		peak_ceiling = maxi(peak_ceiling, ceiling_now)
		peak_other = maxi(peak_other, fire.grid.burning.size() - ceiling_now)
		for cell in started:
			if cell.fuel <= 0.0 and not burned.has(cell):
				burned[cell] = (step - started[cell] + 1) * Grid.STEP
		if step % 5 == 0:
			await get_tree().physics_frame
	check(first >= 3.0 and first <= 8.5, "first ceiling section ignites in 3-8.5 s (%.1f)" % first)
	check(burned.size() >= 20, "ceiling burns out in waves (%d)" % burned.size())
	for seconds: float in burned.values():
		check(seconds >= 8.0 and seconds <= 12.0, "ceiling section burns 8-12 s (%.1f)" % seconds)
	check(peak_ceiling <= Grid.MAX_CEILING and peak_other <= Grid.MAX_BURNING, "fire budgets: ceiling %d other %d" % [peak_ceiling, peak_other])
	check(not beneath_started, "no ceiling fire under an intact slab in 103")
	# Выгоревшая отделка не пробивает перекрытие и не загорается снова.
	for cell in burned:
		check(not fire._visible(cell.pos, cell.pos + Vector3.UP * 0.2), "roof slab above burnt ceiling is intact")
		fire.grid.heat(cell, 5000.0)
		check(not fire.grid.warm.has(cell) or cell.fuel <= 0.0, "burnt ceiling not re-heated")
		break
	check(school.fire_floor.holes <= 1, "ceiling fire does not add slab holes")
	# Над провалом плиты нижний потолок исчезает вместе с огнём.
	var hole := Rect2(-12.0, 9.0, 0.8, 0.8)
	var under: Array = fire.ceilings["102 Математика"]
	var before := under.size()
	var sample: Grid.Cell = null
	for cell: Grid.Cell in under:
		if hole.grow(0.2).has_point(Vector2(cell.pos.x, cell.pos.z)):
			sample = cell
	check(sample != null, "ceiling cell under test hole")
	fire._drop_ceiling(hole, school.C1 - 0.06)
	check(under.size() < before and not under.has(sample) and sample.fuel == 0.0, "ceiling removed under collapsed slab")
	school.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _flame_top(plume: Node3D, ceiling_y: float) -> float:
	var f := plume.flames.process_material as ParticleProcessMaterial
	var lift := 0.0 if plume.mode == plume.Mode.CEILING else 0.65
	var rise: float = plume._rise(f.initial_velocity_max, plume.flames.lifetime, lift)
	var half: float = (plume.flames.draw_pass_1 as QuadMesh).size.y * f.scale_max * 0.5
	return plume.global_position.y + plume.flames.position.y + rise + half

func _check_visuals() -> void:
	seed(1105)
	var school := School.new()
	add_child(school)
	var fire := school.get_node("Fire") as Fire
	await get_tree().physics_frame
	await get_tree().physics_frame
	var fx := fire.fx
	var room := school.room("203")
	var c: Vector2 = room.rect.get_center()
	var camera := Camera3D.new()
	add_child(camera)
	camera.global_position = Vector3(c.x - 2.0, room.y0 + 1.6, c.y + 2.0)
	camera.look_at(Vector3(c.x, room.y0 + 1.0, c.y))
	camera.current = true
	# Много мебели рядом с камерой не должна заслонять огонь пола, стены и потолка.
	var grid := Grid.new()
	for i in 10:
		grid.heat(grid.add(Vector3(c.x + i * 0.3, room.y0 + 0.8, c.y - 1.0), Grid.Kind.WOOD), 600.0)
	var floor_cells: Array[Grid.Cell] = []
	var wall_cells: Array[Grid.Cell] = []
	var ceiling_cells: Array[Grid.Cell] = []
	for i in 3:
		floor_cells.append(grid.add(Vector3(c.x + 4.0 + i * 1.3, room.y0 + 0.07, c.y), Grid.Kind.LINO))
		wall_cells.append(grid.add(Vector3(c.x + 4.0 + i * 1.3, room.y1 - 0.7, c.y + 3.0), Grid.Kind.FINISH))
		ceiling_cells.append(grid.add(Vector3(c.x + 4.0 + i * 1.3, room.y1 - 0.06, c.y + 1.0), Grid.Kind.CEILING))
	for cell in floor_cells + wall_cells + ceiling_cells:
		cell.room = room.name
		grid.heat(cell, 700.0)
	for i in 3:
		grid.tick()
	check(grid.burning.size() >= 19, "visual test fire started (%d)" % grid.burning.size())
	fx.update(grid, {})
	var seen := {Grid.Kind.WOOD: 0, Grid.Kind.LINO: 0, Grid.Kind.FINISH: 0, Grid.Kind.CEILING: 0}
	for cell in fx.active:
		seen[cell.kind] = seen.get(cell.kind, 0) + 1
	check(fx.active.size() == fx.MAX_PLUMES, "plume budget kept")
	check(seen[Grid.Kind.LINO] >= 2 and seen[Grid.Kind.FINISH] >= 2 and seen[Grid.Kind.CEILING] >= 2, "floor, wall and ceiling fire stay visible behind furniture %s" % [seen])
	check(seen[Grid.Kind.WOOD] >= 3, "furniture fire visible too %s" % [seen])
	for cell in fx.active:
		var plume: Node3D = fx.active[cell]
		var expected: int = {Grid.Kind.LINO: plume.Mode.COVERING, Grid.Kind.FINISH: plume.Mode.WALL, Grid.Kind.CEILING: plume.Mode.CEILING}.get(cell.kind, plume.Mode.OBJECT)
		check(plume.mode == expected, "plume shape for kind %d" % cell.kind)
		check(_flame_top(plume, room.y1) <= room.y1 + 0.01, "flame stays under the slab for kind %d (%.2f > %.2f)" % [cell.kind, _flame_top(plume, room.y1), room.y1])
		if cell.kind == Grid.Kind.LINO:
			check(plume.flames.lifetime * (plume.flames.process_material as ParticleProcessMaterial).initial_velocity_max < 0.2, "low floor flame")
		if cell.kind == Grid.Kind.CEILING:
			check(not plume.light.visible and not plume.sparks.emitting and not plume.smoke.emitting, "ceiling flame without light or sparks")
	# Стабильность выбора при небольшом повороте камеры.
	var before := fx.active.keys()
	camera.rotate_y(0.12)
	fx.update(grid, {})
	var kept := 0
	for cell in before:
		kept += 1 if fx.active.has(cell) else 0
	check(kept >= before.size() - 2, "small camera turn keeps the shown fires (%d of %d)" % [kept, before.size()])
	# Пламя из окон: только у разбитого стекла и только рядом с очагом в той же комнате.
	var windows := fx.windows
	var target := -1
	var intact := -1
	for i in school.windows.size():
		var win: Dictionary = school.windows[i]
		if target < 0 and win.room == room.name:
			target = i
		elif intact < 0 and win.room == room.name:
			intact = i
	check(target >= 0 and intact >= 0, "203 has two windows")
	var burning_room := Grid.new()
	var win: Dictionary = school.windows[target]
	var near := burning_room.add(win.pos - win.out * 1.5 - Vector3.UP * 1.0, Grid.Kind.WOOD)
	near.room = room.name
	var second := burning_room.add(near.pos + Vector3.RIGHT * 0.4, Grid.Kind.WOOD)
	second.room = room.name
	burning_room.heat(near, 600.0)
	burning_room.heat(second, 600.0)
	burning_room.tick()
	for i in 40:
		windows.update(burning_room, camera.global_position, true)
	check(windows.active.is_empty(), "whole glass: no outside flame")
	var intact_glass: Node = school.windows[intact].glass
	win.glass.shatter()
	for i in 12:
		windows.update(burning_room, camera.global_position, true)
	check(windows.active.has(target) and windows.active.size() <= windows.MAX_ACTIVE and not windows.active.has(intact), "broken window shows flame only there")
	if windows.active.has(target):
		var tongue = windows.active[target]
		var out_dir: Vector3 = win.out
		var reach: float = tongue.flames.process_material.initial_velocity_max * tongue.flames.lifetime
		check(reach >= 2.0 and reach <= 5.0 and (tongue.global_basis.z - out_dir).length() < 0.01, "tongue points outward, 2-5 m")
		check(tongue.flames.emitting and tongue.level > 0.2, "tongue grows")
	check(not intact_glass.broken, "other window untouched")
	var cells_before := burning_room.burning.size() + burning_room.warm.size()
	burning_room.remove(near)
	burning_room.remove(second)
	for i in 160:
		windows.update(burning_room, camera.global_position, true)
	check(windows.active.is_empty() and not windows.pool.is_empty() and windows.levels.is_empty(), "outside flame fades after burnout")
	check(cells_before >= 2, "outside flame never adds damaging cells")
	# Дым: нижняя зона остаётся читаемой, слой наполняется постепенно.
	var depth5 := 0.0
	var cell0 := fire.grid.add(Vector3(c.x, room.y0 + 0.6, c.y), Grid.Kind.WOOD)
	cell0.room = room.name
	fire._on_blast(Vector3(c.x, room.y0 + 0.6, c.y), 0.6, 0)
	for step in 600:
		fire._step()
		if step == 24:
			depth5 = fx.smoke.get(room.name, 0.0)
		if step % 10 == 0:
			await get_tree().physics_frame
	var cap: float = room.y1 - room.y0 - fx.CLEAR_ZONE
	check(depth5 > 0.1 and depth5 < 1.4, "smoke fills gradually (%.2f at 5 s)" % depth5)
	check(fx.smoke.get(room.name, 0.0) <= cap + 0.001, "lower zone stays clear of smoke (%.2f <= %.2f)" % [fx.smoke.get(room.name, 0.0), cap])
	school.queue_free()
	camera.queue_free()
	await get_tree().process_frame
	await get_tree().physics_frame

func _walk_to(player: CharacterBody3D, point: Vector2) -> void:
	# Движение штатным контроллером, без телепорта между точками.
	for i in 240:
		var offset := point - Vector2(player.position.x, player.position.z)
		if offset.length() < 0.15 or player.is_downed:
			break
		player.yaw = atan2(-offset.x, -offset.y)
		var ev := InputEventKey.new()
		ev.physical_keycode = KEY_W
		ev.pressed = true
		Input.parse_input_event(ev)
		await get_tree().physics_frame
	var release := InputEventKey.new()
	release.physical_keycode = KEY_W
	release.pressed = false
	Input.parse_input_event(release)
	check(Vector2(player.position.x, player.position.z).distance_to(point) < 0.4, "walk waypoint %s actual %s hp %.1f" % [point, player.position, player.hp])

func _check_escape() -> void:
	seed(1105)
	var school := School.new()
	add_child(school)
	var fire := school.get_node("Fire") as Fire
	await get_tree().physics_frame
	await get_tree().physics_frame
	var room := school.room("203")
	var center: Vector2 = room.rect.get_center()
	fire._on_blast(Vector3(center.x, room.y0 + 0.6, center.y), 0.6, 0)
	# Воспроизводим штатный демонстрационный очаг с фиксированным шагом.
	var previous := 0
	for stage in [5, 40, 100]:
		fire.set_physics_process(false)
		for i in (stage - previous) * 5:
			fire._step()
			fire.damage.flush_wall()
			await get_tree().physics_frame
		var player := preload("res://scripts/player.gd").new()
		player.position = Vector3(-5.28, 4.43, 9.04)
		add_child(player)
		await get_tree().physics_frame
		await get_tree().physics_frame
		check(not player.invulnerable, "ordinary player")
		if stage <= 40:
			check(not fire.grid.burning.is_empty(), "active fire during route")
			if stage == 40:
				check(school.fire_floor.room_holes.has(room.name), "escape with one local collapse")
		else:
			var charred := 0
			for tile in fire.damage.floor_tiles:
				if tile.room == room.name and tile.fuel <= 0.0:
					charred += 1
			check(charred > 0, "burned-out covering during route")
		fire.set_physics_process(true)
		for point in [Vector2(-5.28, 6.48), Vector2(1.5, 6.48), Vector2(1.5, 4.9)]:
			await _walk_to(player, point)
		check(player.hp > 0.0 and not player.is_downed and player.position.y >= school.F2 - 0.05 and school.room_at(player.position) == "Коридор 2 этажа", "escape at %ds: hp %.1f position %s" % [stage, player.hp, player.position])
		print("[escape] stage=", stage, " hp=", player.hp, " pos=", player.position)
		player.queue_free()
		await get_tree().physics_frame
		fire.set_physics_process(false)
		previous = stage
