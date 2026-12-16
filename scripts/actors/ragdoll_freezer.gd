extends SkeletonModifier3D
## Снимает позу рэгдолла. Стоит в скелете после PhysicalBoneSimulator3D, поэтому на следующем
## обновлении скелета get_bone_pose() отдаёт позу, посчитанную физикой. Вне модификатора Godot
## возвращает скелету анимационную позу (см. pose_fx.gd), поэтому снять её можно только здесь.

signal captured

var armed := false
var ready_pose := false
var pose: Array[Transform3D] = []
var watch: Array = []            # узлы-хитбоксы: их позиции в момент снимка (контроль точности)
var watch_pos: Array[Vector3] = []

func arm() -> void:
	armed = true
	ready_pose = false

func _process_modification_with_delta(_delta: float) -> void:
	if not armed: return
	var sk := get_skeleton()
	if sk == null: return
	pose.resize(sk.get_bone_count())
	for i in sk.get_bone_count():
		pose[i] = sk.get_bone_pose(i)
	watch_pos.clear()
	for n in watch: watch_pos.append((n as Node3D).global_position)
	armed = false
	ready_pose = true
	captured.emit()
