extends Node3D
## Тест карты: свободная камера (ПКМ/мышь — обзор, WASD, Q/E — вниз/вверх, Shift — быстро),
## 1..5 — ракурсы, T — время +0.1, Y — время −0.1, O — пролом, L — разбить фонари рядом, F — заморозить цикл.
## Автоскриншоты: godot --path . res://scenes/district/test_district.tscn -- --shots=/tmp/d [--k=0.0] [--views=1,2,3]

const VIEWS := [
	["крыша", Vector3(-19.5, 11.2, -1.0), Vector3(-30, 2, -32)],
	["двор", Vector3(30, 3.2, 31), Vector3(-5, 4, 14)],
	["стадион", Vector3(-2, 7.5, -8), Vector3(-30, 0, -36)],
	["пролом", Vector3(-12, 3.0, -40), Vector3(-26, 0.8, -58)],
	["сверху", Vector3(-80, 70, 60), Vector3(-25, 0, -15)],
	["лестница", Vector3(-8.5, 1.8, -0.5), Vector3(-17.2, 5.0, -4.5)],
	["машины", Vector3(-1.0, 2.4, 47.0), Vector3(-15.0, 0.6, 40.0)],
	["контейнеры", Vector3(-25.0, 2.2, -17.5), Vector3(-31.5, 0.6, -12.6)],
	["крыша сверху", Vector3(-12.0, 16.0, -14.0), Vector3(-24.0, 9.0, -3.0)],
	["крыша с лестницы", Vector3(-18.4, 11.4, -4.5), Vector3(-26.0, 10.0, 0.5)],
	["стадион сверху", Vector3(-33.0, 45.0, 2.0), Vector3(-33.0, 0.0, -33.0)],
	["стадион с крыши", Vector3(-22.0, 11.0, -9.0), Vector3(-33.0, 0.0, -40.0)],
]

var cam: Camera3D
var district: Node3D
var yaw := 0.0
var pitch := 0.0

func _ready() -> void:
	district = load("res://scenes/district/district.tscn").instantiate()
	add_child(district)
	cam = Camera3D.new(); cam.fov = 70; cam.far = 900; add_child(cam)
	_view(0)
	var args := OS.get_cmdline_user_args()
	var dir := ""; var views: Array = range(VIEWS.size())
	for a in args:
		if a.begins_with("--k="): district.sky.set_time(float(a.substr(4))); district.sky.freeze = true
		elif a.begins_with("--shots="): dir = a.substr(8)
		elif a.begins_with("--views="): views = Array(a.substr(8).split(",")).map(func(s: String) -> int: return int(s) - 1)
		elif a == "--breach": district.open_breach()
		elif a == "--breaklamps": district.break_lamps_in_radius(Vector3(-24, 12, -30), 40)
	if dir != "":
		DirAccess.make_dir_recursive_absolute(dir)
		for i: int in views:
			_view(i)
			for f in 12: await get_tree().process_frame
			await RenderingServer.frame_post_draw
			var img := get_viewport().get_texture().get_image()
			img.save_png("%s/view%d.png" % [dir, i + 1])
			print("[shot] ", VIEWS[i][0], " draw calls=", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME), " prims=", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME))
		var nav := district.get_node("Navigation") as NavigationRegion3D
		var path := NavigationServer3D.map_get_path(nav.get_navigation_map(), Vector3(-25, 0, -32), Vector3(-23, 0, -80), true)
		print("[nav] путь от толпы через пролом: ", path.size(), " точек, конец ", path[path.size() - 1] if path.size() else Vector3.ZERO)
		get_tree().quit()

func _view(i: int) -> void:
	var v: Array = VIEWS[i]
	cam.look_at_from_position(v[1], v[2])
	yaw = cam.rotation.y; pitch = cam.rotation.x

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventMouseMotion and Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT):
		yaw -= e.relative.x * 0.003; pitch = clampf(pitch - e.relative.y * 0.003, -1.5, 1.5)
		cam.rotation = Vector3(pitch, yaw, 0)
	if e is InputEventKey and e.pressed and not e.echo:
		var kc: int = e.physical_keycode
		if kc >= KEY_1 and kc <= KEY_9: _view(kc - KEY_1)
		elif kc == KEY_0: _view(9)
		match kc:
			KEY_T: district.sky.set_time(district.sky.k + 0.1)
			KEY_Y: district.sky.set_time(district.sky.k - 0.1)
			KEY_F: district.sky.freeze = not district.sky.freeze
			KEY_O: district.open_breach()
			KEY_L: district.break_lamps_in_radius(cam.global_position, 30)

func _process(dt: float) -> void:
	var v := Vector3(Input.get_axis(&"ui_left", &"ui_right"), 0, Input.get_axis(&"ui_up", &"ui_down"))
	if Input.is_physical_key_pressed(KEY_W): v.z -= 1
	if Input.is_physical_key_pressed(KEY_S): v.z += 1
	if Input.is_physical_key_pressed(KEY_A): v.x -= 1
	if Input.is_physical_key_pressed(KEY_D): v.x += 1
	if Input.is_physical_key_pressed(KEY_E): v.y += 1
	if Input.is_physical_key_pressed(KEY_Q): v.y -= 1
	var sp := 30.0 if Input.is_physical_key_pressed(KEY_SHIFT) else 8.0
	cam.global_position += cam.global_basis * v * sp * dt
