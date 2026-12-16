class_name SchoolCell
extends Node3D
## Камера и макет пролома стены автомобилем (сцена после школы, SCENARIO.md пункты 3–4).
## Помещение 6 × 4 м, потолок 3 м; за разрушаемой южной стеной коридор-разгон 16 м.
## Автомобиль — ВАЗ-2107 из карты (замена «Нивы», модели «Нивы» в проекте нет).
## Стена — обычный SchoolWall (ячейки 0,5 м), поэтому обломки и пыль те же, что в школе.
## API: build(district), player_spot(), breach(), signal breach_done / boarded.

signal breach_done
signal boarded

const FLOOR_Y := 0.6
const HEIGHT := 3.0
const HALF_X := 3.0
const BACK_Z := -2.0       # задняя стена камеры
const WALL_Z := 2.0        # разрушаемая стена
const END_Z := 18.0        # торец коридора
const CAR_SIZE := Vector3(1.85, 1.6, 4.4)
const CAR_STOP_Z := 0.9    # центр машины после остановки: нос на 1,3 м от задней стены
const CAR_START_Z := 16.0
const BREACH_HALF := 1.45  # полуширина проёма, м
const BREACH_TOP := 2.2    # высота проёма над полом, м
const MARK_TEXT := "✕"

## Хозяин для SchoolWall: берёт у School только материалы, обломки и пыль.
class Host extends School:
	func _ready() -> void:
		_materials()
		static_body = StaticBody3D.new(); static_body.name = "Static"; add_child(static_body)
		kit = SchoolMeshKit.new()
		wall_mat = wall_mat.duplicate()
		wall_mat.set_shader_parameter("paint_col", Color(0.43, 0.45, 0.43))
		wall_mat.set_shader_parameter("white_col", Color(0.60, 0.60, 0.56))

var host: Host
var breach_wall: SchoolWall
var car: Node3D
var car_body: StaticBody3D
var car_lights: Array[Light3D] = []
var lamp: OmniLight3D
var cellmate: Node
var done := false
var running := false
var _t := 0.0

func build(district: Node) -> void:
	host = Host.new(); host.name = "Host"; add_child(host)
	var dark := StandardMaterial3D.new(); dark.albedo_color = Color(0.2, 0.2, 0.19); dark.roughness = 0.95
	var ceil_m := StandardMaterial3D.new(); ceil_m.albedo_color = Color(0.5, 0.5, 0.47); ceil_m.roughness = 0.95
	var steel := StandardMaterial3D.new(); steel.albedo_color = Color(0.1, 0.11, 0.12); steel.roughness = 0.5; steel.metallic = 0.6
	var wood := StandardMaterial3D.new(); wood.albedo_color = Color(0.36, 0.25, 0.15); wood.roughness = 0.9
	var mattress := StandardMaterial3D.new(); mattress.albedo_color = Color(0.4, 0.42, 0.36); mattress.roughness = 1.0
	var top := FLOOR_Y + HEIGHT
	# пол и потолок
	host._solid(Vector3(0, FLOOR_Y - 0.15, (END_Z + BACK_Z) * 0.5), Vector3(HALF_X * 2 + 0.6, 0.3, END_Z - BACK_Z + 0.6), dark, host)
	host._solid(Vector3(0, top + 0.15, (END_Z + BACK_Z) * 0.5), Vector3(HALF_X * 2 + 0.6, 0.3, END_Z - BACK_Z + 0.6), ceil_m, host)
	# стены: задняя, боковые вдоль всей длины, торец; южная стена камеры — разрушаемая
	_wall(Vector2(-HALF_X - 0.15, BACK_Z), Vector2(HALF_X + 0.15, BACK_Z))
	_wall(Vector2(-HALF_X, BACK_Z), Vector2(-HALF_X, END_Z))
	_wall(Vector2(HALF_X, BACK_Z), Vector2(HALF_X, END_Z))
	_wall(Vector2(-HALF_X - 0.15, END_Z), Vector2(HALF_X + 0.15, END_Z))
	breach_wall = _wall(Vector2(-HALF_X, WALL_Z), Vector2(HALF_X, WALL_Z))
	_furnish(steel, wood, mattress)
	# свет: тусклая лампа в камере, холодный дежурный свет в коридоре
	lamp = OmniLight3D.new(); lamp.light_color = Color(1.0, 0.86, 0.62); lamp.light_energy = 1.7
	lamp.omni_range = 7.5; lamp.position = Vector3(0, top - 0.35, -0.2); lamp.shadow_enabled = true
	add_child(lamp)
	var dim := OmniLight3D.new(); dim.light_color = Color(0.7, 0.8, 1.0); dim.light_energy = 0.5
	dim.omni_range = 10.0; dim.position = Vector3(0, top - 0.4, 8.0); add_child(dim)
	_car(district)
	hide_all(false)

func _wall(a: Vector2, b: Vector2) -> SchoolWall:
	var w := SchoolWall.make(a, b, FLOOR_Y, FLOOR_Y + HEIGHT, 0.3, [])
	w.school = host
	host.add_child(w)
	return w

