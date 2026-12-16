extends Node3D
## Салон ВАЗ-21214 (этап V3): привязка к реальному InteriorRig из niva_v2.glb
## с сохранением автоматического процедурного fallback при отсутствии GLB.

const GLB_DRIVER_EYE := Vector3(-0.411, 1.215, 0.065)
const LEGACY_DRIVER_EYE := Vector3(-0.365, 1.279, -0.115)
const STEER_AXIS := Vector3(0.0, 0.573, 0.819)
const NEEDLE_AXIS := Vector3(0.0, 0.342, 0.940)

var steering: Node3D
var needles: Array[Node3D] = []
var exterior: Array[MeshInstance3D] = []

var uses_glb_interior := false
var driver_eye := LEGACY_DRIVER_EYE
var gear_lever: Node3D
var handbrake_lever: Node3D
var dash_light: OmniLight3D

var _steering_base_basis := Basis.IDENTITY
var _needle_base_bases: Array[Basis] = []
var _gear_base_basis := Basis.IDENTITY
var _handbrake_base_basis := Basis.IDENTITY
var _needle_mat: StandardMaterial3D
var _dial_glow_mat: StandardMaterial3D


func build(model) -> void:
	if model != null and model.get("uses_glb_model") == true:
		if _bind_glb_interior(model):
			return
	_build_procedural(model)


func _bind_glb_interior(model) -> bool:
	var body_node: Node3D = model.get("body") as Node3D
	if body_node == null:
		return false
	var rig := body_node.find_child("InteriorRig", true, false) as Node3D
	if rig == null:
		return false

	var sw := rig.find_child("SteeringWheel", true, false) as Node3D
	var n1 := rig.find_child("GaugeNeedle1", true, false) as Node3D
	var n2 := rig.find_child("GaugeNeedle2", true, false) as Node3D
	if sw == null or n1 == null or n2 == null:
		return false

	uses_glb_interior = true
	driver_eye = GLB_DRIVER_EYE
	exterior.clear() # В V3 стёкла реально прозрачные — наружную геометрию не скрываем.

	steering = sw
	_steering_base_basis = sw.basis

	needles = [n1, n2]
	_needle_base_bases = [n1.basis, n2.basis]

	gear_lever = rig.find_child("GearLever", true, false) as Node3D
	if gear_lever != null:
		_gear_base_basis = gear_lever.basis

	handbrake_lever = rig.find_child("HandbrakeLever", true, false) as Node3D
	if handbrake_lever != null:
		_handbrake_base_basis = handbrake_lever.basis

	_setup_glb_instruments(rig, n1, n2)
	return true


func _setup_glb_instruments(rig: Node3D, n1: Node3D, n2: Node3D) -> void:
	# Делаем стрелки приборов читаемыми днём и ночью.
	_needle_mat = StandardMaterial3D.new()
	_needle_mat.resource_name = "niva_needle_glow"
	_needle_mat.albedo_color = Color("fa5124")
	_needle_mat.roughness = 0.35
	_needle_mat.emission_enabled = true
	_needle_mat.emission = Color("ff5a2a")
	_needle_mat.emission_energy_multiplier = 0.9

	for n in [n1, n2]:
		if n is MeshInstance3D:
			(n as MeshInstance3D).material_override = _needle_mat

	# Читаемые шкалы тахометра (слева) и спидометра (справа) сразу за стрелками.
	_dial_glow_mat = StandardMaterial3D.new()
	_dial_glow_mat.albedo_color = Color("aad5a1")
	_dial_glow_mat.roughness = 0.5
	_dial_glow_mat.emission_enabled = true
	_dial_glow_mat.emission = Color("9fd696")
	_dial_glow_mat.emission_energy_multiplier = 0.45

	var face_mat := StandardMaterial3D.new()
	face_mat.albedo_color = Color("101618")
	face_mat.roughness = 0.72

	var dial_nodes := [n1, n2]
	for idx in 2:
		var needle_node: Node3D = dial_nodes[idx]
		var dial := Node3D.new()
		dial.name = "DialOverlay" + str(idx + 1)
		dial.position = needle_node.position + Vector3(0.0, -0.002, -0.005)
		dial.rotation.x = -0.348 # Совпадает с наклоном NEEDLE_AXIS (~20°)
		rig.add_child(dial)

		var bg := MeshInstance3D.new()
		var disc := CylinderMesh.new()
		disc.top_radius = 0.037
		disc.bottom_radius = 0.037
		disc.height = 0.002
		disc.radial_segments = 24
		bg.mesh = disc
		bg.rotation.x = PI * 0.5
		bg.material_override = face_mat
		bg.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		dial.add_child(bg)

		for j in 13:
			var a := 2.18 - j * 4.36 / 12.0
			var tick := MeshInstance3D.new()
			var b := BoxMesh.new()
			b.size = Vector3(0.0014, 0.006 if j % 2 == 0 else 0.0035, 0.001)
			tick.mesh = b
			tick.position = Vector3(-sin(a) * 0.030, cos(a) * 0.030, 0.002)
			tick.rotation.z = a
			tick.material_override = _dial_glow_mat
			tick.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			dial.add_child(tick)

		for j in 7:
			var a := 2.18 - j * 4.36 / 6.0
			var digit := Label3D.new()
			digit.text = str(j if idx == 0 else j * 30)
			digit.pixel_size = 0.00024
			digit.font_size = 24
			digit.outline_size = 0
			digit.modulate = Color("c5d4b0")
			digit.position = Vector3(-sin(a) * 0.020, cos(a) * 0.020, 0.0025)
			dial.add_child(digit)

	# Мягкая подсветка приборного щитка в тёмное время суток.
	dash_light = OmniLight3D.new()
	dash_light.name = "CabinDashLight"
	dash_light.position = Vector3(-0.411, 1.07, -0.32)
	dash_light.light_color = Color("b8d8a8")
	dash_light.omni_range = 0.65
	dash_light.light_energy = 0.0
	rig.add_child(dash_light)


