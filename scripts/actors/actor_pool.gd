extends Node
## Пул заготовленных людей. Сборка актёра (FBX, материалы, 14 костей рэгдолла, IK, навигация)
## стоит 8–10 мс, на высадке отряда из 8 SWAT это ~80 мс одним хитчем. Пул собирает людей заранее,
## по одному за кадр, и выдаёт готовых.
##   ActorPool.warm(get_tree(), "swat", 12)        # заранее, например за кадры до высадки
##   var a = ActorPool.take(get_tree(), "swat", self, Vector3(...))   # вместо instantiate+configure+add_child
## Заготовки стоят под самим пулом с process_mode DISABLED, скрыты и далеко под картой.
## Вернуть живого в пул нельзя (намеренно): трупы остаются на сцене, их считает BodyManager.

const ActorScene := preload("res://scenes/actors/actor.tscn")
const PARK := Vector3(0, -900, 0)

var spare := {}           # kind -> Array актёров
var _queue: Array = []    # [kind, model]
var built := 0
var taken := 0
var missed := 0           # take() без заготовки (собрали на месте)

static func of(tree: SceneTree) -> Node:
	var p = tree.get_first_node_in_group("actor_pool")
	if p == null:
		p = (load("res://scripts/actors/actor_pool.gd") as GDScript).new()
		p.name = "ActorPool"
		p.add_to_group("actor_pool")
		tree.current_scene.add_child(p)
	return p

static func warm(tree: SceneTree, kind: String, n: int, model := "") -> void:
	var p = of(tree)
	for i in n: p._queue.append([kind, model])

static func take(tree: SceneTree, kind: String, parent: Node, pos := Vector3.ZERO, model := "") -> Node:
	return of(tree)._take(kind, parent, pos, model)

func count(kind: String) -> int:
	return (spare.get(kind, []) as Array).size() + _queue.filter(func(q): return q[0] == kind).size()

func _take(kind: String, parent: Node, pos: Vector3, model: String) -> Node:
	var list: Array = spare.get(kind, [])
	var a: Node = null
	for i in list.size():
		if model == "" or list[i].variant == model:
			a = list[i]; list.remove_at(i); break
	if a == null:
		missed += 1
		a = ActorScene.instantiate()
		a.configure(kind, model)
		parent.add_child(a)
		a.global_position = pos
		taken += 1
		return a
	a.reparent(parent, false)
	a.add_to_group("actor"); a.add_to_group(kind)
	a.process_mode = Node.PROCESS_MODE_INHERIT
	a.visible = true
	a.global_position = pos
	a.velocity = Vector3.ZERO
	taken += 1
	return a

func _process(_dt: float) -> void:
	if _queue.is_empty(): return
	var q: Array = _queue.pop_front()
	var a := ActorScene.instantiate()
	a.configure(q[0], q[1])
	a.process_mode = Node.PROCESS_MODE_DISABLED
	a.visible = false
	add_child(a)
	# пока заготовка стоит в пуле, её не должны считать живым SWAT/человеком (волны, звук, статистика)
	a.remove_from_group("actor"); a.remove_from_group(a.kind)
	a.global_position = PARK
	if not spare.has(q[0]): spare[q[0]] = []
	spare[q[0]].append(a)
	built += 1
