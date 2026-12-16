class_name LightBeams
extends Resource
## Запечённые лучи: от прожекторов стадиона, уличных фонарей и сквозь окна школы.
## Это готовые меши (конус или призма) с шейдером assets/env/beam.gdshader, а не объёмный туман:
## работают при любом уровне качества и ничего не стоят по кадрам. Громкость лучей задаёт set_k(k)
## (вызывает sky_cycle._apply, где k = 0 — день, k = 1 — вечер). Сборка 21, поток «свет».
##
## Подключение: LightBeams.install(district, school) после постройки района (school можно null).

const SHADER := preload("res://assets/env/beam.gdshader")

@export_group("Прозрачность и мягкость")
@export_range(0.0, 1.0, 0.01) var beam_alpha := 0.5:
	set(v): beam_alpha = v; apply_params()
@export_range(0.0, 2.0, 0.01) var beam_density := 0.8:
	set(v): beam_density = v; apply_params()
@export_range(0.5, 8.0, 0.05) var edge_pow_flood := 3.2:
	set(v): edge_pow_flood = v; apply_params()
@export_range(0.5, 8.0, 0.05) var edge_pow_street := 2.4:
	set(v): edge_pow_street = v; apply_params()
@export_range(0.5, 8.0, 0.05) var edge_pow_window := 2.6:
	set(v): edge_pow_window = v; apply_params()
@export_range(0.0, 0.9, 0.01) var edge_fade := 0.22:
	set(v): edge_fade = v; apply_params()
@export_range(0.5, 3.0, 0.05) var soft_dist_mul := 1.25:
	set(v): soft_dist_mul = v; apply_params()

@export_group("Мощность по типам")
@export_range(0.0, 1.5, 0.01) var flood_day_power := 0.08
@export_range(0.0, 1.5, 0.01) var flood_evening_power := 0.6
@export_range(0.0, 1.5, 0.01) var street_evening_power := 0.55
@export_range(0.0, 1.5, 0.01) var moon_evening_power := 0.45
@export_range(0.0, 1.5, 0.01) var sun_day_power := 0.32
@export_range(0.0, 1.5, 0.01) var sun_golden_power := 0.48

var mat_flood: ShaderMaterial
var mat_street: ShaderMaterial
var mat_moon: ShaderMaterial
var mat_sun: ShaderMaterial
var shafts := 0
var cones := 0

func _mat(tint: Color, edge_pow := 2.6, fade_in := 0.10, len_pow := 1.6, soft := 2.4) -> ShaderMaterial:
	var m := ShaderMaterial.new(); m.shader = SHADER
	m.set_shader_parameter("tint", tint)
	m.set_shader_parameter("alpha", beam_alpha)
	m.set_shader_parameter("density", beam_density)
	m.set_shader_parameter("edge_pow", edge_pow)
	m.set_shader_parameter("edge_fade", edge_fade)
	m.set_shader_parameter("fade_in", fade_in)
	m.set_shader_parameter("len_pow", len_pow)
	m.set_shader_parameter("soft_dist", soft * soft_dist_mul)
	m.set_shader_parameter("power", 0.0)
	return m

## Обновляет параметры шейдера на всех материалах (вызывается при правке export-полей).
func apply_params() -> void:
	var pairs := [
		[mat_flood, edge_pow_flood, 3.0],
		[mat_street, edge_pow_street, 1.8],
		[mat_moon, edge_pow_window, 0.9],
		[mat_sun, edge_pow_window, 0.9],
	]
	for item: Array in pairs:
		var m: ShaderMaterial = item[0]
		if m == null: continue
		m.set_shader_parameter("alpha", beam_alpha)
		m.set_shader_parameter("density", beam_density)
		m.set_shader_parameter("edge_pow", item[1])
		m.set_shader_parameter("edge_fade", edge_fade)
		m.set_shader_parameter("soft_dist", (item[2] as float) * soft_dist_mul)

## Конус с вершиной в (0,0,0), ось вдоль -Z, длина length, радиус на конце = length * tan(half_angle)
static func cone_mesh(length: float, half_angle_deg: float, sides := 28, rings := 6) -> ArrayMesh:
	var r_end := length * tan(deg_to_rad(half_angle_deg))
	var verts := PackedVector3Array(); var norms := PackedVector3Array(); var uvs := PackedVector2Array(); var idx := PackedInt32Array()
	for j in rings + 1:
		var t := float(j) / rings
		for i in sides:
			var a := TAU * i / sides
			var dir := Vector3(cos(a), sin(a), 0)
			verts.append(Vector3(dir.x * r_end * t, dir.y * r_end * t, -length * t))
			norms.append((dir * length + Vector3(0, 0, r_end)).normalized())   # нормаль к боковой поверхности
			uvs.append(Vector2(float(i) / sides, t))
	for j in rings:
		for i in sides:
			var a := j * sides + i; var b := j * sides + (i + 1) % sides
			var c := (j + 1) * sides + i; var d := (j + 1) * sides + (i + 1) % sides
			idx.append_array([a, b, c, b, d, c])
	return _arr(verts, norms, uvs, idx)

