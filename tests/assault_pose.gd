extends SceneTree
## На программном Vulkan кадр иногда длиннее секунды. Проверяем реакцию
## скелета при таком шаге без зависимости от скорости тестовой машины.
const Pose := preload("res://scripts/actors/pose_fx.gd")

func _initialize() -> void:
	call_deferred("_run")

func _run() -> void:
	var actor := Node3D.new()
	root.add_child(actor)
	var rig := Skeleton3D.new()
	actor.add_child(rig)
	rig.add_bone("Bip01 Spine2")
	var fx := Pose.new()
	fx.setup(Pose.EARLY, actor)
	rig.add_child(fx)
	var failures := 0
	for dt in [1.0/60.0, 0.18, 0.5, 1.2]:
		fx.kick(0, Vector3.RIGHT, 12.0)
		for i in ceili(2.0 / dt):
			fx._early(rig, dt)
			if not rig.get_bone_global_pose(0).is_finite(): failures += 1
		if not fx._springs.is_empty(): failures += 1
		fx._springs.clear()
		print("[spring] %.3f s, failures=%d" % [dt, failures])
	actor.free()
	quit(failures)
