extends Node3D
const Car = preload("chassis.gd")
var car: Car
var model
var cam := Camera3D.new()
var cabin := preload("cabin.gd").new()
var damage := preload("../niva/damage.gd").new()
var effects := preload("../niva/effects.gd").new()
var sound := preload("sound.gd").new()
var reverse := StandardMaterial3D.new()
var inside := false
var driving := false
var look := Vector2.ZERO
var idle := 0.0
var rear_view := false
var yaw := 0.0
var arm := 5.5
var shake := Vector3.ZERO
var probe := PhysicsShapeQueryParameters3D.new()
var dust: Array[CPUParticles3D] = []
var tracks: Array[MeshInstance3D] = []
var trail := PackedVector3Array()
var cursor := 0

func setup(chassis: Car, skin: Node3D) -> void:
	car = chassis
	model = skin
	add_child(cam)
	cam.top_level = true
	cam.near = 0.035
	cam.far = 1100
	cam.current = false
	var sphere := SphereShape3D.new()
	sphere.radius = 0.21
	probe.shape = sphere
	probe.collision_mask = 1|4
	probe.exclude = [car.get_rid()]
	add_child(cabin)
	cabin.build(model)
	cabin.interior(false)
	add_child(damage)
	damage.setup(car, model)
	add_child(effects)
	effects.setup(car, model)
	add_child(sound)
	sound.setup(car, damage)
	car.impact.connect(_hit, CONNECT_DEFERRED)
	reverse.albedo_color = Color("cdd2cd")
	reverse.emission = Color("f4fff5")
	var rev_pos := Vector3(0.470, 0.640, 1.842) if model.get("uses_glb_model") == true else Vector3(0.726, 0.688, 1.836)
	var rev_size := Vector3(0.095, 0.055, 0.010) if model.get("uses_glb_model") == true else Vector3(0.128, 0.085, 0.009)
	for side: int in [-1, 1]:
		var pos := Vector3(side * rev_pos.x, rev_pos.y, rev_pos.z)
		var lamp := model.body.find_child("TailLampL" if side < 0 else "TailLampR", true, false) as Node3D
		if lamp != null:
			model.box(lamp, lamp.to_local(model.to_global(pos)), rev_size, reverse)
		else:
			model.box(self, pos, rev_size, reverse)
	for i in 4:
		var p := CPUParticles3D.new()
		p.emitting = false
		p.amount = 16
		p.lifetime = 0.54
		p.direction = Vector3.UP
		p.spread = 65
		p.gravity = Vector3.DOWN*0.9
		p.initial_velocity_min = 0.4
		p.initial_velocity_max = 1.1
		p.scale_amount_min = 0.04
		p.scale_amount_max = 0.13
		var cloud := SphereMesh.new()
		cloud.radial_segments = 6
		cloud.rings = 3
		var mat := StandardMaterial3D.new()
		mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		mat.albedo_color = Color(0.4,0.31,0.22,0.26)
		cloud.material = mat
		p.mesh = cloud
		add_child(p)
		dust.append(p)
		trail.append(Vector3.INF)
	for mesh in model.find_children("*","GeometryInstance3D",true,false):
		if mesh.visibility_range_end <= 0.0:
			mesh.visibility_range_end = 105 if mesh is MultiMeshInstance3D else 240
			mesh.visibility_range_end_margin = 8
	_lights()
	set_process(false)

func _lights() -> void:
	for beam in model.lamps: beam.visible = driving and beam.light_energy > 0
	model.lamp.emission_energy_multiplier = 4.2 if driving else 0.0
	model.stop.emission_energy_multiplier = (0.5+3.5*car.brake) if driving else 0
	reverse.emission_enabled = driving and car.gear<0
	reverse.emission_energy_multiplier = 3 if reverse.emission_enabled else 0
	cabin.set_backlight(driving)

func active(on: bool, side := 1.0) -> void:
	driving = on
	sound.active(on, side)
	_lights()
	if on:
		set_process(true)
		yaw = car.global_rotation.y
		look = Vector2.ZERO
		_camera(0.0)
		cam.current = true
	else:
		if inside: toggle()
		for p in dust: p.emitting = false

func toggle() -> void:
	inside = not inside
	cabin.interior(inside and not rear_view)
	look = Vector2.ZERO
	yaw = car.global_rotation.y

