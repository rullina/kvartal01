extends StaticBody3D
## Крышка люка как щит (поток «Ярик»): пули вертолёта по ней искрят и звенят, крышка вздрагивает.
## Ставится так: YarikLid.install(hatch) — подменяет скрипт у hatch.lid_body (StaticBody3D без скрипта).
signal struck(info: Dictionary)

var hits := 0
var _kick := 0.0
var pivot: Node3D
var _base := 0.0

static func install(hatch: Node) -> Node:
	var body: StaticBody3D = hatch.lid_body
	if body.get_script() != null: return body
	body.set_script(load("res://scripts/yarik/yarik_lid.gd"))
	body.set("pivot", hatch.lid_pivot)
	body.set_meta("surface", "metal")
	return body

func bullet_hit(info: Dictionary) -> bool:
	if pivot == null: return false
	hits += 1
	struck.emit(info)
	if _kick < 0.001: _base = pivot.rotation.z
	_kick = min(_kick + 0.9, 1.6)
	Sfx.play_at("metal", info.get("position", global_position), -8.0)
	return false      # дырку и искры рисует Ballistics

func _process(dt: float) -> void:
	if pivot == null or _kick <= 0.0: return
	_kick = max(0.0, _kick - dt * 5.0)
	pivot.rotation.z = _base + 0.025 * _kick * sin(Time.get_ticks_msec() * 0.06)
	if _kick <= 0.0: pivot.rotation.z = _base
