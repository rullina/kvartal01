extends StaticBody3D
## Ростовая мишень для проверки стрельбы: тело + голова, падает при попадании,
## через 3 с встаёт. Табличка с дистанцией.

var plate: Node3D
var down := false
var fall := 0.0
var down_t := 0.0
var flash_t := 0.0
var mat_body: StandardMaterial3D
var mat_head: StandardMaterial3D
var hits := 0

func setup(distance_label: String) -> void:
	plate = Node3D.new(); add_child(plate)
	mat_body = StandardMaterial3D.new(); mat_body.albedo_color = Color(0.55, 0.5, 0.38); mat_body.roughness = 0.9
	mat_head = mat_body.duplicate()
	_part(Vector3(0.5, 0.75, 0.04), Vector3(0, 1.1, 0), mat_body, "body")
	_part(Vector3(0.36, 0.6, 0.04), Vector3(0, 0.42, 0), mat_body, "legs")
	_part(Vector3(0.22, 0.26, 0.04), Vector3(0, 1.66, 0), mat_head, "head")
	var post := MeshInstance3D.new(); var pm := BoxMesh.new(); pm.size = Vector3(0.06, 0.12, 0.3)
	post.mesh = pm; post.position = Vector3(0, 0.06, 0); add_child(post)
	var l := Label3D.new(); l.text = distance_label; l.font_size = 64; l.pixel_size = 0.004
	l.position = Vector3(0, 2.05, 0); l.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	l.modulate = Color(1, 0.85, 0.5); l.outline_size = 12
	add_child(l)

func _part(size: Vector3, pos: Vector3, m: Material, zone: String) -> void:
	var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = size
	mi.mesh = bm; mi.material_override = m; mi.position = pos; plate.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = size
	cs.shape = sh; cs.position = pos; cs.set_meta("zone", zone); add_child(cs)
	mi.set_meta("cs", cs)

func bullet_hit(info: Dictionary) -> bool:
	if down: return false
	var cs := shape_owner_get_owner(shape_find_owner(info.shape))
	var zone: String = cs.get_meta("zone", "body") if cs else "body"
	info["is_target"] = true
	info["zone"] = zone
	hits += 1
	Sfx.play_at("hit", info.position, -2.0)
	flash_t = 0.15
	if zone == "head" or info.source == "rifle" or hits >= 3:
		down = true; down_t = 0.0; hits = 0
		var hud = get_tree().get_first_node_in_group("hud")
		if hud: hud.message("Попадание: " + {"head": "голова", "body": "корпус", "legs": "ноги"}[zone])
	return false  # дырку и искры всё равно рисуем

func _physics_process(dt: float) -> void:
	flash_t -= dt
	var c := Color(0.85, 0.25, 0.2) if flash_t > 0 else Color(0.55, 0.5, 0.38)
	mat_body.albedo_color = c; mat_head.albedo_color = c
	if down:
		down_t += dt
		fall = min(PI / 2 * 0.97, fall + dt * (2.0 + fall * 6.0))
		if down_t > 3.0: down = false
	else:
		fall = max(0.0, fall - dt * 1.5)
	plate.rotation.x = -fall
	for c2 in get_children():
		if c2 is CollisionShape3D:
			c2.disabled = fall > 0.3
