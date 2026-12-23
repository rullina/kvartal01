extends Node
## Разрушение снаружи школы без правки карты: лавки, ящики и рубероид на крыше, скамейки запасных,
## бетонные блоки и заборы квартала ломаются от взрывов (apply_blast, группа destructible),
## а лёгкие — и от пуль (пулемёт, вертолёт). Карта рисует всё MultiMesh-ами: экземпляры внутри
## сломанного предмета прячутся, вместо них летит RigidBody с теми же мешами (слой 5).

## Прочность от пуль в «попаданиях винтовки» (пулемёт ×0.6, вертолёт ×1.2). 0 — только взрыв.
const KINDS := {
	"Bench": 14.0, "RoofCrate": 4.0, "RoofFelt": 6.0, "RoofPallet": 10.0, "Dugout": 22.0, "Blocks": 0.0,
}
const SRC := {"rifle": 1.0, "mg": 0.6, "gunship": 1.2, "heli": 0.8, "police": 0.25}
const FENCE_HP := 6.0           # попаданий на пролёт забора
const FENCE_GAP := 1.6          # полуширина пролома в заборе, м

var district: Node3D
var targets: Array[Dictionary] = []    # {body, kind, xf (Transform3D центра), half, hp, inst: [[mm, idx, xf, col]]}
var fences: Array[Dictionary] = []     # {xf, half, gaps: Array[Vector2], shape, inst, hp: Dictionary}
var fence_body: StaticBody3D
var meshes: Array[MultiMeshInstance3D] = []

func setup(d: Node3D) -> void:
	district = d
	add_to_group("destructible")
	for n in d.find_children("*", "MultiMeshInstance3D", true, false):
		if (n as MultiMeshInstance3D).is_visible_in_tree(): meshes.append(n)
	var cover := d.get_node_or_null("Cover")
	if cover:
		for b in cover.get_children():
			if not (b is StaticBody3D): continue
			var cs := _first_box(b)
			if cs == null: continue
			var kind := _kind(b.name, (cs.shape as BoxShape3D).size)
			if kind == "": continue
			var xf: Transform3D = cs.global_transform
			var half: Vector3 = (cs.shape as BoxShape3D).size * 0.5
			var t := {"body": b, "kind": kind, "xf": xf, "half": half, "hp": KINDS[kind], "broken": false}
			t.inst = _collect(xf, half + Vector3(0.12, 0.12, 0.12))
			targets.append(t)
			b.set_script(preload("res://scripts/school/breakable_hits.gd"))
			b.set_meta("breaker", self)
	fence_body = d.get_node_or_null("Col_fence")
	if fence_body:
		for cs in fence_body.get_children():
			if not (cs is CollisionShape3D and cs.shape is BoxShape3D): continue
			var xf: Transform3D = cs.global_transform
			var half: Vector3 = (cs.shape as BoxShape3D).size * 0.5
			fences.append({"xf": xf, "half": half, "gaps": [], "shapes": [cs], "hp": {},
				"inst": _collect(xf, half + Vector3(0.05, 0.1, 0.12))})
		fence_body.set_script(preload("res://scripts/school/breakable_hits.gd"))
		fence_body.set_meta("breaker", self)
	print("[breaker] предметов %d, заборов %d" % [targets.size(), fences.size()])

func _kind(n: String, size := Vector3.ZERO) -> String:
	var clean := n.trim_prefix("@")
	for k in KINDS:
		if clean.begins_with(k): return k
	# одноимённые узлы Godot переименовывает в @StaticBody3D@N — узнаём по размеру укрытия
	var s := size
	if s.is_equal_approx(Vector3(2.24, 1.04, 0.62)): return "Bench"
	if s.is_equal_approx(Vector3(4.2, 1.15, 1.0)): return "Dugout"
	if s.is_equal_approx(Vector3(2.4, 1.2, 0.6)): return "Blocks"
	if max(s.x, max(s.y, s.z)) <= 0.95 and s.x > 0.5 and abs(s.x - s.z) < 0.01 and abs(s.x - s.y) < 0.01: return "RoofCrate"
	return ""

func _first_box(b: Node) -> CollisionShape3D:
	for c in b.get_children():
		if c is CollisionShape3D and c.shape is BoxShape3D: return c
	return null

