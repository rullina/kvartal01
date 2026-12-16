extends RefCounted
## Снимок содержит только значения. Узлы и исходную геометрию дверей берём
## из текущего мира, в том числе при первом запуске после выхода из игры.
const Store := preload("res://scripts/core/checkpoint_store.gd")
const ITEMS := {
	"ak": preload("res://scripts/weapons/ak.gd"),
	"pm": preload("res://scripts/weapons/pm.gd"),
	"rifle": preload("res://scripts/weapons/rifle.gd"),
	"mg": preload("res://scripts/weapons/mg.gd"),
	"rpg": preload("res://scripts/weapons/rpg.gd"),
}

var game: Node
var _leaves := []
var _pivot: Transform3D

func _init(world: Node) -> void:
	game = world
	var school = game.school
	_pivot = school.hatch.lid_pivot.transform
	for glass in [false, true]:
		var leaves: Array = school.entry_leaves if glass else school.door_leaves
		for i in leaves.size():
			var leaf: SchoolDoorLeaf = leaves[i]
			var door := {}
			if not glass:
				for d in school.doors:
					if d.get("leaf") == leaf:
						door = d
						break
			_leaves.append({"array": leaves, "index": i, "door": door, "glass": glass,
				"xf": leaf.closed_xf, "w": leaf.width + 0.04, "h": leaf.height + 0.03})

func capture(id: String, wave: int, stats: Dictionary) -> Dictionary:
	var p = game.player
	var inventory := {}
	for item in p.weapons:
		var ammo = p.weapons[item].get("ammo")
		inventory[item] = Vector2i(ammo.mag, ammo.reserve) if ammo else Vector2i.ZERO
	var doors := {}
	for spec in _leaves:
		var leaf = spec.array[spec.index]
		if is_instance_valid(leaf) and not leaf.knocked:
			doors[spec.xf.origin] = Vector2(leaf.target, leaf.hp)
	var h = game.school.hatch
	var car := Transform3D.IDENTITY
	if game.route and is_instance_valid(game.route.opening) and game.story.phase == "sandbox":
		car = game.route.opening.drive_seat.car.global_transform
	return {
		"car": car,
		"version": Store.VERSION, "id": id, "phase": game.story.phase, "stage": game.episode.stage,
		"wave": wave, "stats": stats.duplicate(), "sky": game.district.sky.k,
		"free_layout": game.get_tree().get_meta("free_arrival", false),
		"position": p.global_position, "yaw": p.yaw, "pitch": p.pitch, "hp": p.hp,
		"crouch": p.crouch, "prone": p.prone, "prone_wanted": p.prone_wanted,
		"inventory": inventory, "selected": p.current.id if p.current else "",
		"doors": doors, "hatch": h.is_open, "lid": h.lid_pivot.visible,
		"yarik": game.yarik.global_transform, "crate": game.story.crate_state,
	}

func restore_player(data: Dictionary) -> void:
	var p = game.player
	p.reset_to(Transform3D(Basis(), data.position), data.yaw, data.pitch)
	p.hp = data.hp
	p.is_downed = false
	p.invulnerable = false
	p.controls_enabled = true
	p.in_hatch = false
	p.held = false
	p.aim = false
	p.slow = false
	p.inspecting = false
	p.run_cap = 1.0
	p.hurt_kick = 0.0
	p.bob = 0.0
	p.walk_acc = 0.0
	p.zoom = 0.0
	p.prone = data.prone
	p.prone_wanted = data.prone_wanted
	p.crouch = data.crouch
	p._apply_capsule()
	p.show()
	p.cam.current = true
	# Перезарядка, отдача и незавершённые анимации не переходят между попытками.
	p.current = null
	for w in p.weapons.values(): w.free()
	p.weapons.clear()
	for id in data.inventory:
		var w = ITEMS[id].new()
		p.give_weapon(id, w)
		if w.get("ammo"):
			w.ammo.mag = data.inventory[id].x
			w.ammo.reserve = data.inventory[id].y
	p.select(data.selected)
	p.reset_physics_interpolation()

func restore_school(data: Dictionary) -> void:
	var school = game.school
	var h = school.hatch
	h.reset_lid(_pivot, data.hatch, data.lid)
	for body in game.get_tree().get_nodes_in_group("door_debris"):
		if game.is_ancestor_of(body): body.free()
	for spec in _leaves:
		var leaf = spec.array[spec.index]
		var xf: Transform3D = spec.xf
		if not data.doors.has(xf.origin):
			if is_instance_valid(leaf): leaf.free()
			continue
		if not is_instance_valid(leaf) or leaf.knocked:
			if is_instance_valid(leaf): leaf.free()
			leaf = SchoolDoorLeaf.make(xf.origin - Vector3.UP * spec.h * 0.5, xf.basis, spec.w, spec.h, spec.glass)
			school.add_child(leaf)
			spec.array[spec.index] = leaf
			if not spec.door.is_empty(): spec.door.leaf = leaf
		var state: Vector2 = data.doors[xf.origin]
		leaf.hp = state.y
		if is_zero_approx(state.x): leaf.close_now()
		else: leaf.open_now(leaf.hinge + xf.basis.z * signf(state.x))
