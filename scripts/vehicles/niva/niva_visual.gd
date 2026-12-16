extends Node3D
## Визуальная сборка ВАЗ-21214 «Нива» (этап V2) поверх niva_v2.glb.
## Сохраняет канонические оси Godot (+Y вверх, -Z перед, +X право) и стабильные имена узлов.

const TEX_DIR := "res://assets/vehicles/niva/textures/"
const GLB_PATH := "res://assets/vehicles/niva/niva_v2.glb"
const PAINT_HEX := "9e8b64"
const MOUNT_NEIGHBORS := 4

class DamageMount:
	var panel_name: StringName
	var surface: int
	var indices: PackedInt32Array
	var weights: PackedFloat32Array
	var original_vertices: PackedVector3Array
	var parts: Array[Node3D]
	var original_positions: PackedVector3Array
	var panel_to_parent: Basis

var shell: Node3D
var tailgate: Node3D
var wheels: Array[Node3D] = []
var lamps: Array[SpotLight3D] = []
var boot_light: OmniLight3D
var interior_rig: Node3D
var door_l: Node3D
var door_r: Node3D
var glass_meshes: Array[MeshInstance3D] = []
var headlamp_emitters: Array[MeshInstance3D] = []
var stop_emitters: Array[MeshInstance3D] = []

var _lod0_root: Node3D
var _bound := false
var _damage_mounts: Array[DamageMount] = []


func bind_rig(paint_mat: StandardMaterial3D, lamp_mat: StandardMaterial3D, stop_mat: StandardMaterial3D) -> bool:
	if _bound:
		return true
	if not ResourceLoader.exists(GLB_PATH, "PackedScene"):
		return false
	var model_scene := ResourceLoader.load(GLB_PATH, "PackedScene") as PackedScene
	if model_scene == null or not model_scene.can_instantiate():
		return false
	var model := model_scene.instantiate()
	if not model is Node3D:
		model.free()
		return false
	_lod0_root = model
	_lod0_root.name = "Model"
	add_child(_lod0_root)

	shell = _find_node(_lod0_root, "Shell")
	if shell == null:
		return false

	tailgate = _find_node(shell, "Tailgate")
	if tailgate == null:
		return false
	door_l = _find_node(shell, "DoorL")
	door_r = _find_node(shell, "DoorR")
	interior_rig = _find_node(shell, "InteriorRig")

	# Строгий порядок ступиц по spec/chassis.gd: [0] FL, [1] RL, [2] FR, [3] RR.
	wheels.clear()
	for wname in ["WheelFL", "WheelRL", "WheelFR", "WheelRR"]:
		var w := _find_node(_lod0_root, wname)
		if w == null:
			return false
		wheels.append(w)

	_ensure_damage_anchors()
	_setup_materials(paint_mat)
	_setup_lights(lamp_mat, stop_mat)
	_setup_plates()
	_bound = true
	return true


func get_wheels_ordered() -> Array[Node3D]:
	return wheels


func get_lamps() -> Array[SpotLight3D]:
	return lamps


func update_damage_mounts(panel_name: StringName, surface_index: int, vertices: PackedVector3Array) -> void:
	for mount in _damage_mounts:
		if mount.panel_name != panel_name or mount.surface != surface_index:
			continue
		var offset := Vector3.ZERO
		for i in mount.indices.size():
			offset += (vertices[mount.indices[i]] - mount.original_vertices[i]) * mount.weights[i]
		var local_offset := mount.panel_to_parent * offset
		for i in mount.parts.size():
			mount.parts[i].position = mount.original_positions[i] + local_offset


func reset_damage_mounts() -> void:
	for mount in _damage_mounts:
		for i in mount.parts.size():
			mount.parts[i].position = mount.original_positions[i]


func _bind_damage_mount(panel: MeshInstance3D, parts: Array[Node3D]) -> void:
	if panel == null or panel.mesh == null:
		return
	var anchor := panel.to_local(parts[0].global_position)
	var mount := DamageMount.new()
	mount.panel_name = panel.name
	var best_distance := INF
	for surface in panel.mesh.get_surface_count():
		var material := panel.mesh.surface_get_material(surface)
		if panel.name != &"FrontBumper" and (material == null or not "bodyshell" in material.resource_name.to_lower()):
			continue
		var vertices: PackedVector3Array = panel.mesh.surface_get_arrays(surface)[Mesh.ARRAY_VERTEX]
		var distances := PackedFloat32Array()
		var indices := PackedInt32Array()
		distances.resize(MOUNT_NEIGHBORS)
		distances.fill(INF)
		indices.resize(MOUNT_NEIGHBORS)
		indices.fill(-1)
		for vertex in vertices.size():
			var distance := anchor.distance_squared_to(vertices[vertex])
			if distance >= distances[MOUNT_NEIGHBORS - 1]:
				continue
			for slot in MOUNT_NEIGHBORS:
				if distance >= distances[slot]:
					continue
				for tail in range(MOUNT_NEIGHBORS - 1, slot, -1):
					distances[tail] = distances[tail - 1]
					indices[tail] = indices[tail - 1]
				distances[slot] = distance
				indices[slot] = vertex
				break
		if distances[0] >= best_distance:
			continue
		best_distance = distances[0]
		mount.surface = surface
		mount.indices.clear()
		mount.weights.clear()
		mount.original_vertices.clear()
		var weight_sum := 0.0
		for i in indices.size():
			if indices[i] < 0:
				break
			var weight := 1.0 / maxf(0.0016, distances[i])
			weight_sum += weight
			mount.indices.append(indices[i])
			mount.weights.append(weight)
			mount.original_vertices.append(vertices[indices[i]])
		for i in mount.weights.size():
			mount.weights[i] /= weight_sum
	if mount.indices.is_empty():
		return
	mount.parts = parts
	for part in parts:
		mount.original_positions.append(part.position)
	var parent := parts[0].get_parent_node_3d()
	mount.panel_to_parent = parent.global_basis.inverse() * panel.global_basis
	_damage_mounts.append(mount)