func _furnish(steel: Material, wood: Material, mattress: Material) -> void:
	var kit := SchoolMeshKit.new()
	var bx := -HALF_X + 0.5
	# двухъярусные нары у западной стены
	for tier in [0.55, 1.45]:
		kit.box(Vector3(bx, FLOOR_Y + tier, -1.0), Vector3(0.85, 0.07, 1.9), Color(0.14, 0.14, 0.15))
		kit.box(Vector3(bx, FLOOR_Y + tier + 0.07, -1.0), Vector3(0.78, 0.07, 1.8), Color(0.4, 0.42, 0.36))
	for dz in [-1.9, -0.1]:
		for dx in [-0.42, 0.42]:
			kit.box(Vector3(bx + dx, FLOOR_Y + 0.9, dz), Vector3(0.05, 1.8, 0.05), Color(0.12, 0.12, 0.13))
	host._solid(Vector3(bx, FLOOR_Y + 0.9, -1.0), Vector3(0.9, 1.8, 1.95))
	# дверь в задней стене: стальное полотно с окошком и кормушкой
	var dx0 := 1.7
	kit.box(Vector3(dx0, FLOOR_Y + 1.05, BACK_Z + 0.2), Vector3(1.0, 2.1, 0.06), Color(0.15, 0.17, 0.18))
	kit.box(Vector3(dx0, FLOOR_Y + 1.6, BACK_Z + 0.22), Vector3(0.26, 0.16, 0.04), Color(0.02, 0.02, 0.02))
	kit.box(Vector3(dx0, FLOOR_Y + 0.95, BACK_Z + 0.22), Vector3(0.34, 0.1, 0.04), Color(0.08, 0.08, 0.09))
	# окно под потолком в восточной стене, снаружи слабый свет
	var wy := FLOOR_Y + 2.35
	kit.box(Vector3(HALF_X - 0.17, wy, -0.6), Vector3(0.06, 0.45, 0.9), Color(0.55, 0.66, 0.8, 1.0))
	for i in 5:
		kit.box(Vector3(HALF_X - 0.2, wy, -1.0 + i * 0.2), Vector3(0.05, 0.5, 0.03), Color(0.05, 0.05, 0.06))
	# параша и раковина у восточной стены
	kit.box(Vector3(HALF_X - 0.3, FLOOR_Y + 0.22, 1.5), Vector3(0.4, 0.44, 0.4), Color(0.7, 0.7, 0.68))
	kit.box(Vector3(HALF_X - 0.2, FLOOR_Y + 0.9, 0.7), Vector3(0.3, 0.14, 0.45), Color(0.72, 0.72, 0.7))
	# лампа в решётке
	kit.box(Vector3(0, FLOOR_Y + HEIGHT - 0.1, -0.2), Vector3(0.45, 0.1, 0.2), Color(0.95, 0.9, 0.75))
	var mi := MeshInstance3D.new(); mi.mesh = kit.commit(host.props_mat); add_child(mi)
	# метка на стене: нацарапана на штукатурке над нарами
	var mark := Label3D.new()
	mark.text = MARK_TEXT; mark.font_size = 120; mark.pixel_size = 0.004
	mark.modulate = Color(0.12, 0.1, 0.09); mark.outline_size = 0
	mark.position = Vector3(-HALF_X + 0.19, FLOOR_Y + 1.8, -0.25)
	mark.rotation.y = PI / 2
	add_child(mark)

func _car(district: Node) -> void:
	car = Node3D.new(); car.name = "Car"; add_child(car)
	var model_path := "res://assets/env/props/vaz2107/2107.glb"
	var model: Node3D = null
	if district and district.has_method("fit_model") and ResourceLoader.exists(model_path):
		model = district.fit_model(model_path, car, CAR_SIZE)
		model.rotation.y = PI   # у модели нос по +Z, а едем в −Z
		if district.has_method("_recolor"): district._recolor(model, Color(0.55, 0.22, 0.18))
	else:
		var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = CAR_SIZE; mi.mesh = bm
		mi.position.y = CAR_SIZE.y * 0.5; car.add_child(mi)
	for sx in [-0.6, 0.6]:
		var s := SpotLight3D.new(); s.light_energy = 6.0; s.spot_range = 24.0; s.spot_angle = 30.0
		s.position = Vector3(sx, 0.75, -2.3); s.rotation.x = -0.05
		car.add_child(s); car_lights.append(s)
	car_body = StaticBody3D.new(); car_body.collision_layer = 1; car_body.collision_mask = 0
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = Vector3(CAR_SIZE.x, 1.5, CAR_SIZE.z)
	cs.shape = sh; cs.position.y = 0.75 + 0.1; car_body.add_child(cs); car.add_child(car_body)
	car.position = Vector3(0, FLOOR_Y, CAR_START_Z)

## Остановить/включить все дочерние источники света (когда эпизод не идёт).
func hide_all(on: bool) -> void:
	for l in car_lights: l.visible = on

func player_spot() -> Transform3D:
	return Transform3D(Basis(), global_transform * Vector3(1.9, FLOOR_Y + 0.05, -1.2))

## Куда смотреть игроку в начале: на разрушаемую стену.
func player_yaw() -> float:
	return PI

