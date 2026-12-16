extends Node3D
## Один переиспользуемый источник. Материалы рисования общие для всех очагов.
const NEAR_DISTANCE := 15.0
const LIGHT_ENERGY := 1.05
static var flame_mat: ShaderMaterial
var flames: GPUParticles3D
var smoke: GPUParticles3D
var sparks: GPUParticles3D
var light: OmniLight3D
var sound: AudioStreamPlayer3D
var energy := 0.0
var phase := 0.0
var mode := -1
var base_height := 0.0
var base_scale := Vector2.ONE
enum Mode { OBJECT, COVERING, WALL, CEILING }
const BASE_LIFE := [0.78, 0.32, 0.74, 0.9]

static func _flame() -> ShaderMaterial:
	if not flame_mat:
		var noise := FastNoiseLite.new()
		noise.frequency = 0.056
		noise.fractal_octaves = 4
		var field := NoiseTexture2D.new()
		field.width = 128
		field.height = 128
		field.seamless = true
		field.noise = noise
		flame_mat = ShaderMaterial.new()
		flame_mat.shader = preload("res://scripts/school/fire/flame.gdshader")
		flame_mat.set_shader_parameter("flow", field)
	return flame_mat

func _particles(count: int, life: float, size: Vector2, mat: Material, speed: float) -> GPUParticles3D:
	var p := GPUParticles3D.new()
	p.emitting = false
	p.amount = count
	p.lifetime = life
	p.fixed_fps = 30
	p.local_coords = false
	p.visibility_aabb = AABB(Vector3(-2,-1,-2), Vector3(4,6,4))
	p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var proc := ParticleProcessMaterial.new()
	proc.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
	proc.emission_sphere_radius = 0.18
	proc.direction = Vector3.UP
	proc.spread = 18
	proc.lifetime_randomness = 0.27
	proc.initial_velocity_min = speed * 0.55
	proc.initial_velocity_max = speed
	proc.gravity = Vector3.UP * 0.6
	proc.scale_min = 0.62
	proc.scale_max = 1.15
	p.process_material = proc
	var q := QuadMesh.new()
	q.size = size
	q.material = mat
	p.draw_pass_1 = q
	add_child(p)
	return p

func _ready() -> void:
	flames = _particles(24, 0.78, Vector2(0.51, 0.97), _flame(), 1.23)
	flames.position.y = 0.16
	smoke = _particles(10, 2.0, Vector2(1.28, 1.28), VehFx.particle_mat("smoke"), 1.1)
	smoke.position.y = 0.4
	var plume := smoke.process_material as ParticleProcessMaterial
	plume.angle_min = -180.0
	plume.angle_max = 180.0
	plume.angular_velocity_min = -23.0
	plume.angular_velocity_max = 23.0
	plume.color_ramp = GradientTexture1D.new()
	(plume.color_ramp as GradientTexture1D).gradient = VehFx.gradient([[0, Color(0.18,0.14,0.1,0)], [0.24, Color(0.16,0.14,0.13,0.55)],
		[0.64, Color(0.085,0.08,0.075,0.48)], [1, Color(0.09,0.09,0.09,0)]])
	var expansion := CurveTexture.new()
	expansion.curve = VehFx.curve([[0,0.3],[0.65,0.99],[1,1.0]])
	plume.scale_curve = expansion
	sparks = _particles(6, 0.95, Vector2(0.029,0.074), VehFx.particle_mat("spark"), 2.35)
	var flecks := sparks.process_material as ParticleProcessMaterial
	flecks.spread = 29.0
	flecks.color_ramp = GradientTexture1D.new()
	(flecks.color_ramp as GradientTexture1D).gradient = VehFx.gradient([[0,Color(1,0.86,0.34)], [0.65,Color(1,0.3,0.04)], [1,Color(0.55,0.05,0,0)]])
	light = OmniLight3D.new()
	light.light_color = Color(1.0, 0.53, 0.2)
	light.omni_range = 4.6
	light.shadow_enabled = false
	light.position.y = 0.58
	add_child(light)
	sound = AudioStreamPlayer3D.new()
	sound.stream = preload("res://audio/school/fireplace.ogg")
	sound.bus = &"World"
	sound.unit_size = 3.0
	sound.max_distance = 24.0
	add_child(sound)
	stop()

