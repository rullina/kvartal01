extends Node3D
## Один пул на сцену. Лучи ставят отпечатки, частицы не участвуют в физике.
const Gore := preload("res://scripts/actors/gore.gd")
const MAX_MARKS := 128
const MAX_JETS := 10
const MAX_PENDING := 32
const RAYS_PER_STEP := 6
var jets: Array[CPUParticles3D] = []
var marks: Array[Decal] = []
var pending: Array[Vector3] = []
var patterns: Array[Texture2D] = []
var cursor := 0
var rng := RandomNumberGenerator.new()
var ceiling_hits := 0
var wall_hits := 0

func _ready() -> void:
	for i in 3:
		patterns.append(_pattern(271+i))
	var material := StandardMaterial3D.new()
	material.albedo_color = Color("970d18")
	material.roughness = 0.26
	var drop := SphereMesh.new()
	drop.radius = 0.016
	drop.height = 0.046
	drop.radial_segments = 5
	drop.rings = 2
	drop.material = material
	for i in MAX_JETS:
		var jet := CPUParticles3D.new()
		jet.emitting = false
		jet.one_shot = true
		jet.amount = 78
		jet.lifetime = 0.92
		jet.explosiveness = 0.68
		jet.spread = 19
		jet.initial_velocity_min = 3.2
		jet.initial_velocity_max = 8.1
		jet.gravity = Vector3.DOWN*12.0
		jet.scale_amount_min = 0.35
		jet.scale_amount_max = 1.65
		jet.particle_flag_align_y = true
		jet.mesh = drop
		jet.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(jet)
		jets.append(jet)
	set_physics_process(false)

func burst(point: Vector3, velocity: Vector3) -> void:
	var camera := get_viewport().get_camera_3d()
	if camera and camera.global_position.distance_squared_to(point) > 900: return
	var along := velocity.normalized()
	var jet := jets[cursor%MAX_JETS]
	cursor += 1
	jet.global_position = point
	jet.direction = (along*0.52+Vector3.UP).normalized()
	jet.restart()
	jet.emitting = true
	var spread := Vector3(rng.randf_range(-0.42,0.42),0,rng.randf_range(-0.42,0.42))
	var forward := Vector3(along.x,0,along.z).normalized()
	if forward.is_zero_approx(): forward = Vector3.FORWARD
	for dir: Vector3 in [forward+Vector3.UP*0.16,Vector3.UP+spread,forward+spread+Vector3.DOWN*0.35,-forward+spread]:
		if pending.size() >= MAX_PENDING*2: break
		pending.append(point)
		pending.append(point+dir.normalized()*8.0)
	set_physics_process(true)

func _physics_process(_dt: float) -> void:
	var space := get_world_3d().direct_space_state
	for i in mini(RAYS_PER_STEP,pending.size()>>1):
		var from := pending[0]
		var to := pending[1]
		pending.remove_at(0)
		pending.remove_at(0)
		var result := space.intersect_ray(PhysicsRayQueryParameters3D.create(from,to,1))
		if result.is_empty(): continue
		var normal: Vector3 = result.normal
		if normal.y < -0.8: ceiling_hits += 1
		if absf(normal.y) < 0.2: wall_hits += 1
		var mark: Decal
		if marks.size() == MAX_MARKS:
			mark = marks.pop_front()
		if not is_instance_valid(mark):
			mark = Decal.new()
			mark.cull_mask = Gore.WORLD_LAYER
			mark.distance_fade_enabled = true
			mark.distance_fade_begin = 17
			mark.distance_fade_length = 9
			mark.normal_fade = 0.6
			add_child(mark)
		marks.append(mark)
		var host: Node3D = result.collider
		if mark.get_parent() != host: mark.reparent(host,false)
		mark.texture_albedo = patterns[rng.randi_range(0,2)]
		var span := rng.randf_range(0.56,1.48)
		mark.size = Vector3(span,0.078,span*rng.randf_range(0.84,1.35))
		var axes := Gore._basis_up(normal).rotated(normal,rng.randf_range(0,TAU))
		mark.global_transform = Transform3D(axes,result.position)
	if pending.is_empty(): set_physics_process(false)

# Одно пятно содержит россыпь мелких капель, без отдельного узла на каждую.
func _pattern(seed_value: int) -> Texture2D:
	var random := RandomNumberGenerator.new()
	random.seed = seed_value
	var image := Image.create(256,256,false,Image.FORMAT_RGBA8)
	image.fill(Color(0.3,0.003,0.008,0))
	for i in 185:
		var theta := random.randf_range(0,TAU)
		var radial := pow(random.randf(),1.8)*114.0
		var center := Vector2(128,128)+Vector2.from_angle(theta)*radial
		var radius := random.randf_range(0.9,4.0) if i>22 else random.randf_range(7,24)
		if i <= 22: center = center.lerp(Vector2(128,128),0.68)
		var color := Color("63040b").lerp(Color("a20b16"),random.randf())
		var bound := ceili(radius)+1
		for y in range(-bound,bound+1):
			for x in range(-bound,bound+1):
				var dist := Vector2(x,y).length()
				if dist > radius: continue
				color.a = smoothstep(0.0,1.0,radius-dist)
				var pixel := Vector2i(center)+Vector2i(x,y)
				image.set_pixelv(pixel,image.get_pixelv(pixel).blend(color))
	image.generate_mipmaps()
	return ImageTexture.create_from_image(image)
