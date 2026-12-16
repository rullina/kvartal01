extends StaticBody3D
## Отдельная цель на демонстрационном столе. Меш и коллизия исчезают вместе.
func _ready() -> void:
	add_to_group("school_fuel")
	collision_mask = 0
	var kit := SchoolMeshKit.new()
	var amber := Color(0.32, 0.105, 0.027, 0.19)
	kit.rod(Vector3.DOWN * 0.14, Vector3.UP * 0.095, 0.083, amber, 16)
	kit.rod(Vector3.UP * 0.094, Vector3.UP * 0.13, 0.046, amber, 16)
	kit.rod(Vector3.UP * 0.12, Vector3.UP * 0.15, 0.05, Color(0.63,0.14,0.04,0.5), 16)
	kit.rod(Vector3.DOWN * 0.09, Vector3.UP * 0.04, 0.084, Color(0.84,0.78,0.59,0.8), 16)
	kit.box(Vector3(0.085,-0.02,0), Vector3(0.002,0.065,0.065), Color(0.78,0.1,0.02,0.6), Basis(Vector3.RIGHT, PI / 4))
	var mesh := MeshInstance3D.new()
	mesh.mesh = kit.commit(get_parent().props_mat)
	add_child(mesh)
	var shape := CollisionShape3D.new()
	var cylinder := CylinderShape3D.new()
	cylinder.radius = 0.085
	cylinder.height = 0.29
	shape.shape = cylinder
	add_child(shape)
