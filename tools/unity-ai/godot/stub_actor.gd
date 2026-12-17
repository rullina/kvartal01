extends Node3D
## Заглушка актёра для золотой сверки ИИ: только то, что читают police_ai.gd и crowd.gd.
## Движение простое и такое же, как в тестовой заглушке C# (Kvartal.Actors.AI.Tests/Fakes.cs):
## идёт к цели по прямой с постоянной скоростью, у цели останавливается (0,45 м), у укрытия приседает.
const Rng := preload("res://tools/unity-ai/godot/xrng.gd")
const SPEED := [1.4, 3.5, 6.0]

signal got_up(actor: Node)
signal arrived(actor: Node)

var kind := "civilian"
var alive := true
var state := "idle"          # idle | move | down | knocked | rising
var fleeing := false
var has_goal := false
var crouch_wanted := false
var goal := Vector3.ZERO
var pace := 1
var cover := false
var yaw := 0.0
var aim_node: Node3D = null
var aim_hold := false
var shots := 0
var scream := 0.0

func configure(k: String, _model := "") -> void:
	kind = k

func run_to(pos: Vector3) -> void:
	_go(pos, 2 if fleeing else 1, false)

func take_cover(pos: Vector3) -> void:
	_go(pos, 1, true)

func shoot_at(target: Node3D) -> void:
	aim_node = target
	if target == null or not alive: return
	shots += 3 if kind == "swat" else 1 + int(Rng.f() < 0.45)

func aim_at(target: Node3D, hold := true) -> void:
	aim_node = target
	aim_hold = hold

func panic(from_pos: Vector3) -> void:
	if not alive or kind != "civilian": return
	var first := not fleeing
	fleeing = true
	var away := global_position - from_pos; away.y = 0
	if away.length() < 0.1: away = Vector3(Rng.f() - 0.5, 0, Rng.f() - 0.5)
	away = away.normalized().rotated(Vector3.UP, Rng.rr(-0.8, 0.8))
	if first: scream = Rng.rr(0.1, 1.2)
	_go(global_position + away * Rng.rr(14.0, 28.0), 2, false)

func is_down() -> bool:
	return state == "down" or state == "knocked"

func _go(pos: Vector3, p: int, c: bool) -> void:
	if not alive: return
	goal = pos; has_goal = true; pace = p; cover = c
	crouch_wanted = false

## Один физический шаг движения (вызывает сценарий после ИИ).
func step(dt: float) -> void:
	if not alive or not has_goal or state == "rising": return
	var rest := goal - global_position; rest.y = 0
	if rest.length() < 0.45:
		has_goal = false
		if cover: crouch_wanted = true
		arrived.emit(self)
	else:
		var d: float = min(SPEED[pace] * dt, rest.length())
		global_position += rest.normalized() * d
