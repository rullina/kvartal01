extends Node3D
## Короткобазный трёхдверный кузов. Локальная передняя ось направлена к -Z.
const VISUAL_SCENE_PATH := "res://scenes/vehicles/niva_visual.tscn"
const VISUAL_GLB_PATH := "res://assets/vehicles/niva/niva_v2.glb"

var visual_rig: Node3D
var uses_glb_model := false
var body := Node3D.new()
var lid := Node3D.new()
var wheels: Array[Node3D] = []
var lamps: Array[SpotLight3D] = []
var paint := StandardMaterial3D.new()
var lamp := StandardMaterial3D.new()
var stop := StandardMaterial3D.new()
var cache := {}
var boot_light := OmniLight3D.new()
const BLACK := "181e23"
const TRIM := "303841"
const METAL := "abb6b5"
const GLASS := "1b303f"

func mat(col: String, metal := 0.0, rough := 0.55, glow := 0.0) -> StandardMaterial3D:
	var id := str([col, metal, rough, glow])
	if cache.has(id): return cache[id]
	var m := StandardMaterial3D.new()
	m.albedo_color = Color.html(col)
	m.metallic = metal
	m.roughness = rough
	if glow > 0:
		m.emission_enabled = true
		m.emission = m.albedo_color
		m.emission_energy_multiplier = glow
	cache[id] = m
	return m

func part(parent: Node3D, shape: Mesh, p: Vector3, finish) -> MeshInstance3D:
	var n := MeshInstance3D.new()
	n.mesh = shape
	n.material_override = mat(finish) if finish is String else finish
	n.position = p
	parent.add_child(n)
	return n

func box(parent: Node3D, pos: Vector3, size: Vector3, finish, tilt := 0.0) -> MeshInstance3D:
	var b := BoxMesh.new()
	b.size = size
	var m := part(parent,b,pos,finish)
	m.rotation.x = tilt
	return m

func disc(parent: Node3D, pos: Vector3, radius: float, depth: float, finish, side := false) -> MeshInstance3D:
	var c := CylinderMesh.new()
	c.top_radius = radius
	c.bottom_radius = radius
	c.height = depth
	c.radial_segments = 32
	c.rings = 1
	var m := part(parent,c,pos,finish)
	if side: m.rotation.z = PI/2
	else: m.rotation.x = PI/2
	return m

func plate(parent: Node3D, p: Vector3, back: bool) -> void:
	box(parent,p,Vector3(0.47,0.106,0.014),"d6d8cf")
	var l := Label3D.new()
	l.text = "К 001 ВТ  |  72"
	l.modulate = Color("161c23")
	l.font_size = 58
	l.pixel_size = 0.00105
	l.outline_size = 0
	l.rotation.y = 0.0 if back else PI
	l.position = p + Vector3(0,0,0.009 if back else -0.009)
	parent.add_child(l)

func _ready() -> void:
	paint = mat("687b59",0.36,0.29)
	paint.clearcoat_enabled = true
	paint.clearcoat = 0.72
	paint.clearcoat_roughness = 0.18
	lamp = mat("ffe5ae",0.1,0.2,4.2)
	stop = mat("ff2e14",0.1,0.2,0.7)
	if not _try_build_visual_rig():
		_build_procedural()

func _try_build_visual_rig() -> bool:
	if not ResourceLoader.exists(VISUAL_GLB_PATH, "PackedScene"):
		return false
	if not ResourceLoader.exists(VISUAL_SCENE_PATH, "PackedScene"):
		return false
	var scene := ResourceLoader.load(VISUAL_SCENE_PATH, "PackedScene") as PackedScene
	if scene == null or not scene.can_instantiate():
		return false
	var rig := scene.instantiate()
	if not rig is Node3D or not rig.has_method("bind_rig") or not rig.has_method("get_wheels_ordered") or not rig.has_method("get_lamps"):
		rig.free()
		return false
	add_child(rig)
	if rig.call("bind_rig", paint, lamp, stop) != true or not _accept_visual_parts(rig):
		rig.free()
		return false
	visual_rig = rig
	uses_glb_model = true
	return true