## Призма от прямоугольника окна: center, оси ax (ширина) и up (высота), направление света dir, длина length
static func shaft_mesh(center: Vector3, ax: Vector3, up: Vector3, size: Vector2, dir: Vector3, length: float, spread := 0.1, rings := 5) -> ArrayMesh:
	var verts := PackedVector3Array(); var norms := PackedVector3Array(); var uvs := PackedVector2Array(); var idx := PackedInt32Array()
	var corners := [[-1, -1], [1, -1], [1, 1], [-1, 1]]
	for j in rings + 1:
		var t := float(j) / rings
		var grow := 1.0 + spread * t * 4.0
		for ci in 4:
			var c: Array = corners[ci]
			var p: Vector3 = center + ax * (c[0] * size.x * 0.5 * grow) + up * (c[1] * size.y * 0.5 * grow) + dir * (length * t)
			verts.append(p)
			norms.append((ax * c[0] + up * c[1]).normalized())
			uvs.append(Vector2(ci * 0.25, t))
	for j in rings:
		for ci in 4:
			var a := j * 4 + ci; var b := j * 4 + (ci + 1) % 4
			var c2 := (j + 1) * 4 + ci; var d := (j + 1) * 4 + (ci + 1) % 4
			idx.append_array([a, b, c2, b, d, c2])
	return _arr(verts, norms, uvs, idx)

static func _arr(v: PackedVector3Array, n: PackedVector3Array, uv: PackedVector2Array, idx: PackedInt32Array) -> ArrayMesh:
	var arrays := []; arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = v; arrays[Mesh.ARRAY_NORMAL] = n; arrays[Mesh.ARRAY_TEX_UV] = uv; arrays[Mesh.ARRAY_INDEX] = idx
	var m := ArrayMesh.new()
	m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	m.custom_aabb = m.get_aabb().grow(0.5)
	return m

func _mi(mesh: Mesh, mat: Material, name: String) -> MeshInstance3D:
	var mi := MeshInstance3D.new(); mi.name = name; mi.mesh = mesh; mi.material_override = mat
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	mi.gi_mode = GeometryInstance3D.GI_MODE_DISABLED
	return mi

func install(district: Node3D, school: Node3D = null) -> void:
	mat_flood = _mat(Color(0.74, 0.88, 1.0), edge_pow_flood, 0.08, 1.45, 3.0)
	mat_street = _mat(Color(1.0, 0.72, 0.42), edge_pow_street, 0.14, 1.35, 1.8)
	mat_moon = _mat(Color(0.62, 0.78, 1.0), edge_pow_window, 0.04, 1.2, 0.9)
	mat_sun = _mat(Color(1.0, 0.86, 0.64), edge_pow_window, 0.04, 1.1, 0.9)
	var lamps: Array = district.get("lamps") if district.get("lamps") != null else []
	for l: Node in lamps:
		if not is_instance_valid(l): continue
		for light in l.lights:
			if not (light is SpotLight3D): continue
			var sp := light as SpotLight3D
			# длина — до земли по оси света (но не больше дальности), радиус уже угла лампы: луч должен быть узким
			var dir_y := (-sp.global_basis.z).y
			var h := sp.global_position.y
			var length := minf(sp.spot_range, h / maxf(-dir_y, 0.05)) if dir_y < -0.05 else minf(sp.spot_range, 20.0)
			var half := 8.0 if l.flood else 24.0
			var mi := _mi(cone_mesh(length, half), mat_flood if l.flood else mat_street, "Beam")
			sp.add_child(mi)
			l.cones.append(mi)   # lamp.gd сам гасит их вместе с лампой
			cones += 1
	if school and school.get("windows") != null:
		_window_shafts(school)
	print("[beams] конусов %d, окон с лучами %d" % [cones, shafts])

func _window_shafts(school: Node3D) -> void:
	var root := Node3D.new(); root.name = "WindowShafts"; school.add_child(root)
	var sky_script := preload("res://scripts/district/sky_cycle.gd")
	var moon_to := sky_script.dir_at(sky_script.MOON_AZ, 0.37)   # направление НА источник
	var sun_to := sky_script.dir_at(sky_script.SUN_AZ, 0.3)
	for win: Dictionary in school.windows:
		var rn: String = win.room
		if rn == "" or rn.begins_with("Спортзал"): continue
		var out: Vector3 = win.out
		var fb: Basis = win.basis
		var sz: Vector2 = win.size
		for pair in [[moon_to, mat_moon, "Moon"], [sun_to, mat_sun, "Sun"]]:
			var to: Vector3 = pair[0]
			if to.dot(out) < 0.2: continue          # источник с другой стороны здания
			var inward := -to
			var length := 3.0 + 2.0 * (1.0 - to.y)   # длиннее при пологом свете
			var mi := _mi(shaft_mesh(win.pos - out * 0.1, fb.x, Vector3.UP, sz * Vector2(0.92, 0.9), inward, length), pair[1], "Shaft" + (pair[2] as String))
			root.add_child(mi)
			shafts += 1

## Громкость лучей по времени суток k (0 — день … 1 — вечер). Вызывается из sky_cycle._apply.
func set_k(k: float) -> void:
	if mat_flood == null: return
	var evening := smoothstep(0.35, 0.95, k)
	var street := smoothstep(0.48, 0.96, k)
	var moon := smoothstep(0.62, 1.0, k)
	var golden := smoothstep(0.25, 0.62, k) * (1.0 - smoothstep(0.72, 0.96, k))
	var sun_fade := 1.0 - smoothstep(0.68, 0.94, k)
	mat_flood.set_shader_parameter("power", lerpf(flood_day_power, flood_evening_power, evening))
	mat_street.set_shader_parameter("power", street_evening_power * street)
	mat_moon.set_shader_parameter("power", moon_evening_power * moon)
	mat_sun.set_shader_parameter("power", lerpf(sun_day_power, sun_golden_power, golden) * sun_fade)
