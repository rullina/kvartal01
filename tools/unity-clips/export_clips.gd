extends Node
## Таблица клипов и выбор клипа для C#-порта (U-30): библиотеки Rocketbox, выбор клипа актёром, телом игрока и толпой.
##   sh tools/unity-clips/export_clips.sh [выходной.json]
## Библиотеки читаются из настоящих .res, выбор клипа гоняется на настоящих actor.gd и weapons/body.gd:
## выставляем входные поля, зовём _process / pick и читаем результат. kneel_pref задаём руками (в игре он зависит от instance id).

const Actor := preload("res://scripts/actors/actor.gd")
const LIBS := {"rb": "res://assets/characters/anims/rocketbox_anims.res", "cb": "res://assets/characters/anims/rocketbox_combat.res"}
const STATES := ["idle", "move", "rising"]
const SPEEDS := [0.0, 0.2, 0.25, 0.5, 1.0, 2.0, 2.39, 2.4, 3.0, 4.39, 4.4, 5.0, 6.5]
const FULL := ["Male_Adult_01", "Female_Adult_01", "Police_Male_01", "Police_Male_02"]
const LETTERS := "abcdefghijklmnopqrstuvwxyz"

func _frames(n: int) -> void:
	for i in n: await get_tree().process_frame

func _libs() -> Dictionary:
	var out := {}
	for key in LIBS:
		var lib := load(LIBS[key]) as AnimationLibrary
		var clips := []
		var names := lib.get_animation_list()
		var sorted: Array = Array(names)
		sorted.sort()
		for n in sorted:
			var an := lib.get_animation(n)
			var bones := {}
			var kinds := {}
			for t in an.get_track_count():
				var path := str(an.track_get_path(t))
				var colon := path.rfind(":")
				bones[path.substr(colon + 1) if colon >= 0 else path] = true
				kinds[an.track_get_type(t)] = kinds.get(an.track_get_type(t), 0) + 1
			var meta := {}
			for m in an.get_meta_list():
				var v: Variant = an.get_meta(m)
				meta[str(m)] = [v.x, v.y] if v is Vector2 else v
			var b: Array = bones.keys()
			b.sort()
			clips.append({"name": n, "length": an.length, "loop": an.loop_mode, "tracks": an.get_track_count(),
				"track_types": kinds, "bones": b, "meta": meta})
		out[key] = {"path": LIBS[key], "clips": clips}
	return out

func _setup(kind: String, variant: String) -> Actor:
	var a := Actor.new()
	a.kind = kind
	a.variant = variant
	a.position = Vector3(randi() % 50, 0.02, 0)
	add_child(a)
	return a

func _locomotion(a: Actor, names: Array, full: bool) -> Dictionary:
	var out := ""
	var rates := {}
	var table := names
	var rise_list := [0.3, 0.9] if full else [0.9]
	var react_list := [0.0, 0.5] if full else [0.0]
	var shot_list := [0.0, 0.2] if full else [0.0]
	for kneel in [false, true]:
		a.kneel_pref = kneel
		for st in STATES:
			a.state = st
			for fl in [false, true]:
				a.fleeing = fl
				for cr in [false, true]:
					a.crouch_wanted = cr
					for cv in [false, true]:
						a.cover = cv
						for aim in [0.0, 1.0]:
							a.fx.aim_weight = aim
							for sp in SPEEDS:
								a.velocity = Vector3(sp, 0, 0)
								for sh in shot_list:
									a.shot_t = sh
									for ri in rise_list:
										a.rise_t = ri
										for re in react_list:
											a.react_t = re
											a.react_anim = "cb/hit_chest"
											a._cur_anim = ""
											a._process(0.0)
											var c: String = a._cur_anim
											var k := table.find(c)
											if k < 0:
												table.append(c)
												k = table.size() - 1
											out += LETTERS[k]
											if st != "rising" and re == 0.0 and sh == 0.0:
												rates[c + "@" + str(sp)] = a.anim.speed_scale
	return {"cells": out, "rates": rates}

