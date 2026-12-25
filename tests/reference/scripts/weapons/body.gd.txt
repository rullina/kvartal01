class_name PlayerBody
extends Node3D
## Тело игрока от первого лица: ноги, таз и тень. Модель Rocketbox Police_Male_02 (MIT) и боевые анимации
## из rocketbox_combat.res (ходьба и бег по сторонам, присед, спринт). Выше пояса тело схлопнуто (кость Spine2
## масштабом 0), поэтому, посмотрев вниз, игрок видит ноги и ремень, но не изнутри грудь и голову.
## Рядом стоит второй экземпляр целиком, он только отбрасывает тень (в кадр не попадает). Лёжа ноги не видны,
## но тень на земле лежит.
## Скрипт добавляется игроку одной строкой в player.gd (_ready) и ничего не знает о сценах.

const MODEL := "res://assets/characters/Police_Male_02/Police_Male_02.fbx"
const COMBAT := "res://assets/characters/anims/rocketbox_combat.res"
const CHAR_DIR := "res://assets/characters/Police_Male_02/"
const BACK := 0.2             # тело сдвинуто назад от камеры, чтобы грудь не лезла в кадр
const PRONE_BACK := 1.55      # лёжа ноги тянутся назад от головы

var player: Node3D
var view: Rig                 # видимое тело (без верха)
var shade: Rig                # полное тело, только тень
var _cur := ""
var _speed_scale := 1.0

class Rig:
	var model: Node3D
	var skel: Skeleton3D
	var anim: AnimationPlayer
	var mods: Array = []

static var _mat_cache := {}

class Collapse extends SkeletonModifier3D:
	var bone := -1
	var on := true
	func _skeleton_changed(_o: Skeleton3D, n: Skeleton3D) -> void:
		if n: bone = n.find_bone("Bip01 Spine2")
	func _process_modification() -> void:
		var sk := get_skeleton()
		if sk == null or bone < 0 or not on: return
		sk.set_bone_pose_scale(bone, Vector3(0.001, 0.001, 0.001))

func _ready() -> void:
	name = "Body"
	player = get_parent() as Node3D
	if player == null or not ResourceLoader.exists(MODEL):
		set_process(false); return
	view = _make_rig(true)
	shade = _make_rig(false)
	# в кадр попадает только видимый вариант, тенью занимается второй
	for mi in view.skel.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	for mi in shade.skel.find_children("*", "MeshInstance3D", true, false):
		(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_SHADOWS_ONLY
	_play("idle", 0.0)

func _make_rig(collapse: bool) -> Rig:
	var r := Rig.new()
	var holder := Node3D.new(); add_child(holder)
	r.model = (load(MODEL) as PackedScene).instantiate()
	r.model.rotation.y = PI            # модель смотрит в +Z, игрок вперёд в −Z
	holder.add_child(r.model)
	r.skel = r.model.get_node("Skeleton3D")
	r.anim = r.model.get_node("AnimationPlayer")
	if ResourceLoader.exists(COMBAT):
		r.anim.add_animation_library("cb", load(COMBAT))
	for att in r.skel.find_children("*", "BoneAttachment3D", false, false):
		att.queue_free()
	for mi in r.skel.find_children("*", "MeshInstance3D", true, false):
		_apply_materials(mi as MeshInstance3D)
	if collapse:
		var c := Collapse.new(); c.name = "Collapse"
		r.skel.add_child(c)
		r.mods.append(c)
	return r

func _apply_materials(mi: MeshInstance3D) -> void:
	for s in mi.mesh.get_surface_count():
		var src := mi.mesh.surface_get_material(s)
		var sname := src.resource_name if src else ""
		if sname == "": continue
		if not _mat_cache.has(sname):
			var m := StandardMaterial3D.new()
			var base := CHAR_DIR + sname
			m.albedo_texture = _tex(base + "_color")
			m.roughness = 0.8
			var nrm := _tex(base + "_normal")
			if nrm:
				m.normal_enabled = true; m.normal_texture = nrm; m.normal_scale = 0.8
			if sname.ends_with("_opacity"):
				m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
				m.alpha_scissor_threshold = 0.45
				m.cull_mode = BaseMaterial3D.CULL_DISABLED
			_mat_cache[sname] = m
		mi.set_surface_override_material(s, _mat_cache[sname])

func _tex(base: String) -> Texture2D:
	for ext in [".jpg", ".png"]:
		if ResourceLoader.exists(base + ext): return load(base + ext)
	return null

## Какой клип играть: сторона движения относительно взгляда, темп и стойка.
func pick(local_v: Vector3, crouch: float, prone: float, on_floor: bool) -> Array:
	var sp := Vector2(local_v.x, local_v.z).length()
	if prone > 0.5: return ["crouch_walk" if sp > 0.2 else "crouch_idle", clampf(sp / 0.9, 0.3, 1.0)]
	if crouch > 0.5:
		if sp < 0.25: return ["crouch_idle", 1.0]
		return ["crouch_walk", clampf(sp / 1.9, 0.5, 1.6)]
	if not on_floor: return [_cur if _cur != "" else "idle", 1.0]
	if sp < 0.25: return ["idle", 1.0]
	var fwd := -local_v.z            # вперёд = −Z
	var side := local_v.x
	var d := ""
	if absf(fwd) >= absf(side) * 1.6: d = "forward" if fwd > 0.0 else "backward"
	elif absf(side) >= absf(fwd) * 1.6: d = "right" if side > 0.0 else "left"
	else: d = ("forward" if fwd > 0.0 else "backward") + ("right" if side > 0.0 else "left")
	if sp > 5.2 and d == "forward": return ["sprint", clampf(sp / 5.4, 0.8, 1.3)]
	if sp > 2.3: return ["run_" + d, clampf(sp / 3.6, 0.7, 1.6)]
	return ["walk_" + d, clampf(sp / 1.5, 0.5, 1.7)]

func _play(clip: String, blend := 0.2) -> void:
	var full := "cb/" + clip
	for r in [view, shade]:
		if r.anim.has_animation(full):
			if r.anim.current_animation != full: r.anim.play(full, blend)
			elif blend == 0.0: r.anim.play(full, 0.0)
	_cur = clip

func _process(_dt: float) -> void:
	if player == null or view == null: return
	var hide_all: bool = player.is_downed or player.climbing or player.in_hatch or player.inspecting or not player.visible
	visible = not hide_all
	if hide_all: return
	var prone: float = player.prone
	var crouch: float = player.crouch
	# поворот тела по взгляду, сдвиг назад от камеры; лёжа — тело вытянуто назад и лежит на животе
	global_rotation = Vector3(0, player.yaw, 0)
	var fwd := Vector3(-sin(player.yaw), 0, -cos(player.yaw))
	global_position = player.global_position - fwd * lerpf(BACK, -PRONE_BACK, prone) + Vector3(0, 0.14 * prone, 0)
	for r in [view, shade]:
		r.model.get_parent().rotation = Vector3(-prone * PI / 2.0, 0, 0)
	view.model.get_parent().visible = prone < 0.35        # лёжа ног в кадре нет
	var lv: Vector3 = Basis(Vector3.UP, -player.yaw) * player.velocity
	var p: Array = pick(lv, crouch, prone, player.is_on_floor())
	if p[0] != _cur: _play(p[0])
	_speed_scale = lerpf(_speed_scale, p[1], 0.2)
	for r in [view, shade]: r.anim.speed_scale = _speed_scale