func _find_node(root: Node, target_name: String) -> Node3D:
	if root.name == target_name and root is Node3D:
		return root as Node3D
	var found := root.find_child(target_name, true, false)
	return found as Node3D


func _ensure_damage_anchors() -> void:
	# Якоря для будущих этапов V5 (деформация/навесные зоны) без ломки иерархии.
	var anchors := {
		"HoodAnchor": Vector3(0.0, 0.96, -1.24),
		"FenderLAnchor": Vector3(-0.78, 0.72, -1.12),
		"FenderRAnchor": Vector3(0.78, 0.72, -1.12),
	}
	for aname in anchors:
		if shell.get_node_or_null(aname) == null:
			var marker := Marker3D.new()
			marker.name = aname
			marker.position = anchors[aname]
			shell.add_child(marker)


func _load_optional_texture(stems: Array[String]) -> Texture2D:
	for stem in stems:
		for ext: String in ["png", "jpg", "jpeg", "webp"]:
			var p := TEX_DIR + stem + "." + ext
			if ResourceLoader.exists(p):
				var res := load(p)
				if res is Texture2D:
					return res as Texture2D
	return null


func _setup_materials(paint_mat: StandardMaterial3D) -> void:
	glass_meshes.clear()
	var body_tex_2k := _load_optional_texture(["bodyshell_albedo_2k", "bodyshell_2k", "niva_bodyshell_2k"])
	var int_tex_2k := _load_optional_texture(["interior_albedo_2k", "interior_2k", "niva_interior_2k"])

	# Базовая настройка переданного paint_mat для единого оттенка #9e8b64 (бежевый ВАЗ-21214).
	paint_mat.albedo_color = Color.html(PAINT_HEX)
	paint_mat.metallic = 0.22
	paint_mat.roughness = 0.34
	paint_mat.clearcoat_enabled = true
	paint_mat.clearcoat = 0.68
	paint_mat.clearcoat_roughness = 0.22

	var glass_mat := StandardMaterial3D.new()
	glass_mat.resource_name = "niva_glass_pbr"
	glass_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	glass_mat.albedo_color = Color(0.76, 0.86, 0.90, 0.26)
	glass_mat.roughness = 0.08
	glass_mat.metallic = 0.05
	glass_mat.specular_mode = BaseMaterial3D.SPECULAR_SCHLICK_GGX
	glass_mat.cull_mode = BaseMaterial3D.CULL_DISABLED

	var lens_mat := StandardMaterial3D.new()
	lens_mat.resource_name = "niva_headlamp_lens"
	lens_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	lens_mat.albedo_color = Color(0.95, 0.97, 0.98, 0.28)
	lens_mat.roughness = 0.06
	lens_mat.metallic = 0.1
	lens_mat.cull_mode = BaseMaterial3D.CULL_DISABLED

	var mirror_mat := StandardMaterial3D.new()
	mirror_mat.resource_name = "niva_mirror_pbr"
	mirror_mat.albedo_color = Color(0.86, 0.89, 0.90, 1.0)
	mirror_mat.metallic = 0.92
	mirror_mat.roughness = 0.08

	for node in _lod0_root.find_children("*", "MeshInstance3D", true, false):
		var mi := node as MeshInstance3D
		if mi == null or mi.mesh == null:
			continue
		var nname := mi.name
		if nname.begins_with("Window"):
			mi.material_override = glass_mat
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			glass_meshes.append(mi)
			continue
		if nname.begins_with("HeadlampLens"):
			mi.material_override = lens_mat
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			continue

		for s_idx in mi.mesh.get_surface_count():
			var base_m := mi.mesh.surface_get_material(s_idx)
			if not (base_m is StandardMaterial3D):
				continue
			var src := base_m as StandardMaterial3D
			var mname := src.resource_name.to_lower()
			var dup := src.duplicate() as StandardMaterial3D
			if "bodyshell" in mname:
				dup.metallic = 0.22
				dup.roughness = 0.34
				dup.clearcoat_enabled = true
				dup.clearcoat = 0.68
				dup.clearcoat_roughness = 0.22
				if body_tex_2k != null:
					dup.albedo_texture = body_tex_2k
			elif "interior" in mname and "shell" not in mname:
				dup.roughness = maxf(dup.roughness, 0.78)
				if int_tex_2k != null:
					dup.albedo_texture = int_tex_2k
			elif "glass" in mname:
				mi.set_surface_override_material(s_idx, glass_mat)
				mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				continue
			elif "mirror" in mname:
				mi.set_surface_override_material(s_idx, mirror_mat)
				continue
			elif "accessories" in mname or "chassis" in mname:
				dup.roughness = maxf(dup.roughness, 0.62)
			mi.set_surface_override_material(s_idx, dup)


