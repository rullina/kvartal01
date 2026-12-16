extends Node3D
## Анимированные руки с оружием от первого лица: один glb со скином и AnimationPlayer
## (Sketchfab, CC BY, источники в credits/weapons.md). Модель поворачивается стволом в −Z,
## приводится к метрам и сдвигается так, чтобы кость-ориентир (origin_bone) в позе idle
## оказалась в нуле — как у процедурных моделей оружия.
##
## cfg:
##   path         — res://…glb
##   scale        — множитель размера
##   yaw          — поворот вокруг Y, рад (ствол модели смотрит в +Z → PI)
##   origin_bone  — подстрока имени кости (или список подстрок — берётся середина) в позе idle → начало координат
##   offset       — добавочный сдвиг после центрирования (метры)
##   hide         — имена узлов, которые прячем (запасной магазин, лишние части)
##   roles        — роль → имя анимации (String) или {anim, from, to} — отрезок общей анимации
##                  (если все движения склеены в одну дорожку): idle, walk, run, draw, shot, reload…
##   loops        — роли с зацикливанием
##   hide_mesh    — подстроки имён мешей glb, которые прячем (родное оружие пака)
##   tint         — {часть имени материала: Color}: перекрасить (манекенные белые рукава → оливковые)
##   attach       — {path, bone, pos, rot, scale}: чужая модель оружия на кость (для ПКМ)

var cfg := {}
var root: Node3D
var ap: AnimationPlayer
var skel: Skeleton3D
var roles := {}
var role := ""
var lock := 0.0

func setup(c: Dictionary) -> bool:
	cfg = c
	var ps := load(String(cfg.get("path", ""))) as PackedScene
	if ps == null: return false
	root = ps.instantiate()
	add_child(root)
	for n in root.find_children("*", "AnimationPlayer", true, false): ap = n
	for n in root.find_children("*", "Skeleton3D", true, false): skel = n
	if ap == null or skel == null: return false
	roles = cfg.get("roles", {})
	for r in cfg.get("loops", []):
		if has_role(r) and not _is_section(r):
			ap.get_animation(_anim(r)).loop_mode = Animation.LOOP_LINEAR
	for hn in cfg.get("hide", []):
		var h := root.find_child(String(hn), true, false)
		if h: (h as Node3D).visible = false
	for mi in root.find_children("*", "MeshInstance3D", true, false):
		for pat in cfg.get("hide_mesh", []):    # по имени меша в glb (Object_N ничего не говорит)
			if mi.mesh and String(pat) in mi.mesh.resource_name.to_lower(): (mi as MeshInstance3D).visible = false
	for mi in root.find_children("*", "MeshInstance3D", true, false):
		var m := mi as MeshInstance3D
		m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		m.extra_cull_margin = 4.0   # скин с большим bind-AABB: не пропадать у краёв кадра
	_tint(cfg.get("tint", {}))
	ap.playback_default_blend_time = 0.12
	_place()
	_attach()
	play("idle")
	return true

func _place() -> void:
	var s: float = cfg.get("scale", 1.0)
	play("idle"); ap.advance(0.0)
	var o := Vector3.ZERO
	var pats = cfg.get("origin_bone", "")
	if pats is String: pats = [pats] if pats != "" else []
	var found := 0
	for pat in pats:
		for i in skel.get_bone_count():
			if skel.get_bone_name(i).to_lower().contains(String(pat).to_lower()):
				o += (root.global_transform.affine_inverse() * skel.global_transform * skel.get_bone_global_pose(i)).origin
				found += 1
				break
	if found > 0: o /= found
	# в корне glb модель уже стоит стволом в +Z (проверено на снимках), поэтому только поворот и масштаб
	var b := Basis(Vector3.UP, float(cfg.get("yaw", PI))) * Basis.from_euler(Vector3(deg_to_rad(float(cfg.get("pitch", 0.0))), 0, 0))
	b = Basis(b.x * s, b.y * s, b.z * s)
	transform = Transform3D(b, -(b * o) + Vector3(cfg.get("offset", Vector3.ZERO)))

