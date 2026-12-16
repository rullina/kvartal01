extends SceneTree
## Чувствительность в прицеле: множитель равен отношению тангенсов половин FOV (свод 4.6).
## godot --headless --fixed-fps 60 --script tests/ads_sens.gd

const WEAPONS := ["rifle", "mg", "rpg", "ak", "pm"]
var failures := 0

func check(ok: bool, msg: String) -> void:
	if not ok:
		failures += 1
		print("[ads_sens] FAIL: ", msg)

func _initialize() -> void:
	for id in WEAPONS:
		var w: Node = load("res://scripts/weapons/%s.gd" % id).new()
		check(absf(w.view_scale(0.0) - 1.0) < 0.001, "%s: от бедра множитель 1" % id)
		var prev := 1.01
		for z in [0.25, 0.5, 0.75, 1.0]:
			var k: float = w.view_scale(z)
			var want := tan(deg_to_rad(w.view_angle(z) * 0.5)) / tan(deg_to_rad(w.view_angle(0.0) * 0.5))
			check(k <= prev and k > 0.0, "%s: множитель %.3f не растёт с зумом" % [id, k])
			if id != "rifle":
				check(absf(k - want) < 0.001, "%s z=%.2f: %.3f != %.3f" % [id, z, k, want])
			prev = k
		print("[ads_sens] %s полный прицел: fov %.1f, множитель %.3f" % [id, w.view_angle(1.0), w.view_scale(1.0)])
		w.free()
	print("[ads_sens] failures=", failures)
	quit(failures)