func _body_pick() -> Dictionary:
	var body := PlayerBody.new()
	var res := []
	var speeds := [0.0, 0.3, 0.9, 1.6, 2.4, 3.0, 3.6, 5.1, 5.5, 7.0]
	for cur in ["", "run_forward"]:
		body._cur = cur
		for crouch in [0.0, 0.6]:
			for prone in [0.0, 0.6]:
				for floor in [true, false]:
					for sp in speeds:
						for deg in range(0, 360, 15):
							var rad := deg_to_rad(deg)
							# вперёд = −Z; deg считается от «вперёд» по часовой (вправо = +X)
							var v := Vector3(sin(rad) * sp, 0.0, -cos(rad) * sp)
							var r: Array = body.pick(v, crouch, prone, floor)
							res.append([r[0], r[1]])
	body.free()
	return {"speeds": speeds, "cells": res}

func _deaths(a: Actor) -> Array:
	var res := []
	var dirs := [Vector3(0, 0, 0), Vector3(1, 0, 0), Vector3(-1, 0, 0), Vector3(0, 0, 1), Vector3(0, 0, -1), Vector3(0.7, 0, 0.7), Vector3(-0.3, 0, -0.9), Vector3(0.02, 0, 0.01)]
	var i := 0
	for yaw in [0.0, 0.9, -2.2, 3.0]:
		for d in dirs:
			a.yaw = yaw
			seed(9000 + i)
			var clip: String = a._pick_death(d)
			res.append([9000 + i, yaw, [d.x, d.y, d.z], clip, a._death_yaw_to])
			i += 1
	return res

func _react() -> Array:
	var res := []
	for z in ["head", "torso", "arm", "leg"]:
		for s in range(4):
			seed(500 + s)
			var n := "hit_head" if z == "head" else ("hit_chest" if z == "torso" else ("hit_a" if randf() < 0.5 else "hit_b"))
			res.append([z, 500 + s, n])
	return res

func _ready() -> void:
	var out_path := "res://tests/vectors/clips.json"
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--dest="): out_path = arg.substr(7)
	var doc := {"schema": 1, "godot": Engine.get_version_info().string,
		"note": "Сгенерировано tools/unity-clips/export_clips.gd; вручную не править."}
	doc["libs"] = _libs()
	var models := {}
	for kind in Actor.MODELS: models[kind] = Actor.MODELS[kind]
	doc["models"] = models
	doc["states"] = STATES
	doc["speeds"] = SPEEDS
	var floor_body := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = Vector3(400, 1, 100)
	cs.shape = box
	floor_body.add_child(cs)
	floor_body.position.y = -0.5
	add_child(floor_body)
	seed(1234)
	var actors := {}
	for kind in Actor.MODELS:
		for variant in Actor.MODELS[kind]:
			actors[variant] = _setup(kind, variant)
	await _frames(3)
	var names: Array = []
	var loco := {}
	var idle := {}
	for variant in actors:
		var a: Actor = actors[variant]
		a.set_process(false)
		a.set_physics_process(false)
		a.fx.aim_weight = 0.0
		var res := _locomotion(a, names, variant in FULL)
		loco[variant] = {"full": variant in FULL, "kind": a.kind, "female": a.female, "cells": res.cells, "rates": res.rates}
		a.fleeing = false
		var ids := {}
		for fl in [false, true]:
			a.fleeing = fl
			ids["flee" if fl else "calm"] = a._idle_anim()
		idle[variant] = ids
	doc["names"] = names
	doc["locomotion"] = loco
	doc["idle"] = idle
	doc["body_pick"] = _body_pick()
	doc["deaths"] = _deaths(actors["Male_Adult_01"])
	doc["react"] = _react()
	doc["crowd_clips"] = ["idle_nervous_01", "run_neutral"]
	var f := FileAccess.open(out_path, FileAccess.WRITE)
	if f == null:
		printerr("[clips_export] не открыть ", out_path)
		get_tree().quit(1)
		return
	f.store_string(JSON.stringify(doc, "", true, true))
	f.close()
	print("[clips_export] OK → ", out_path, " клипов rb=", doc.libs.rb.clips.size(), " cb=", doc.libs.cb.clips.size(), " имён=", names.size())
	get_tree().quit()