func _accept_visual_parts(rig: Node3D) -> bool:
	var shell := rig.get("shell") as Node3D
	var tailgate := rig.get("tailgate") as Node3D
	var light := rig.get("boot_light") as OmniLight3D
	var rig_wheels: Variant = rig.call("get_wheels_ordered")
	var rig_lamps: Variant = rig.call("get_lamps")
	if not (shell and tailgate and light):
		return false
	if not (rig_wheels is Array and rig_wheels.size() == 4 and rig_lamps is Array and rig_lamps.size() == 2):
		return false
	for wheel in rig_wheels:
		if not wheel is Node3D:
			return false
	for beam in rig_lamps:
		if not beam is SpotLight3D:
			return false
	body.free()
	lid.free()
	boot_light.free()
	body = shell
	lid = tailgate
	boot_light = light
	wheels.assign(rig_wheels)
	lamps.assign(rig_lamps)
	return true

func _build_procedural() -> void:
	var chrome := mat(METAL,0.72,0.23)
	var glass := mat(GLASS,0.45,0.14)
	add_child(body)
	body.name = "Shell"
	box(body,Vector3(0,0.53,0),Vector3(1.47,0.26,3.42),BLACK)
	box(body,Vector3(0,0.78,-0.38),Vector3(1.64,0.39,2.69),paint)
	box(body,Vector3(0,0.95,-1.27),Vector3(1.59,0.098,0.96),paint,-0.045)
	box(body,Vector3(0,1.51,0.41),Vector3(1.54,0.095,2.46),paint)
	box(body,Vector3(0,1.56,0.4),Vector3(1.40,0.038,2.3),paint)
	box(body,Vector3(0,1.232,-0.955),Vector3(1.50,0.619,0.044),glass,0.554)
	box(body,Vector3(0,1.23,0.73),Vector3(1.51,0.49,0.12),BLACK)
	box(body,Vector3(0,0.758,-1.752),Vector3(1.61,0.395,0.07),BLACK)
	for i in 7:
		box(body,Vector3(0,0.655+i*0.032,-1.798),Vector3(0.93,0.013,0.024),TRIM)
	box(body,Vector3(0,0.756,-1.816),Vector3(0.089,0.07,0.018),chrome)
	for s: float in [-1,1]:
		box(body,Vector3(0.79*s,0.55,0),Vector3(0.11,0.28,1.47),paint)
		box(body,Vector3(0.78*s,0.398,0),Vector3(0.127,0.075,1.49),BLACK)
		box(body,Vector3(0.753*s,0.756,1.325),Vector3(0.13,0.44,0.89),paint)
		box(body,Vector3(0.769*s,1.219,-0.959),Vector3(0.071,0.668,0.075),paint,0.55)
		box(body,Vector3(0.767*s,1.22,0.19),Vector3(0.065,0.51,0.12),paint)
		box(body,Vector3(0.765*s,1.221,1.545),Vector3(0.1,0.56,0.26),paint,-0.24)
		box(body,Vector3(0.755*s,1.223,0.82),Vector3(0.036,0.5,1.29),glass)
		# Трапеция бокового стекла между стойками.
		var side_glass := ImmediateMesh.new()
		side_glass.surface_begin(Mesh.PRIMITIVE_TRIANGLES)
		var corners := [Vector3(s*0.755,0.969,-1.11),Vector3(s*0.755,1.48,-0.79),Vector3(s*0.755,1.48,0.17),Vector3(s*0.755,0.969,0.17)]
		for k in [0,1,2,0,2,3]:
			side_glass.surface_set_normal(Vector3(s,0,0))
			side_glass.surface_add_vertex(corners[k])
		side_glass.surface_end()
		glass.cull_mode = BaseMaterial3D.CULL_DISABLED
		part(body,side_glass,Vector3.ZERO,glass)
		box(body,Vector3(s*0.778,1.22,-0.73),Vector3(0.03,0.52,0.035),BLACK)
		box(body,Vector3(s*0.817,0.971,0.01),Vector3(0.042,0.04,3.47),TRIM)
		box(body,Vector3(s*0.825,0.69,0.01),Vector3(0.026,0.046,3.48),BLACK)
		for seam in [-0.72,0.41]:
			box(body,Vector3(s*0.826,0.765,seam),Vector3(0.012,0.375,0.015),TRIM)
		box(body,Vector3(s*0.839,0.9,0.23),Vector3(0.043,0.039,0.16),BLACK)
		box(body,Vector3(s*0.847,1.04,-0.83),Vector3(0.21,0.034,0.04),TRIM)
		box(body,Vector3(s*0.963,1.09,-0.83),Vector3(0.16,0.12,0.08),BLACK)
		box(body,Vector3(s*0.963,1.09,-0.787),Vector3(0.14,0.098,0.012),chrome)
		for z: float in [-1.1,1.1]:
			var w := Node3D.new()
			add_child(w)
			wheels.append(w)
			w.position = Vector3(s*0.738,0.35,z)
			disc(w,Vector3.ZERO,0.349,0.214,"111519",true)
			disc(w,Vector3(s*0.11,0,0),0.304,0.015,BLACK,true)
			disc(w,Vector3(s*0.124,0,0),0.2,0.022,chrome,true)
			disc(w,Vector3(s*0.138,0,0),0.073,0.024,TRIM,true)
			for i in 8:
				var a := TAU*i/8
				disc(w,Vector3(s*0.138,0.145*sin(a),0.145*cos(a)),0.031,0.009,BLACK,true)
			for i in 13:
				var a := PI*i/12
				box(body,Vector3(s*0.821,0.348+0.39*sin(a),z+0.39*cos(a)),Vector3(0.1,0.108,0.06),TRIM,-a)
		disc(body,Vector3(s*0.606,0.747,-1.801),0.133,0.06,chrome)
		disc(body,Vector3(s*0.606,0.747,-1.836),0.106,0.015,lamp)
		box(body,Vector3(s*0.64,0.925,-1.796),Vector3(0.212,0.058,0.036),mat("ffa53b",0,0.4,1.0))
		var beam := SpotLight3D.new()
		beam.position = Vector3(s*0.603,0.765,-1.86)
		beam.rotation.x = -0.105
		beam.light_color = Color("ffe5b1")
		beam.light_energy = 6
		beam.spot_range = 14
		beam.spot_angle = 31
		body.add_child(beam)
		lamps.append(beam)
		box(body,Vector3(s*0.726,0.789,1.78),Vector3(0.173,0.364,0.07),BLACK)
		for j in 3:
			box(body,Vector3(s*0.726,0.688+j*0.104,1.82),Vector3(0.135,0.091,0.024),[chrome,stop,mat("d87524")][j])
	for z: float in [-1.81,1.799]:
		box(body,Vector3(0,0.478,z),Vector3(1.767,0.119,0.14),chrome)
		for s: float in [-1,1]:
			box(body,Vector3(s*0.772,0.478,z),Vector3(0.247,0.135,0.157),BLACK)
	plate(body,Vector3(0,0.482,-1.89),false)
	body.add_child(lid)
	lid.name = "Tailgate"
	lid.position = Vector3(0,1.502,1.64)
	box(lid,Vector3(0,-0.27,0.063),Vector3(1.375,0.566,0.057),glass,-0.24)
	box(lid,Vector3(0,-0.695,0.134),Vector3(1.28,0.408,0.062),paint)
	box(lid,Vector3(0,-0.543,0.179),Vector3(1.27,0.051,0.025),BLACK)
	plate(lid,Vector3(0,-0.703,0.179),true)
	_detail(chrome)
	_cargo()

