extends SceneTree
## Разовый инструмент: FBX-анимации Rocketbox -> assets/characters/anims/*.res
## (корневое движение Bip01 по XZ вырезается, скорость шага пишется в meta "speed").
## godot --headless --path . -s res://scripts/actors/tools/bake_anims.gd

const DIR := "res://assets/characters/anims/"

func _init() -> void:
	var lib := AnimationLibrary.new()
	for f in DirAccess.get_files_at(DIR):
		if not f.ends_with(".fbx"): continue
		var s: Node = (load(DIR + f) as PackedScene).instantiate()
		var ap: AnimationPlayer = s.find_children("*", "AnimationPlayer", true, false)[0]
		var src: Animation = ap.get_animation(ap.get_animation_list()[0])
		var an := Animation.new()
		an.length = src.length
		an.loop_mode = Animation.LOOP_LINEAR
		var speed := 0.0
		for t in src.get_track_count():
			var path := str(src.track_get_path(t))
			if not path.begins_with("Skeleton3D:"): continue
			var ty := src.track_get_type(t)
			var ni := an.add_track(ty)
			an.track_set_path(ni, src.track_get_path(t))
			an.track_set_interpolation_type(ni, Animation.INTERPOLATION_LINEAR)
			var n := src.track_get_key_count(t)
			var first: Vector3 = Vector3.ZERO
			for k in n:
				var v: Variant = src.track_get_key_value(t, k)
				var tm := src.track_get_key_time(t, k)
				if path == "Skeleton3D:Bip01" and ty == Animation.TYPE_POSITION_3D:
					if k == 0: first = v
					if k == n - 1:
						speed = Vector2(v.x - first.x, v.z - first.z).length() / max(0.01, tm)
					v = Vector3(0, v.y, 0)
				an.track_insert_key(ni, tm, v)
		an.set_meta("speed", speed)
		var name := f.get_basename()
		lib.add_animation(name, an)
		print(name, " len=%.2f speed=%.2f tracks=%d" % [an.length, speed, an.get_track_count()])
		s.free()
	ResourceSaver.save(lib, DIR + "rocketbox_anims.res", ResourceSaver.FLAG_COMPRESS)
	quit()
