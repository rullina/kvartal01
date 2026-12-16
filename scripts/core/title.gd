extends Node3D
## Для заглавного экрана достаточно района без интерьера, актёров и сценария.
const DISTRICT := preload("res://scenes/district/district.tscn")
const Menu := preload("res://scripts/core/menu.gd")
var district: Node3D
var camera: Camera3D
var elapsed := 0.0
var menu: CanvasLayer

func _ready() -> void:
	if _direct_launch():
		get_tree().change_scene_to_file.call_deferred("res://scenes/loading.tscn")
		return
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	Engine.time_scale = 1.0
	Ballistics.clear()
	district = DISTRICT.instantiate()
	add_child(district)
	district.sky.freeze = true
	district.sky.set_time(0.87)
	district.sky.env.ssr_enabled = false
	district.sky.env.ssao_enabled = false
	district.sky.key_light.directional_shadow_max_distance = 65.0
	var car := preload("res://scripts/arrival/niva.gd").new()
	add_child(car)
	car.position = Vector3(13.5, 0.049, 20.85)
	car.drive(17, 0, 0.5)
	camera = Camera3D.new()
	add_child(camera)
	camera.fov = 48.0
	camera.current = true
	_process(0.0)
	Sfx.set_rain(0.22)
	Sfx.set_wind(0.12)
	var music := AudioStreamPlayer.new()
	music.bus = "Music"
	music.stream = preload("res://scripts/core/title_music.gd").loop()
	music.volume_db = -17.0
	add_child(music)
	music.play()
	menu = Menu.new()
	add_child(menu)

func _direct_launch() -> bool:
	if get_tree().has_meta("return_to_title"):
		get_tree().remove_meta("return_to_title")
		return false
	var args := OS.get_cmdline_user_args()
	if "--menu" in args: return false
	if DisplayServer.get_name() == "headless": return true
	for arg in args:
		if arg.begins_with("--quality=") or arg in ["--noauto", "--nomouse", "--noload"]: continue
		return true
	return false

func _process(dt: float) -> void:
	if not district: return
	elapsed += dt
	camera.position = Vector3(19.0 + 0.45 * sin(elapsed * 0.065), 2.1, 28.0)
	camera.look_at(Vector3(11.0, 3.3, 17.0))
