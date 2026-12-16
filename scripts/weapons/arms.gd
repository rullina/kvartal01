extends Node3D
## Руки от первого лица (сборка 21): рукава и перчатки из примитивов, привязаны к модели оружия
## и двигаются вместе с ней (отдача, покачивание, прицеливание). Правая — на рукоятке, левая — под цевьём.
## Конфиг на оружие: right = [кисть, локоть], left = [кисть, локоть] в системе координат модели оружия.

var sleeve_mat: StandardMaterial3D
var glove_mat: StandardMaterial3D
var right_pts: Array = []
var left_pts: Array = []

func _init(cfg: Dictionary = {}) -> void:
	name = "Arms"
	right_pts = cfg.get("right", [Vector3(0.0, -0.09, -0.05), Vector3(0.1, -0.3, 0.35)])
	left_pts = cfg.get("left", [Vector3(-0.01, -0.07, -0.42), Vector3(-0.22, -0.3, 0.1)])
	sleeve_mat = StandardMaterial3D.new()
	sleeve_mat.albedo_color = Color(0.2, 0.23, 0.15); sleeve_mat.roughness = 0.92
	glove_mat = StandardMaterial3D.new()
	glove_mat.albedo_color = Color(0.2, 0.14, 0.09); glove_mat.roughness = 0.7
	_arm(right_pts[0], right_pts[1], false)
	_arm(left_pts[0], left_pts[1], true)

func _seg(a: Vector3, b: Vector3, r: float, m: Material) -> void:
	var mi := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = r * 1.5; cm.bottom_radius = r; cm.height = a.distance_to(b)   # к локтю рукав шире
	cm.radial_segments = 14
	mi.mesh = cm; mi.material_override = m
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	mi.position = (a + b) * 0.5
	var up := (b - a).normalized()
	var ref := Vector3.RIGHT if absf(up.dot(Vector3.RIGHT)) < 0.9 else Vector3.FORWARD
	var x := ref.cross(up).normalized()
	mi.basis = Basis(x, up, x.cross(up).normalized())

func _arm(hand: Vector3, elbow: Vector3, left: bool) -> void:
	var dir := (elbow - hand).normalized()
	var wrist := hand + dir * 0.05
	_seg(hand + dir * 0.0, wrist, 0.024, glove_mat)                      # кисть
	_seg(elbow, wrist + dir * 0.015, 0.03, sleeve_mat)                  # предплечье в рукаве
	# пальцы: коробочка поперёк цевья/рукоятки
	var f := MeshInstance3D.new(); var bm := BoxMesh.new()
	bm.size = Vector3(0.05, 0.03, 0.075) if left else Vector3(0.04, 0.075, 0.05)
	f.mesh = bm; f.material_override = glove_mat
	f.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	f.position = hand + (Vector3(0, 0.02, 0) if left else Vector3(0, 0.0, -0.01))
	add_child(f)