## Экземпляры MultiMesh карты, чьи центры лежат внутри повёрнутого бокса.
func _collect(xf: Transform3D, half: Vector3) -> Array:
	var out: Array = []
	var inv := xf.affine_inverse()
	var reach := half.length() + 0.5
	for mi in meshes:
		var mm := mi.multimesh
		if mm == null: continue
		var aabb := mi.global_transform * mi.get_aabb()
		if not aabb.grow(reach).has_point(xf.origin) and not aabb.intersects(AABB(xf.origin - Vector3.ONE * reach, Vector3.ONE * reach * 2)): continue
		for k in mm.instance_count:
			var ixf: Transform3D = mi.global_transform * mm.get_instance_transform(k)
			var s := ixf.basis.get_scale()
			if max(s.x, max(s.y, s.z)) > half.length() * 2.2 + 0.5: continue   # что-то большое (земля, стена)
			var l := inv * ixf.origin
			if abs(l.x) <= half.x and abs(l.y) <= half.y and abs(l.z) <= half.z:
				out.append([mm, k, ixf, mm.get_instance_color(k) if mm.use_colors else Color.WHITE, mi.material_override])
	return out

# ------------------------------------------------------------ пули
func on_bullet(body: Node, info: Dictionary) -> void:
	var dmg: float = SRC.get(info.get("source", ""), 0.5)
	if body == fence_body:
		var f := _fence_at(info.position)
		if f.is_empty(): return
		var lx: float = (f.xf.affine_inverse() * (info.position as Vector3)).x
		var key := roundi(lx / (FENCE_GAP * 2.0))
		f.hp[key] = f.hp.get(key, 0.0) + dmg
		if f.hp[key] >= FENCE_HP: _break_fence(f, key * FENCE_GAP * 2.0, info.get("velocity", Vector3.ZERO) * 0.02)
		return
	for t in targets:
		if t.body == body and not t.broken and t.hp > 0.0:
			t.hp -= dmg
			if t.hp <= 0.0: _break(t, info.position - (info.get("velocity", Vector3.ZERO) as Vector3).normalized(), 3.0)

# ------------------------------------------------------------ взрывы
func apply_blast(pos: Vector3, power: float) -> void:
	var r := 5.0 * power + 1.5
	for t in targets:
		if t.broken: continue
		var d := _dist(t.xf, t.half, pos)
		var need := r * (0.45 if t.kind == "Blocks" else 1.0)
		if d < need: _break(t, pos, 9.0 * power * (1.0 - d / max(need, 0.1)) + 3.0)
	for f in fences:
		var d := _dist(f.xf, f.half, pos)
		if d < r:
			var lx: float = (f.xf.affine_inverse() * pos).x
			lx = clamp(lx, -f.half.x, f.half.x)
			_break_fence(f, lx, (Vector3.UP * 2.0))

func _dist(xf: Transform3D, half: Vector3, p: Vector3) -> float:
	var l := xf.affine_inverse() * p
	var q := Vector3(max(abs(l.x) - half.x, 0.0), max(abs(l.y) - half.y, 0.0), max(abs(l.z) - half.z, 0.0))
	return q.length()

func _fence_at(p: Vector3) -> Dictionary:
	var best := {}; var bd := 0.6
	for f in fences:
		var d := _dist(f.xf, f.half, p)
		if d < bd: bd = d; best = f
	return best

# ------------------------------------------------------------ поломка
func _hide(inst: Array) -> void:
	for it in inst:
		(it[0] as MultiMesh).set_instance_transform(it[1], Transform3D(Basis.from_scale(Vector3.ZERO), Vector3(0, -100, 0)))

func _rigid_from(inst: Array, center: Transform3D, half: Vector3, mass: float) -> RigidBody3D:
	var rb := RigidBody3D.new()
	rb.collision_layer = 1 << 4; rb.collision_mask = 1 | (1 << 4)
	rb.mass = mass
	var inv := center.affine_inverse()
	for it in inst:
		var mi := MeshInstance3D.new()
		mi.mesh = (it[0] as MultiMesh).mesh
		var m := StandardMaterial3D.new(); m.albedo_color = it[3]; m.roughness = 0.8
		mi.material_override = m
		mi.transform = inv * (it[2] as Transform3D)
		rb.add_child(mi)
	var cs := CollisionShape3D.new(); var sh := BoxShape3D.new(); sh.size = half * 2.0 * 0.9; cs.shape = sh
	rb.add_child(cs)
	add_child(rb)
	rb.global_transform = center
	get_tree().create_timer(10.0).timeout.connect(func():
		if is_instance_valid(rb) and rb.linear_velocity.length() < 0.3: rb.freeze = true)
	return rb