func _shape(m: Mode) -> void:
	# Пул общий для всех поверхностей, поэтому при смене вида возвращаем все настройки.
	if m == mode:
		return
	mode = m
	var f := flames.process_material as ParticleProcessMaterial
	flames.amount = 24
	# Под потолком лист широкий и низкий, в остальных случаях прежний.
	(flames.draw_pass_1 as QuadMesh).size = Vector2(1.5, 0.62) if m == Mode.CEILING else Vector2(0.51, 0.97)
	match m:
		Mode.COVERING:
			# Низкие языки по полу, 15–40 см.
			flames.position.y = 0.035
			flames.lifetime = 0.32
			f.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
			f.emission_sphere_radius = 0.34
			f.direction = Vector3.UP
			f.spread = 24.0
			f.initial_velocity_min = 0.15
			f.initial_velocity_max = 0.43
			f.scale_min = 0.24
			f.scale_max = 0.43
		Mode.WALL:
			# По стене огонь тянется вверх узкой лентой.
			flames.position.y = 0.2
			flames.lifetime = 0.74
			f.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
			f.emission_sphere_radius = 0.22
			f.direction = Vector3.UP
			f.spread = 8.0
			f.initial_velocity_min = 0.9
			f.initial_velocity_max = 1.5
			f.scale_min = 0.6
			f.scale_max = 1.0
		Mode.CEILING:
			# Широкие перекаты под плитой: частицы стартуют ниже потолка и почти не поднимаются.
			flames.position.y = -0.66
			flames.lifetime = 0.9
			f.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
			f.emission_box_extents = Vector3(0.7, 0.04, 0.7)
			f.direction = Vector3.RIGHT
			f.spread = 180.0
			f.initial_velocity_min = 0.0
			f.initial_velocity_max = 0.28
			f.scale_min = 0.9
			f.scale_max = 1.3
		_:
			flames.position.y = 0.16
			flames.lifetime = 0.78
			f.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_SPHERE
			f.emission_sphere_radius = 0.18
			f.direction = Vector3.UP
			f.spread = 18.0
			f.initial_velocity_min = 1.23 * 0.55
			f.initial_velocity_max = 1.23
			f.scale_min = 0.62
			f.scale_max = 1.15
	base_height = flames.position.y
	base_scale = Vector2(f.scale_min, f.scale_max)

## Высота подъёма частицы за её жизнь, м: нужна, чтобы пламя и искры не вышли за плиту.
static func _rise(speed: float, life: float, lift: float) -> float:
	return speed * life + 0.5 * lift * life * life

func show_at(p: Vector3, power: float, wind: Vector3, height: float, distance: float, rank: int, illuminate: bool, shape := Mode.OBJECT) -> void:
	global_position = p
	show()
	_shape(shape)
	energy = clampf(power, 0.12, 1.4)
	var ceiling := shape == Mode.CEILING
	var close := distance < NEAR_DISTANCE
	var amount := energy * (1.0 if close else 0.38)
	for ps in [flames, smoke, sparks]:
		var proc := ps.process_material as ParticleProcessMaterial
		proc.gravity = Vector3.UP * (0.16 if ps == smoke else 0.65) + wind * 0.72
		ps.amount_ratio = minf(1.0, amount)
		ps.emitting = (ps != sparks or (close and shape == Mode.OBJECT)) and (ps != smoke or (height > 0.9 and not ceiling))
	if ceiling:
		(flames.process_material as ParticleProcessMaterial).gravity = wind * 0.5
	# Верхняя точка языка: подъём до конца жизни плюс половина высоты листа. Целая плита не пропускает частицы.
	var flame_proc := flames.process_material as ParticleProcessMaterial
	if not ceiling:
		var sheet := (flames.draw_pass_1 as QuadMesh).size.y * 0.5
		var base_life: float = BASE_LIFE[shape]
		flame_proc.scale_min = base_scale.x
		flame_proc.scale_max = base_scale.y
		flames.position.y = base_height
		var rise := _rise(flame_proc.initial_velocity_max, base_life, 0.65) + sheet * base_scale.y + base_height
		var fit := clampf((height - 0.08) / maxf(rise, 0.01), 0.3, 1.0)
		flames.lifetime = base_life * fit
		var reach := _rise(flame_proc.initial_velocity_max, flames.lifetime, 0.65) + sheet * base_scale.y + base_height
		if reach > height - 0.04:
			# У самого потолка уменьшаем лист и опускаем его, чтобы верх не вышел за плиту.
			var k := clampf((height - 0.04 - _rise(flame_proc.initial_velocity_max, flames.lifetime, 0.65) - base_height) / (sheet * base_scale.y), 0.3, 1.0)
			flame_proc.scale_min = base_scale.x * k
			flame_proc.scale_max = base_scale.y * k
			var over := _rise(flame_proc.initial_velocity_max, flames.lifetime, 0.65) + sheet * flame_proc.scale_max + base_height - (height - 0.04)
			flames.position.y = base_height - maxf(over, 0.0)
	var spark_proc := sparks.process_material as ParticleProcessMaterial
	sparks.lifetime = clampf((height - 0.1) / (spark_proc.initial_velocity_max + 0.4), 0.2, 0.95)
	# Не выпускаем клубы сквозь потолок. Дальше дым переходит в слой помещения.
	smoke.lifetime = clampf((height - 0.7) * 0.78, 0.25, 2.0)
	light.visible = illuminate
	light.light_energy = LIGHT_ENERGY * energy
	set_process(light.visible)
	if rank < 2 and distance < sound.max_distance and not ceiling:
		sound.volume_db = -6.0 + linear_to_db(energy)
		if not sound.playing:
			sound.pitch_scale = 0.96 + 0.04 * rank
			sound.play(4.83 * rank)
	else:
		sound.stop()

func stop() -> void:
	hide()
	for ps in [flames, smoke, sparks]:
		ps.emitting = false
	sound.stop()
	set_process(false)

func _process(dt: float) -> void:
	phase += dt
	var t := phase + global_position.x * 0.8 + global_position.z
	var flicker := 0.19 * sin(14.7*t) + 0.13 * sin(23.1*t) + 0.10 * sin(6.7*t)
	light.light_energy = LIGHT_ENERGY * energy * (1.0 + flicker)