func set_backlight(on: bool) -> void:
	if dash_light != null:
		dash_light.light_energy = 0.32 if on else 0.0
	if _dial_glow_mat != null:
		_dial_glow_mat.emission_energy_multiplier = 0.85 if on else 0.2
	if _needle_mat != null:
		_needle_mat.emission_energy_multiplier = 1.25 if on else 0.35


func interior(on: bool) -> void:
	if uses_glb_interior:
		# Реальный салон и прозрачные стёкла всегда видны снаружи и изнутри.
		visible = true
		return
	visible = on
	for pane in exterior:
		pane.visible = not on


func update(car) -> void:
	if car == null:
		return
	var rpm_ratio := clampf(float(car.rpm) / 6000.0, 0.0, 1.0)
	var spd_ratio := clampf(absf(float(car.speed)) * 3.6 / 180.0, 0.0, 1.0)

	if uses_glb_interior:
		var steer_axis := STEER_AXIS.normalized()
		steering.basis = _steering_base_basis * Basis(steer_axis, float(car.steer) * 9.2)

		var needle_axis := NEEDLE_AXIS.normalized()
		if needles.size() >= 2:
			needles[0].basis = _needle_base_bases[0] * Basis(needle_axis, 2.18 - 4.36 * rpm_ratio)
			needles[1].basis = _needle_base_bases[1] * Basis(needle_axis, 2.18 - 4.36 * spd_ratio)

		if gear_lever != null:
			var g := int(car.gear)
			var target_rot := Vector3.ZERO
			if g < 0:
				target_rot = Vector3(0.18, 0.0, -0.14)
			elif g > 0:
				target_rot = Vector3(-0.14, 0.0, 0.08)
			gear_lever.basis = _gear_base_basis * Basis.from_euler(target_rot)

		if handbrake_lever != null:
			var hb_angle := 0.36 if bool(car.hand) else 0.0
			handbrake_lever.basis = _handbrake_base_basis * Basis(Vector3.RIGHT, hb_angle)
		return

	steering.rotation.z = float(car.steer) * 9.2
	needles[0].rotation.z = 2.18 - 4.36 * rpm_ratio
	needles[1].rotation.z = 2.18 - 4.36 * spd_ratio


