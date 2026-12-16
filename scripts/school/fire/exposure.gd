extends RefCounted
## Контакт с пламенем. В точке действует самый горячий источник, без сложения
## урона от каждой соседней ячейки. Проверяем преграды и реальную позу тела.
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
const INTERVAL := 3
const MAX_BODIES := 12
var bodies: Dictionary[Node3D, Grid.Cell] = {}
var elapsed := 0
var school: School
var grid: Grid
var visible_path: Callable
var veil: ColorRect

func _init(host: School, sim: Grid, visible: Callable) -> void:
	school = host
	grid = sim
	visible_path = visible
	var layer := CanvasLayer.new()
	layer.layer = -1
	school.add_child(layer)
	veil = ColorRect.new()
	veil.mouse_filter = Control.MOUSE_FILTER_IGNORE
	veil.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	veil.hide()
	layer.add_child(veil)

func _forget(actor: Node3D) -> void:
	if bodies.has(actor):
		grid.remove(bodies[actor])
		bodies.erase(actor)

func _strength(p: Vector3) -> float:
	var peak := 0.0
	for cell in grid.burning:
		var d2 := p.distance_squared_to(cell.pos)
		if d2 > 1.55 * 1.55:
			continue
		var heat := (1.0 - smoothstep(0.25, 1.55, sqrt(d2))) * cell.intensity()
		if cell.is_covering():
			heat *= 0.35
		if heat > peak and visible_path.call(cell.pos, p):
			peak = heat
	return minf(peak, 1.35)

func _body(actor: Node3D, p: Vector3) -> void:
	if actor.has_meta(&"school_burned") or bodies.size() >= MAX_BODIES:
		return
	var cell := grid.add(p, Grid.Kind.CLOTH)
	cell.room = school.room_at(p)
	bodies[actor] = cell
	actor.tree_exiting.connect(_forget.bind(actor), CONNECT_ONE_SHOT)
	grid.heat(cell, 300.0)

func follow_bodies() -> void:
	for actor: Node3D in bodies.keys():
		var cell := bodies[actor]
		if cell.fuel <= 0.0:
			actor.set_meta(&"school_burned", true)
			_forget(actor)
			continue
		if not actor.is_in_group("actor") or actor.alive:
			_forget(actor)
			continue
		var p: Vector3 = actor.hitboxes[0].global_position
		grid.move(cell, p)
		cell.room = school.room_at(p)
		if not grid.burning.has(cell):
			grid.heat(cell, 300.0)

func _actors() -> void:
	var dt := Grid.STEP * INTERVAL
	for player: Node3D in school.get_tree().get_nodes_in_group("player"):
		if player.has_method("damage") and player.is_visible_in_tree():
			var h := _strength(player.global_position + Vector3.UP * 0.45)
			if h > 0.0:
				player.damage(22.0 * dt * h)
	for actor: Node3D in school.get_tree().get_nodes_in_group("actor"):
		if not actor.has_method("apply_fire") or not actor.is_visible_in_tree() or actor.hitboxes.is_empty():
			continue
		if bodies.has(actor) or actor.has_meta(&"school_burned"):
			continue
		var p: Vector3 = actor.hitboxes[0].global_position
		var heat := _strength(p)
		if heat <= 0.0:
			continue
		if actor.alive:
			actor.apply_fire(30.0 * dt * heat)
		if not actor.alive:
			_body(actor, p)

func update(smoke: Dictionary) -> void:
	elapsed = (elapsed + 1) % INTERVAL
	if elapsed == 0 and not grid.burning.is_empty():
		_actors()
	veil.hide()
	var camera := school.get_viewport().get_camera_3d()
	if camera and not smoke.is_empty():
		var eye := camera.global_position
		var name := school.room_at(eye)
		if smoke.has(name):
			var base: float = school.room(name).y1 - smoke[name]
			var density := smoothstep(base - 0.15, base + 0.45, eye.y)
			veil.color = Color(0.12, 0.115, 0.105, density * 0.74)
			veil.visible = density > 0.0