func orbit(motion: Vector2) -> void:
	look -= motion*0.003
	look.y = clampf(look.y,-0.78,0.45)
	look.x = clampf(look.x,-1.52,1.52) if inside else wrapf(look.x,-PI,PI)
	idle = 1.25

func _hit(point: Vector3, normal: Vector3, impulse: float, slide: float) -> void:
	# Гасим только ближнюю фару. У обеих линз изначально один материал.
	if impulse/car.mass >= 2.2 and absf(normal.dot(car.global_basis.y)) < 0.7:
		for beam: SpotLight3D in model.lamps:
			if beam.light_energy <= 0 or beam.global_position.distance_to(point) > 0.55: continue
			beam.light_energy = 0
			for part in model.body.get_children():
				if part is MeshInstance3D and part.material_override == model.lamp and part.position.x*beam.position.x > 0:
					part.material_override = model.mat("353b3d",0.1,0.55)
			break
	damage.apply_impact(point, normal, impulse, slide)
	effects.on_impact(point, normal, impulse, slide)
	shake = normal*minf(0.17,impulse/car.mass*0.026) if Settings.shake else Vector3.ZERO

func _camera(dt: float) -> void:
	idle -= dt
	if idle <= 0: look = look.lerp(Vector2.ZERO,1-exp(-dt*3.2))
	shake = shake*exp(-dt*13) if Settings.shake else Vector3.ZERO
	var rear := Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT)
	if rear != rear_view:
		rear_view = rear
		cabin.interior(inside and not rear)
	if inside and not rear:
		cam.fov = 72
		cam.global_transform = car.global_transform*Transform3D(
			Basis.from_euler(Vector3(look.y-0.125,look.x,0)),cabin.driver_eye)
		cam.global_position += shake*0.2
		return
	yaw = lerp_angle(yaw,car.global_rotation.y,1-exp(-dt*5.5))
	var pivot := car.global_position+Vector3.UP*1.26
	var direction := Basis.from_euler(Vector3(look.y-0.25,yaw+look.x+(PI if rear else 0.0),0))
	var length := 5.5+minf(1.35,absf(car.speed)*0.07)
	probe.transform = Transform3D(Basis.IDENTITY,pivot)
	probe.motion = direction.z*length+shake
	var fraction := get_world_3d().direct_space_state.cast_motion(probe)[0]
	var safe := maxf(0.01,length*fraction-0.04)
	arm = minf(safe,lerpf(arm,safe,1-exp(-dt*6)))
	cam.global_position = pivot+probe.motion*(arm/length)
	cam.global_basis = direction
	cam.fov = 65+minf(8,absf(car.speed)*0.4)

func _mark(i: int, w: Car.Wheel) -> void:
	if not w.touching or (w.slip<0.24 and w.surface<2) or absf(car.speed)<1.1:
		trail[i] = Vector3.INF
		return
	var prev := trail[i]
	if not prev.is_finite() or prev.distance_to(w.point)>2:
		trail[i] = w.point
		return
	var delta := w.point-prev
	if delta.length()<0.22: return
	if cursor == tracks.size():
		var mark := MeshInstance3D.new()
		mark.mesh = PlaneMesh.new()
		mark.material_override = model.mat("292928",0,0.95)
		mark.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		mark.visibility_range_end = 60
		add_child(mark)
		mark.top_level = true
		tracks.append(mark)
	var strip := tracks[cursor]
	strip.global_transform = Transform3D(Basis.looking_at(delta,w.normal), (prev+w.point)*0.5+w.normal*0.046)
	strip.mesh.size = Vector2(0.155,delta.length()+0.03)
	trail[i] = w.point
	cursor = (cursor+1)%160

func _process(dt: float) -> void:
	for i in 4:
		var w := car.wheels[i]
		var wheel: Node3D = model.wheels[i]
		wheel.position = w.hub+Vector3.UP*w.travel
		wheel.basis = Basis(Vector3.UP,w.angle)*Basis(Vector3.RIGHT,w.spin)
		dust[i].global_position = w.point
		dust[i].emitting = driving and w.touching and w.surface>=2 and absf(car.speed)>4
		_mark(i,w)
	_lights()
	damage.update(dt, absf(car.speed))
	effects.update(dt, absf(car.speed))
	if driving:
		if inside or cabin.uses_glb_interior:
			cabin.update(car)
		_camera(dt)
		sound.update(inside and not rear_view)
	elif car.freeze: set_process(false)
