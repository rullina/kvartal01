extends RefCounted
## Одна точка подключения потока «Ярик»: пистолет + ведущий.
##   var c := YarikCombat.setup(game)          # game.yarik, game.player уже есть
##   YarikCombat.lead_school_corridor(game, c) # Ярик бежит по коридору 2 этажа от люка
const Gun := preload("res://scripts/yarik/yarik_gun.gd")
const Leader := preload("res://scripts/yarik/yarik_leader.gd")
const Actions := preload("res://scripts/yarik/yarik_actions.gd")

## Подключает пистолет, ведущего и действия для кат-сцен. Возвращает {gun, leader, actions}.
static func setup(game: Node) -> Dictionary:
	var y: Node3D = game.yarik
	var gun: Node3D = y.get("gun") if y.get("gun") != null else Gun.attach(y)
	var empty: Array[Vector3] = []
	var leader: Node = Leader.attach(y, game.player, empty)
	var actions: Node = Actions.attach(y, game.player)
	actions.leader = leader
	return {"gun": gun, "leader": leader, "actions": actions}

## Ярик на пол под люком и бежит вдоль коридора 2 этажа к to_x; у окон иногда отстреливается.
static func lead_school_corridor(game: Node, c: Dictionary, to_x := 19.0, window_chance := 0.55) -> void:
	var leader: Node = c.leader
	var route := Leader.corridor_path(game.school, to_x)
	leader.set_path(route)
	leader.find_windows(game.school)
	leader.window_chance = window_chance
	leader.s = 0.0
	leader.go()
