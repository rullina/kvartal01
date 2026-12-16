extends "res://tests/integration.gd"
## Передача винтовки Яриком на крыше (сборка 27): E у винтовки → Ярик несёт её в крыле → игрок получает оружие.
func _ready():
	await _start_world()
	check(story.phase == "intro", "intro phase")
	player.reset_to(Transform3D(Basis(), story.rifle_item.global_position + Vector3(0, 0.1, 1.2)), 0.0, 0.0)
	await wait_frames(20)
	await tap(KEY_E)
	var seen_in_hand := false
	var t := 0
	while story.phase == "intro" and t < 900:
		await get_tree().physics_frame; t += 1
		if is_instance_valid(story.rifle_item) and story.rifle_item.get_parent() == yarik.hand_l and story.rifle_item.visible: seen_in_hand = true
	check(seen_in_hand, "rifle seen in Yarik's wing")
	check(story.phase == "choice" and player.weapons.has("rifle"), "player received the rifle from Yarik (%.1fs)" % (t / 60.0))
	print("[handover] failures=", failures)
	get_tree().quit(failures)