func _setup_lights(lamp_mat: StandardMaterial3D, stop_mat: StandardMaterial3D) -> void:
	lamps.clear()
	headlamp_emitters.clear()
	stop_emitters.clear()
	var frame := _find_node(shell, "ShellFrame") as MeshInstance3D

	# Отражатели фар — прямые потомки Shell с material_override = lamp_mat,
	# чтобы view.gd::_hit() корректно гасил повреждённую сторону без правки view.gd и PR #35.
	for idx in 2:
		var side := -1.0 if idx == 0 else 1.0
		var suffix := "L" if idx == 0 else "R"

		var emitter := MeshInstance3D.new()
		emitter.name = "HeadlampEmitter" + suffix
		var disc := CylinderMesh.new()
		disc.top_radius = 0.088
		disc.bottom_radius = 0.088
		disc.height = 0.014
		disc.radial_segments = 24
		emitter.mesh = disc
		emitter.rotation.x = PI * 0.5
		emitter.position = Vector3(side * 0.571, 0.690, -1.622)
		emitter.material_override = lamp_mat
		emitter.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		shell.add_child(emitter)
		headlamp_emitters.append(emitter)

		var beam := SpotLight3D.new()
		beam.name = "HeadlampSpot" + suffix
		beam.position = emitter.position + Vector3(0.0, 0.0, -0.055)
		beam.rotation.x = -0.105
		beam.light_color = Color("ffe5b1")
		beam.light_energy = 6.0
		beam.spot_range = 14.0
		beam.spot_angle = 31.0
		shell.add_child(beam)
		lamps.append(beam)

		var stop_mesh := MeshInstance3D.new()
		stop_mesh.name = "TailStopEmitter" + suffix
		var box := BoxMesh.new()
		box.size = Vector3(0.115, 0.075, 0.012)
		stop_mesh.mesh = box
		stop_mesh.position = Vector3(side * 0.470, 0.702, 1.842)
		stop_mesh.material_override = stop_mat
		stop_mesh.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		shell.add_child(stop_mesh)
		stop_emitters.append(stop_mesh)

		var headlamp_parts: Array[Node3D] = [emitter, beam]
		var headlamp := _find_node(shell, "Headlamp" + suffix)
		if headlamp != null:
			headlamp_parts.push_front(headlamp)
		_bind_damage_mount(frame, headlamp_parts)
		var tail_lamp_parts: Array[Node3D] = [stop_mesh]
		var tail_lamp := _find_node(shell, "TailLamp" + suffix)
		if tail_lamp != null:
			tail_lamp_parts.push_front(tail_lamp)
		_bind_damage_mount(frame, tail_lamp_parts)

	boot_light = OmniLight3D.new()
	boot_light.name = "BootLight"
	boot_light.position = Vector3(0.0, 1.399, 1.865)
	boot_light.light_color = Color("ffcd92")
	boot_light.omni_range = 1.67
	boot_light.light_energy = 0.0
	shell.add_child(boot_light)


func _setup_plates() -> void:
	var front_bumper := _find_node(shell, "FrontBumper") as MeshInstance3D
	if front_bumper != null:
		var position_on_bumper := front_bumper.to_local(shell.to_global(Vector3(0.0, 0.508, -1.772)))
		var front_plate := _add_plate(front_bumper, position_on_bumper, false)
		_bind_damage_mount(front_bumper, [front_plate])
	var rear_plate := _add_plate(tailgate, Vector3(0.0, -0.565, 0.420), true)
	rear_plate.rotation.x = -0.38
	_bind_damage_mount(tailgate as MeshInstance3D, [rear_plate])


func _add_plate(parent: Node3D, pos: Vector3, back: bool) -> MeshInstance3D:
	var holder := MeshInstance3D.new()
	holder.name = "PlateBack" if back else "PlateFront"
	var b := BoxMesh.new()
	b.size = Vector3(0.47, 0.106, 0.014)
	holder.mesh = b
	var m := StandardMaterial3D.new()
	m.albedo_color = Color("d6d8cf")
	m.roughness = 0.45
	holder.material_override = m
	holder.position = pos
	parent.add_child(holder)

	var l := Label3D.new()
	l.text = "К 001 ВТ  |  72"
	l.modulate = Color("161c23")
	l.font_size = 58
	l.pixel_size = 0.00105
	l.outline_size = 0
	l.rotation.y = 0.0 if back else PI
	l.position.z = 0.009 if back else -0.009
	holder.add_child(l)
	return holder