func _tint(tints: Dictionary) -> void:
	if tints.is_empty(): return
	for mi in root.find_children("*", "MeshInstance3D", true, false):
		var m := mi as MeshInstance3D
		for i in m.mesh.get_surface_count():
			var bm := m.get_active_material(i) as BaseMaterial3D
			if bm == null: continue
			for key in tints:
				if bm.resource_name.contains(String(key)):
					var d: BaseMaterial3D = bm.duplicate()
					d.albedo_color = d.albedo_color * (tints[key] as Color)
					m.set_surface_override_material(i, d)

## Сторонняя модель (ПКМ в руках из пака АК) крепится к кости оружия и двигается вместе с ней.
## Положение задаётся как у статичной модели — в системе оружия (стволом в −Z) в позе idle:
## pos, rot (Euler, рад), scale; на кость пересчитывается один раз.
func _attach() -> void:
	var a: Dictionary = cfg.get("attach", {})
	if a.is_empty(): return
	var ps := load(String(a.path)) as PackedScene
	if ps == null: return
	var bi := skel.find_bone(String(a.bone))
	if bi < 0: return
	var ba := BoneAttachment3D.new()
	skel.add_child(ba)
	ba.bone_name = String(a.bone)
	var m: Node3D = ps.instantiate()
	ba.add_child(m)
	play("idle"); ap.advance(0.0)
	var bone_in_model := transform * (root.global_transform.affine_inverse() * skel.global_transform * skel.get_bone_global_pose(bi))
	var want := Transform3D(Basis.from_euler(a.get("rot", Vector3.ZERO)).scaled(Vector3.ONE * float(a.get("scale", 1.0))), a.get("pos", Vector3.ZERO))
	m.transform = bone_in_model.affine_inverse() * want
	for n in m.find_children("*", "Node3D", true, false):
		for pat in a.get("hide", []):
			if String(pat) in n.name.to_lower(): (n as Node3D).visible = false
	for mi in m.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	attached = m
var attached: Node3D

func _is_section(r: String) -> bool:
	return roles.get(r) is Dictionary

func _anim(r: String) -> String:
	var v = roles[r]
	return String(v.get("anim", "")) if v is Dictionary else String(v)

func has_role(r: String) -> bool:
	return roles.has(r) and ap != null and ap.has_animation(_anim(r))

## Играет роль; возвращает её длительность в секундах (с учётом speed).
func play(r: String, speed := 1.0, hold := false) -> float:
	if not has_role(r): return 0.0
	var anim := _anim(r)
	role = r
	var len := ap.get_animation(anim).length
	if _is_section(r):
		var v: Dictionary = roles[r]
		var a := float(v.get("from", 0.0)); var b := float(v.get("to", len))
		ap.play_section(anim, a, b, -1.0, speed)
		len = b - a
	else:
		ap.play(anim, -1.0, speed)
	var t := len / maxf(speed, 0.01)
	if hold: lock = t * 0.92
	return t

## Разовая анимация (выстрел, смена оружия, перезарядка): пока идёт, ходьба не перебивает.
func play_once(r: String, speed := 1.0) -> float:
	return play(r, speed, true)

func update(moving: bool, running: bool, dt: float) -> void:
	if ap == null: return
	ap.speed_scale = 1.0 / maxf(Engine.time_scale, 0.01)   # оружие идёт в реальном времени
	if lock > 0.0:
		lock -= dt
		return
	# отрезки общей дорожки не зацикливаются сами
	if _is_section(role) and role in cfg.get("loops", []) and not ap.is_playing():
		play(role)
	var want := "idle"
	if moving: want = "run" if (running and has_role("run")) else ("walk" if has_role("walk") else "idle")
	if want != role: play(want)