func _build_procedural(model) -> void:
	uses_glb_interior = false
	driver_eye = LEGACY_DRIVER_EYE
	for mesh in model.body.find_children("*","MeshInstance3D",true,false):
		if mesh.material_override == model.mat(model.GLASS,0.45,0.14): exterior.append(mesh)
		# Сплошная наружная оболочка на высоте подоконника перекрывает обод.
		if mesh.material_override == model.paint and mesh.mesh is BoxMesh and mesh.mesh.size.z > 2.5 and mesh.position.y<1:
			exterior.append(mesh)
	var vinyl = model.mat("27292a",0.03,0.82)
	var trim = model.mat("424345",0.2,0.52)
	var ink = model.mat("121416",0.1,0.9)
	model.box(self,Vector3(0,0.844,-0.827),Vector3(1.47,0.31,0.4),vinyl)
	model.box(self,Vector3(0,0.681,-0.27),Vector3(1.49,0.045,1.39),ink)
	model.box(self,Vector3(0.0,0.824,-0.614),Vector3(0.297,0.32,0.064),ink,-0.12)
	model.box(self,Vector3(0.435,0.902,-0.62),Vector3(0.513,0.123,0.02),trim)
	model.box(self,Vector3(0.435,0.902,-0.605),Vector3(0.494,0.112,0.018),vinyl)
	model.box(self,Vector3(0.435,0.926,-0.592),Vector3(0.112,0.022,0.014),ink)
	for i in 5:
		var x := (i-2)*0.048
		model.box(self,Vector3(x,0.934,-0.567),Vector3(0.034,0.05,0.028),trim,0.14)
		model.box(self,Vector3(x,0.944,-0.548),Vector3(0.014,0.006,0.004),model.mat("d99247" if i==2 else "a8af99",0,0.7,0.42))
	for i in 3:
		model.disc(self,Vector3((i-1)*0.084,0.86,-0.565),0.029,0.046,trim)
	model.box(self,Vector3(0,1.006,-0.875),Vector3(1.47,0.14,0.36),"242629")
	model.box(self,Vector3(-0.365,1.107,-0.79),Vector3(0.49,0.11,0.22),"17191b")
	for s in [-1,1]:
		model.box(self,Vector3(0.728*s,0.774,-0.12),Vector3(0.043,0.41,1.72),vinyl)
		model.box(self,Vector3(0.714*s,0.9,-0.23),Vector3(0.068,0.22,1.31),"252729")
		model.box(self,Vector3(0.66*s,0.969,-0.2),Vector3(0.065,0.036,0.24),"393d3e")
		model.box(self,Vector3(0.365*s,1.03,0.16),Vector3(0.49,0.57,0.14),"323135",0.13)
		model.box(self,Vector3(0.365*s,1.337,0.21),Vector3(0.27,0.16,0.12),"282729")
		var dial := Node3D.new()
		add_child(dial)
		dial.position = Vector3(-0.365+s*0.102,1.082,-0.667)
		dial.rotation.x = -0.29
		model.disc(dial,Vector3.ZERO,0.082,0.026,"46494b")
		model.disc(dial,Vector3(0,0,0.014),0.076,0.01,"101718")
		for j in 25:
			var a := 2.18-j*4.36/24
			var tick: MeshInstance3D = model.box(dial,Vector3(-sin(a)*0.064,cos(a)*0.064,0.021),
				Vector3(0.002,0.012 if j%4==0 else 0.006,0.002),model.mat("aad5a1",0,0.5,0.7))
			tick.rotation.z = a
		for j in 7:
			var a := 2.18-j*4.36/6
			var digit := Label3D.new()
			digit.text = str(j if s < 0 else j*30)
			digit.pixel_size = 0.00046
			digit.font_size = 23
			digit.outline_size = 0
			digit.modulate = Color("c1caa7")
			digit.position = Vector3(-sin(a)*0.044,cos(a)*0.044,0.022)
			dial.add_child(digit)
		var needle := Node3D.new()
		dial.add_child(needle)
		needles.append(needle)
		model.box(needle,Vector3(0,0.031,0.024),Vector3(0.003,0.062,0.003),model.mat("fa5124",0,0.4,1))
		model.disc(dial,Vector3(0,0,0.024),0.012,0.01,"17181a")
	var column := Node3D.new()
	column.position = Vector3(-0.365,1.035,-0.502)
	column.rotation.x = -0.44
	add_child(column)
	steering = Node3D.new()
	column.add_child(steering)
	var rim := TorusMesh.new()
	rim.inner_radius = 0.156
	rim.outer_radius = 0.178
	model.part(steering,rim,Vector3.ZERO,"171819").rotation.x = PI/2
	model.box(steering,Vector3.ZERO,Vector3(0.334,0.036,0.031),"202123")
	model.disc(column,Vector3(0,0,-0.094),0.045,0.16,"272929")
	model.box(column,Vector3(-0.111,0,-0.074),Vector3(0.205,0.012,0.012),ink)
	model.box(column,Vector3(-0.2,0,-0.074),Vector3(0.06,0.023,0.025),ink)
	model.box(steering,Vector3.ZERO,Vector3(0.13,0.069,0.047),"36373a")
	model.box(steering,Vector3(0,0,0.025),Vector3(0.035,0.014,0.003),"9d9b8e")
	for i in 7:
		model.box(self,Vector3(0,1.012+i*0.007,-0.685),Vector3(0.238,0.004,0.023),"111619")