func add_cellmate(scene_root: Node) -> void:
	var a = preload("res://scripts/actors/actor.gd").new()
	a.configure("civilian", "Male_Adult_09")
	scene_root.add_child(a)
	a.global_position = global_transform * Vector3(-1.4, FLOOR_Y + 0.02, 0.3)
	a.rotation.y = -PI / 2
	cellmate = a

func _process(dt: float) -> void:
	_t += dt
	if lamp:
		lamp.light_energy = 1.7 * (0.9 + 0.1 * sin(_t * 9.0) * sin(_t * 3.1))

## Автомобиль въезжает: разгон по коридору, удар, проём, остановка.
func breach(player: Node = null) -> void:
	if running or done: return
	running = true
	hide_all(true)
	car.position = Vector3(0, FLOOR_Y, CAR_START_Z)
	var impact_z := WALL_Z + CAR_SIZE.z * 0.5 + 0.1
	Sfx.play_at("car", car.global_position, 4.0)
	# предупреждение: со стены сыплется штукатурка, один короткий гудок (вариант постановки из SCENARIO.md)
	await get_tree().create_timer(0.6).timeout
	if player: player.hurt_kick = 0.02
	var wall_mid := global_transform * Vector3(0, FLOOR_Y + 1.8, WALL_Z)
	host._dust(wall_mid, 1.0)
	for i in 4:
		host.spawn_debris(wall_mid + Vector3(randf_range(-1.2, 1.2), randf_range(-0.2, 0.4), -0.25), Vector3.ONE * 0.06, wall_mid + Vector3(0, 0, 1), 0.6, false)
	await get_tree().create_timer(0.7).timeout
	_honk()
	await get_tree().create_timer(0.45).timeout
	var kinetic := create_tween()
	kinetic.tween_property(car, "position:z", impact_z, (CAR_START_Z - impact_z) / 16.0).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
	await kinetic.finished
	_smash(player)
	var slow := create_tween()
	slow.tween_property(car, "position:z", CAR_STOP_Z, 0.75).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	slow.parallel().tween_property(car, "rotation:x", -0.03, 0.2).set_trans(Tween.TRANS_SINE)
	await slow.finished
	var settle := create_tween()
	settle.tween_property(car, "rotation:x", 0.0, 0.4).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	Sfx.play_at("brakes", car.global_position, 0.0)
	running = false
	done = true
	breach_done.emit()

func _smash(player: Node) -> void:
	var w := breach_wall
	var n := 0
	var centre := global_transform * Vector3(0, FLOOR_Y + 1.0, WALL_Z)
	for ix in [-1.0, 0.0, 1.0]:
		n += w.blast(global_transform * Vector3(ix * 0.95, FLOOR_Y + 1.0, WALL_Z), 1.35, 16.0)
	n += clear_opening()
	Sfx.play_at("boom", centre, -6.0)
	Sfx.play_at("stone", centre, 2.0)
	Sfx.play_at("metal", centre, 0.0)
	host._dust(centre, 2.2)
	if player: player.hurt_kick = 0.06

## Короткий гудок (синтез; настоящего звука в проекте нет).
func _honk() -> void:
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = 22050
	var n := int(22050 * 0.4)
	var data := PackedByteArray()
	data.resize(n * 2)
	for i in n:
		var t := i / 22050.0
		var v := sin(TAU * 410.0 * t) + 0.6 * sin(TAU * 520.0 * t) + 0.25 * sin(TAU * 820.0 * t)
		var env := minf(t * 80.0, 1.0) * minf((0.4 - t) * 40.0, 1.0)
		data.encode_s16(i * 2, int(clampf(v * 0.3 * env, -1.0, 1.0) * 28000.0))
	w.data = data
	var p := AudioStreamPlayer3D.new()
	p.stream = w; p.unit_size = 14.0; p.max_distance = 80.0
	car.add_child(p)
	p.finished.connect(p.queue_free)
	p.play()

## Гарантированно выбить всё в габарите машины (взрывные выбросы случайны).
func clear_opening() -> int:
	var w := breach_wall
	var removed := 0
	for j in w.nv:
		for i in w.nu:
			var k := j * w.nu + i
			if w.alive[k] == 0: continue
			var cu := (w.us[i] + w.us[i + 1]) * 0.5
			var cv := (w.vs[j] + w.vs[j + 1]) * 0.5 - FLOOR_Y
			# u от p0 стены (x = −HALF_X)
			if absf(cu - HALF_X) <= BREACH_HALF and cv <= BREACH_TOP:
				w.alive[k] = 0; removed += 1
	if removed:
		w._drop_unsupported(global_transform * Vector3(0, FLOOR_Y + 1.0, WALL_Z), 4.0)
		w._refresh(false)
	return removed

## Игрок рядом с дверью машины (со стороны камеры), камера не нужна.
func near_car(p: Vector3) -> bool:
	if not done: return false
	var l := to_local(p)
	return l.x > 0.9 and l.x < 2.9 and absf(l.z - CAR_STOP_Z) < 1.6 and l.y < FLOOR_Y + 1.0