func _cargo() -> void:
	box(body,Vector3(0,0.595,1.24),Vector3(1.39,0.096,1.0),BLACK)
	box(body,Vector3(0,0.818,1.016),Vector3(1.27,0.34,0.358),"373f42")
	box(body,Vector3(0,1.008,1.016),Vector3(1.29,0.04,0.37),BLACK)
	box(body,Vector3(0,0.661,1.482),Vector3(1.28,0.02,0.389),BLACK)
	boot_light.position = Vector3(0,1.399,1.865)
	boot_light.light_color = Color("ffcd92")
	boot_light.omni_range = 1.67
	boot_light.light_energy = 0
	body.add_child(boot_light)

func drive(distance: float, speed: float, brake: float) -> void:
	for w in wheels: w.rotation.x = -distance/0.349
	body.position.y = 0.008*sin(distance*3.3)*speed
	body.rotation.x = -brake*0.031
	stop.emission_energy_multiplier = 0.7+2.3*brake

func open_boot(amount: float) -> void:
	lid.rotation.x = -1.755*amount
	boot_light.light_energy = 1.45*amount

func _detail(chrome: StandardMaterial3D) -> void:
	# Дождевые желобки, молдинги и дворники.
	for s: float in [-1,1]:
		box(body,Vector3(s*0.777,1.509,0.41),Vector3(0.023,0.025,2.45),chrome)
		box(body,Vector3(s*0.79,1.445,0.71),Vector3(0.024,0.018,1.35),BLACK)
		box(body,Vector3(s*0.841,0.708,0),Vector3(0.011,0.009,3.42),chrome)
		box(body,Vector3(s*0.38,1.015,-1.125),Vector3(0.61,0.019,0.022),BLACK).rotation.z = -0.09
		box(body,Vector3(s*0.31,0.997,-1.139),Vector3(0.32,0.014,0.019),TRIM).rotation.z = 0.14
		box(body,Vector3(s*0.743,0.254,1.47),Vector3(0.205,0.273,0.028),BLACK,-0.13)
		for x in 5:
			box(body,Vector3(s*0.606+(x-2)*0.033,0.747,-1.846),Vector3(0.005,0.19-absf(x-2)*0.022,0.005),chrome)
	for w in wheels:
		var side := signf(w.position.x)
		var rim := TorusMesh.new()
		rim.inner_radius = 0.182
		rim.outer_radius = 0.21
		part(w,rim,Vector3(side*0.134,0,0),chrome).rotation.z = PI/2
		# Рисунок протектора за один вызов отрисовки на колесо.
		var tread := MultiMesh.new()
		tread.transform_format = MultiMesh.TRANSFORM_3D
		var block := BoxMesh.new()
		block.size = Vector3(0.099,0.014,0.037)
		block.material = mat("202325",0.0,0.85)
		tread.mesh = block
		tread.instance_count = 80
		for i in 80:
			var a := TAU * floorf(i/2.0) / 40.0
			var row := -1.0 if i%2 else 1.0
			var rot := Basis(Vector3.RIGHT,a)
			tread.set_instance_transform(i,Transform3D(rot * Basis(Vector3.UP,row*0.21),rot * Vector3(row*0.052,0.349,0)))
		var tyre := MultiMeshInstance3D.new()
		tyre.multimesh = tread
		w.add_child(tyre)
	box(lid,Vector3(0,-0.48,0.159),Vector3(1.31,0.025,0.028),BLACK).rotation.z = 0.06
	box(lid,Vector3(0,-0.592,0.185),Vector3(0.24,0.04,0.037),TRIM)
	box(lid,Vector3(0,-0.036,0.056),Vector3(0.34,0.034,0.018),stop)

