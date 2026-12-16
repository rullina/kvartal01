extends StaticBody3D
## Два слуховых окна на скате существующего дома через дорогу.
## За каждой боковиной есть место для скрытого появления и ухода актёра.

const POSTS := [Vector3(1.65, 4.45, 62.85), Vector3(-3.55, 4.45, 62.85)]
const HIDE := Vector3(1.27, 0.0, 0.0)
const METAL := Color("586571")
const TRIM := Color("bbb7ac")

func build(material: Material) -> void:
	name = "Dormers"
	collision_layer = 1
	collision_mask = 0
	var kit := SchoolMeshKit.new()
	for p: Vector3 in POSTS:
		_part(kit, p + Vector3(0, -0.54, 0), Vector3(3.8, 1.08, 1.65), METAL)
		_part(kit, p + Vector3(0, 1.04, 0.8), Vector3(3.8, 2.1, 0.1), Color("262d31"))
		_part(kit, p + Vector3(0, 2.11, 0), Vector3(4.1, 0.18, 2.05), METAL)
		_part(kit, p + Vector3(0, 0.42, -0.8), Vector3(3.8, 0.84, 0.12), TRIM)
		kit.box(p + Vector3(0, 0.85, -0.86), Vector3(3.85, 0.05, 0.34), METAL)
		for s in [-1.0, 1.0]:
			_part(kit, p + Vector3(s * 1.85, 1.0, 0), Vector3(0.1, 2.0, 1.6), METAL)
			_part(kit, p + Vector3(s * 1.36, 1.42, -0.8), Vector3(1.08, 1.16, 0.12), TRIM)
			kit.box(p + Vector3(s * 0.82, 1.42, -0.86), Vector3(0.08, 1.16, 0.12), METAL)
	var detail := MeshInstance3D.new()
	detail.mesh = kit.commit(material)
	add_child(detail)

func _part(kit: SchoolMeshKit, p: Vector3, size: Vector3, color: Color) -> void:
	kit.box(p, size, color)
	var collider := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = size
	collider.shape = box
	collider.position = p
	add_child(collider)