func _break(t: Dictionary, from: Vector3, power: float) -> void:
	t.broken = true
	print("[breaker] сломано: %s у %s (%d деталей)" % [t.kind, t.xf.origin, t.inst.size()])
	var b: StaticBody3D = t.body
	b.remove_from_group("cover")
	b.remove_from_group("bench")
	for c in b.get_children():
		if c is CollisionShape3D: c.set_deferred("disabled", true)
	_hide(t.inst)
	var mass := {"Bench": 30.0, "RoofCrate": 15.0, "RoofFelt": 25.0, "RoofPallet": 120.0, "Dugout": 80.0, "Blocks": 600.0}[t.kind] as float
	if t.kind == "Blocks":
		# бетонный блок раскалывается на 4 куска
		for i in 4:
			var h: Vector3 = t.half * Vector3(0.5, 0.5, 1.0)
			var off := Vector3((i % 2) - 0.5, (i / 2) - 0.5, 0) * Vector3(t.half.x, t.half.y, 0)
			var xf: Transform3D = t.xf * Transform3D(Basis(), off)
			var rb := _rigid_from([], xf, h, mass / 4.0)
			var mi := MeshInstance3D.new(); var bm := BoxMesh.new(); bm.size = h * 1.9; mi.mesh = bm
			var m := StandardMaterial3D.new(); m.albedo_color = Color(0.6, 0.6, 0.57); mi.material_override = m
			rb.add_child(mi)
			rb.apply_central_impulse((xf.origin - from).normalized() * power * rb.mass * 0.3 + Vector3.UP * rb.mass * 2.0)
	else:
		var rb := _rigid_from(t.inst, t.xf, t.half, mass)
		# ассеты-узлы (лавки Poly Haven) переносим в летящее тело
		for c in b.get_children():
			if c is Node3D and not (c is CollisionShape3D):
				var g := (c as Node3D).global_transform
				c.reparent(rb); (c as Node3D).global_transform = g
		var dir: Vector3 = (t.xf.origin - from).normalized() + Vector3(0, 0.6, 0)
		rb.apply_central_impulse(dir * power * mass * 0.35)
		rb.apply_torque_impulse(Vector3(randf() - 0.5, randf() - 0.5, randf() - 0.5) * mass * 3.0)
	if has_node("/root/Sfx"):
		get_node("/root/Sfx").play_at("metal" if t.kind in ["Bench", "Dugout"] else "stone", t.xf.origin, -2.0)

## Пролом в заборе вокруг точки lx (вдоль забора): прячем прутья, режем коллизию, летит секция.
func _break_fence(f: Dictionary, lx: float, push: Vector3) -> void:
	var g := Vector2(lx - FENCE_GAP, lx + FENCE_GAP)
	for e in f.gaps:
		if g.x < e.y and g.y > e.x: return   # уже сломано
	f.gaps.append(g)
	var inv: Transform3D = f.xf.affine_inverse()
	var gone: Array = []
	var keep: Array = []
	for it in f.inst:
		var l: Vector3 = inv * (it[2] as Transform3D).origin
		var sc: Vector3 = (it[2] as Transform3D).basis.get_scale()
		if l.x > g.x and l.x < g.y and max(sc.x, sc.z) < FENCE_GAP * 2.0: gone.append(it)
		else: keep.append(it)
	f.inst = keep
	_hide(gone)
	# коллизия: пересобрать куски между проломами
	for cs in f.shapes: (cs as Node).queue_free()
	f.shapes = []
	var cuts: Array = f.gaps.duplicate()
	cuts.sort_custom(func(a, b): return a.x < b.x)
	var start: float = -f.half.x
	var pieces: Array = []
	for c in cuts:
		if c.x > start: pieces.append(Vector2(start, c.x))
		start = max(start, c.y)
	if start < f.half.x: pieces.append(Vector2(start, f.half.x))
	for p in pieces:
		var cs := CollisionShape3D.new(); var sh := BoxShape3D.new()
		sh.size = Vector3(p.y - p.x, f.half.y * 2.0, f.half.z * 2.0); cs.shape = sh
		fence_body.add_child(cs)
		cs.global_transform = f.xf * Transform3D(Basis(), Vector3((p.x + p.y) * 0.5, 0, 0))
		f.shapes.append(cs)
	# сорванная секция
	var center: Transform3D = f.xf * Transform3D(Basis(), Vector3(lx, 0, 0))
	var rb := _rigid_from(gone, center, Vector3(FENCE_GAP * 0.9, f.half.y, 0.08), 40.0)
	rb.apply_central_impulse((push + Vector3(0, 1.5, 0)) * 40.0)
	rb.apply_torque_impulse(Vector3(randf() - 0.5, 0, randf() - 0.5) * 120.0)
	if has_node("/root/Sfx"): get_node("/root/Sfx").play_at("fence", center.origin, -2.0)
