extends Node3D
## Декоративное пламя, вырывающееся наружу из разбитых окон горящих комнат.
## Только картинка: в сетку огня не входит и урона не наносит. Целое стекло эффекта не даёт.
const Grid := preload("res://scripts/school/fire/fire_grid.gd")
const Plume := preload("res://scripts/school/fire/fire_plume.gd")
const MAX_ACTIVE := 3
const SOURCE_RANGE := 5.0   # очаг должен быть у окна в той же комнате
const MIN_HEAT := 0.9       # суммарная интенсивность близких очагов для выхода пламени
const RISE := 0.45          # уровень в секунду
const FADE := 0.2           # после выгорания пламя угасает за несколько секунд
const FAR := 45.0

class Tongue extends Node3D:
	var flames: GPUParticles3D
	var smoke: GPUParticles3D
	var level := 0.0
	var phase := 0.0
	var window := -1

	func _init() -> void:
		flames = _emitter(36, 1.05, Vector2(1.2, 2.2), Plume._flame())
		var f := flames.process_material as ParticleProcessMaterial
		f.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
		f.direction = Vector3(0.0, 0.75, 1.0).normalized()
		f.spread = 16.0
		f.initial_velocity_min = 2.0
		f.initial_velocity_max = 4.6
		f.lifetime_randomness = 0.55
		f.gravity = Vector3.UP * 1.8
		f.scale_min = 1.0
		f.scale_max = 2.0
		smoke = _emitter(12, 2.6, Vector2(1.6, 1.6), VehFx.particle_mat("smoke"))
		var s := smoke.process_material as ParticleProcessMaterial
		s.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX
		s.direction = Vector3(0.0, 0.7, 1.0).normalized()
		s.spread = 20.0
		s.initial_velocity_min = 0.8
		s.initial_velocity_max = 2.0
		s.gravity = Vector3.UP * 0.5
		s.angle_min = -180.0
		s.angle_max = 180.0
		s.color_ramp = GradientTexture1D.new()
		(s.color_ramp as GradientTexture1D).gradient = VehFx.gradient([[0, Color(0.16, 0.13, 0.1, 0)], [0.25, Color(0.13, 0.12, 0.11, 0.5)], [1, Color(0.09, 0.09, 0.09, 0)]])
		stop()

	func _emitter(count: int, life: float, size: Vector2, mat: Material) -> GPUParticles3D:
		var p := GPUParticles3D.new()
		p.emitting = false
		p.amount = count
		p.lifetime = life
		p.fixed_fps = 30
		p.local_coords = false
		p.visibility_aabb = AABB(Vector3(-4, -2, -4), Vector3(8, 8, 8))
		p.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		var proc := ParticleProcessMaterial.new()
		proc.lifetime_randomness = 0.3
		p.process_material = proc
		var q := QuadMesh.new()
		q.size = size
		q.material = mat
		p.draw_pass_1 = q
		add_child(p)
		return p

	func place(win: Dictionary, index: int) -> void:
		window = index
		var out: Vector3 = win.out
		var size: Vector2 = win.size
		# Локальная +Z смотрит наружу, поэтому направления частиц заданы в оконных осях.
		global_transform = Transform3D(Basis(Vector3.UP, atan2(out.x, out.z)), win.pos + out * 0.2 + Vector3.UP * size.y * 0.22)
		for ps in [flames, smoke]:
			(ps.process_material as ParticleProcessMaterial).emission_box_extents = Vector3(size.x * 0.4, size.y * 0.2, 0.05)
		show()

	func _process(dt: float) -> void:
		phase += dt
		refresh()

	func refresh() -> void:
		# Ритм языков: два несоизмеримых колебания, у каждого окна своя фаза.
		var t := phase * 1.6 + window * 2.3
		var beat := 0.62 + 0.24 * sin(t * 2.1) + 0.14 * sin(t * 5.3)
		flames.amount_ratio = clampf(level * beat * 1.2, 0.0, 1.0)
		smoke.amount_ratio = clampf(level * 0.9, 0.0, 1.0)
		flames.emitting = level > 0.05
		smoke.emitting = level > 0.05

	func stop() -> void:
		hide()
		level = 0.0
		window = -1
		flames.emitting = false
		smoke.emitting = false
		set_process(false)

var school: School
var levels: Dictionary[int, float] = {}
var active: Dictionary[int, Tongue] = {}
var pool: Array[Tongue] = []

func setup(host: School) -> void:
	school = host

func _heat(grid: Grid, win: Dictionary) -> float:
	var total := 0.0
	for cell in grid.nearby(win.pos - win.out * 1.2, SOURCE_RANGE):
		if cell.room == win.room and grid.burning.has(cell) and not cell.is_ceiling():
			total += cell.intensity()
	return total

func update(grid: Grid, eye: Vector3, has_eye: bool) -> void:
	for i in school.windows.size():
		var win: Dictionary = school.windows[i]
		var level: float = levels.get(i, 0.0)
		var open: bool = win.glass.broken and not win.room.is_empty()
		if open and not grid.burning.is_empty() and _heat(grid, win) >= MIN_HEAT:
			level = minf(1.0, level + RISE * Grid.STEP)
		else:
			level = maxf(0.0, level - FADE * Grid.STEP)
		if level > 0.0:
			levels[i] = level
		else:
			levels.erase(i)
	var wanted: Array[int] = []
	if has_eye:
		for i in levels:
			if eye.distance_to(school.windows[i].pos) < FAR:
				wanted.append(i)
		wanted.sort_custom(func(a, b): return eye.distance_squared_to(school.windows[a].pos) < eye.distance_squared_to(school.windows[b].pos))
		if wanted.size() > MAX_ACTIVE:
			wanted.resize(MAX_ACTIVE)
	for i in active.keys():
		if not wanted.has(i):
			active[i].stop()
			pool.append(active[i])
			active.erase(i)
	for i in wanted:
		if not active.has(i):
			if pool.is_empty():
				var tongue := Tongue.new()
				add_child(tongue)
				pool.append(tongue)
			var tongue: Tongue = pool.pop_back()
			tongue.place(school.windows[i], i)
			tongue.set_process(true)
			active[i] = tongue
		active[i].level = levels[i]
		active[i].refresh()
