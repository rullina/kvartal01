extends Node3D
## Сигналы попадания: синтезированные звуки не пустые и без клиппинга, различаются по длине и высоте,
## отметка на HUD выбирает форму по зоне и убийству, звук урона игрока не равен звуку попадания по врагу.
## godot --headless --fixed-fps 60 --quit-after 600 tests/hit_feedback.tscn

var failures := 0

func check(ok: bool, msg: String) -> void:
	if not ok:
		failures += 1
		print("[hit_feedback] FAIL: ", msg)

func _peak(w: AudioStreamWAV) -> float:
	var m := 0
	for i in w.data.size() / 2: m = maxi(m, absi(w.data.decode_s16(i * 2)))
	return m / 32768.0

func _ready() -> void:
	var cues: Dictionary = load("res://scripts/sound/hit_cues.gd").build()
	for n in ["hit_tick", "hit_head", "hit_kill", "hurt_player"]:
		check(cues.has(n), n + " есть")
		var w: AudioStreamWAV = cues[n]
		var pk := _peak(w)
		check(pk > 0.3 and pk < 0.95, "%s: пик %.2f вне 0,3–0,95" % [n, pk])
		check(w.get_length() > 0.04 and w.get_length() < 0.5, "%s: длина %.3f" % [n, w.get_length()])
		print("[hit_feedback] %s: %.3f с, пик %.2f" % [n, w.get_length(), pk])
	check(cues.hit_kill.get_length() > cues.hit_tick.get_length() * 2.0, "убийство заметно длиннее обычного щелчка")
	check(cues.hit_head.get_length() > cues.hit_tick.get_length(), "голова длиннее обычного щелчка")
	check(cues.hurt_player.get_length() > cues.hit_tick.get_length() * 3.0, "урон игроку заметно длиннее щелчка")

	var sfx := get_node("/root/Sfx")
	for n in ["hit_tick", "hit_head", "hit_kill", "hurt_player"]:
		check(sfx.streams.has(n), "Sfx знает " + n)
	check(sfx.has_method("hit_confirm") and sfx.has_method("hurt"), "у Sfx есть hit_confirm и hurt")
	sfx.hit_confirm("kill"); sfx.hurt(15.0)

	var hud: Control = load("res://scripts/hud.gd").new()
	add_child(hud)
	hud._on_hit({"source": "rifle", "is_target": true, "zone": "torso"})
	check(hud.marker_kind == "hit" and is_equal_approx(hud.marker, 1.0), "тело: обычная отметка")
	hud._on_hit({"source": "rifle", "is_target": true, "zone": "head"})
	check(hud.marker_kind == "head", "голова: отдельная форма")
	hud._on_hit({"source": "rifle", "is_target": true, "zone": "head", "killed": true})
	check(hud.marker_kind == "kill" and hud.marker > 1.0, "убийство: своя форма и дольше держится")
	hud.marker = 0.0
	hud._on_hit({"source": "rifle", "is_target": false})
	check(hud.marker == 0.0, "попадание в стену не даёт отметки")
	hud._on_hit({"source": "yarik", "is_target": true})
	check(hud.marker == 0.0, "выстрелы Ярика не дают отметки игроку")

	# актёр: пуля в голову не убивает слабым уроном, но передаёт зону; смертельная помечает killed
	var a = load("res://scenes/actors/actor.tscn").instantiate()
	a.position = Vector3(0, 0, 5); a.configure("swat"); add_child(a)
	for _i in 30: await get_tree().physics_frame
	var head: PhysicalBone3D = null
	for hb in a.hitboxes:
		if hb.zone == "head": head = hb
	check(head != null, "у актёра есть кость головы")
	if head:
		var info := {"position": head.global_position, "normal": Vector3.UP, "velocity": Vector3(0, 0, -80), "damage": 1.0, "source": "rifle"}
		head.bullet_hit(info)
		check(info.get("zone", "") == "head" and info.get("killed", true) == false, "слабое попадание в голову: зона head, не убит")
		info = {"position": head.global_position, "normal": Vector3.UP, "velocity": Vector3(0, 0, -80), "damage": 500.0, "source": "rifle"}
		head.bullet_hit(info)
		check(info.get("killed", false) == true, "смертельное попадание помечено killed")
		check(not a.alive, "актёр убит")
		print("[hit_feedback] актёр: зона %s, убит %s" % [info.get("zone"), info.get("killed")])
	print("[hit_feedback] failures=", failures)
	get_tree().quit(failures)
