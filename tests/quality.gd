extends "res://tests/integration.gd"

func _ready():
	Settings.config_path = "user://test-quality.cfg"
	await _start_world()
	var env: Environment = district.sky.env
	var kl: DirectionalLight3D = district.sky.key_light
	quality.apply(3)
	check(env.ssr_enabled and env.ssao_enabled and kl.directional_shadow_max_distance == 140.0, "max level")
	quality.apply(0)
	check(not env.ssr_enabled and not env.ssao_enabled and not env.volumetric_fog_enabled and kl.directional_shadow_mode == DirectionalLight3D.SHADOW_ORTHOGONAL, "low level")
	check(get_viewport().scaling_3d_scale < 0.8 and get_viewport().mesh_lod_threshold > 3.0, "low scale and LOD")
	quality.auto = true
	quality.apply(3)
	await tap(KEY_F11)
	check(not quality.auto and quality.level == 3, "F11: auto -> max")
	await tap(KEY_F11)
	check(quality.level == 2 and not env.ssr_enabled and env.ssao_enabled, "F11: max -> high")
	await tap(KEY_F11)
	await tap(KEY_F11)
	check(quality.level == 0, "F11: -> low")
	await tap(KEY_F11)
	check(quality.auto and quality.level == 3, "F11: low -> auto")
	# авто-понижение не должно срабатывать без окна
	check(not quality._enabled_auto, "auto disabled headless")
	Settings.fps_floor = 55
	quality.apply_preferences()
	check(is_equal_approx(quality.fps_floor, 55.0), "fps_floor sync from Settings")
	DirAccess.remove_absolute(ProjectSettings.globalize_path(Settings.config_path))
	print("[quality] failures=", failures)
	get_tree().quit(failures)
