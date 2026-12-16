extends "res://scripts/game.gd"
## Начало с контрольной точки для свободной игры и прямого запуска.
## Отдельный мир без гостей, транспорта игрока и режима неуязвимости.

func _ready() -> void:
	get_tree().set_meta("free_arrival", false)
	get_tree().set_meta("rollcall_opening", true)
	await super._ready()
	story.rifle_item.hide()
	story._set_phase("school")
	district.sky.freeze = true
	district.sky.set_time(0.11)
	player.give_weapon("ak", preload("res://scripts/weapons/ak.gd").new())
	player.give_weapon("pm", preload("res://scripts/weapons/pm.gd").new())
	player.reset_to(Transform3D(Basis(), SchoolDefense.PLAYER_SPOT), 0.0, -0.03)
	yarik.global_position = Vector3(2.3, SchoolDefense.F2, 4.6)
	episode.begin_defense()

func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed and not e.echo and player.controls_enabled:
		if e.physical_keycode == KEY_4: player.select("ak")
		if e.physical_keycode == KEY_5: player.select("pm")
	super._unhandled_input(e)
