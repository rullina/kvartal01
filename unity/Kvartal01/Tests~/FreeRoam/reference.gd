extends SceneTree
## Sample the production free-roam scene, including the actual vehicle and camera.
const Store := preload("res://scripts/core/checkpoint_store.gd")
var events: Array[String] = []
var rows: Array[Dictionary] = []

func _initialize() -> void:
	Store.slot_path = "user://arrival-%d-%d.save" % [OS.get_process_id(), Time.get_ticks_usec()]
	run.call_deferred()

func xyz(p: Vector3) -> Array:
	return [p.x, p.y, p.z]

func sample(a, dt: float, key: int = 0, echo := false) -> void:
	if key:
		var e := InputEventKey.new()
		e.pressed = true
		e.physical_keycode = key
		e.keycode = key
		e.echo = echo
		a._input(e)
	a._process(dt)
	var p = a.game.player
	var car = a.car
	var row := {
		"dt":dt, "key":key, "echo":echo, "events":events.duplicate(),
		"car":xyz(car.global_position), "wheel":car.wheels[0].rotation.x,
		"bounce":car.body.position.y, "tilt":car.body.rotation.x,
		"stop":car.stop.emission_energy_multiplier, "lid":car.lid.rotation.x,
		"light":car.boot_light.light_energy, "controls":p.controls_enabled,
		"player_camera":root.get_camera_3d() == p.cam, "hint":a.hint.text != "",
	}
	if a.walking:
		row.merge({"feet":xyz(p.global_position), "yaw":p.yaw, "pitch":p.pitch})
	else:
		row.merge({"camera":xyz(a.cam.global_position), "forward":xyz(-a.cam.global_basis.z), "fov":a.cam.fov})
	rows.append(row)

func run() -> void:
	root.get_node("Settings").reset_keys()
	change_scene_to_file("res://scenes/loading.tscn")
	for i in 900:
		await process_frame
		var a = current_scene.get_node_or_null("Arrival") if current_scene else null
		if not a or not a.running: continue
		# Advance the real script synchronously. No player or vehicle physics between samples.
		a.set_process(false)
		a.elapsed = 0.0
		a.parked.connect(func(): events.append("parked"))
		a.on_foot.connect(func(): events.append("on_foot"))
		sample(a, 0)
		if "--probe-skip" in OS.get_cmdline_user_args():
			sample(a, 1.3)
			sample(a, 0, KEY_SPACE)
			sample(a, 0.899)
			sample(a, 0.002, KEY_ENTER)
			sample(a, 0, KEY_SPACE, true)
			sample(a, 0, KEY_E)
		else:
			for dt in [1.6, 0.959, 0.002, 1.45, 0.8, 0.85, 0.73, 0.009, 0.001, 0.524, 0.526, 0.598, 0.002]:
				sample(a, dt)
		if FileAccess.file_exists(Store.slot_path):
			DirAccess.remove_absolute(ProjectSettings.globalize_path(Store.slot_path))
		if events == ["parked","on_foot"] and a.walking and a.game.player.controls_enabled:
			print("[u81-vector] ", JSON.stringify(rows))
			quit(0)
			return
		break
	printerr("[u81-vector] launch or handover failed")
	quit(1)