func load_rack() -> void:
	# Используем только геометрию, без рук, управления и эффектов от первого лица.
	var types := [preload("res://scripts/weapons/rifle.gd"),preload("res://scripts/weapons/mg.gd"),preload("res://scripts/weapons/rpg.gd")]
	for side: float in [-1,1]:
		box(body,Vector3(side*0.53,0.95,1.23),Vector3(0.04,0.59,0.055),TRIM)
	for i in 3:
		var prop: Node3D = types[i].new()
		var mount := Node3D.new()
		body.add_child(mount)
		prop.model = mount
		prop.build_model()
		prop.free()
		mount.rotation.y = PI/2 if i%2 else -PI/2
		mount.scale = Vector3.ONE * 0.84
		mount.position = Vector3(0.29 if i%2 else -0.29,0.8+0.205*i,1.56-0.145*i)
		box(body,Vector3(0,mount.position.y-0.105,mount.position.z),Vector3(1.24,0.025,0.235),TRIM)

func park() -> void:
	var obstacle := StaticBody3D.new()
	obstacle.set_meta("surface","metal")
	var collider := CollisionShape3D.new()
	var bounds := BoxShape3D.new()
	bounds.size = Vector3(1.68,1.48,3.65)
	collider.shape = bounds
	collider.position.y = 0.78
	obstacle.add_child(collider)
	add_child(obstacle)
