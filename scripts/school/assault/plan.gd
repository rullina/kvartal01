extends RefCounted
## План только для этой сцены. Положение игрока берём в момент объявления
## очередного отряда. После объявления сторона не меняется за его спиной.

enum Role { SHIELD, ASSAULT, GRENADIER, SNIPER }
const WAVES := [
	{"squads": 1, "gap": 0.0, "reaction": 1.45},
	{"squads": 2, "gap": 12.0, "reaction": 1.25},
	{"squads": 3, "gap": 8.0, "reaction": 1.05},
]
const F1 := 0.6
const F2 := 4.35
const DOOR := Vector3(1.5, F2, 6.0)
const MIN_SPAWN := 15.0
const STARTS := {
	"front": [Vector3(15.0, F1, 12.4), Vector3(16.0, F1, 12.5), Vector3(18.0, F1, 8.1), Vector3(20.1, F1, 7.4)],
	"back": [Vector3(-19.4, F2, -9.4), Vector3(-19.9, F2, -7.8), Vector3(-19.1, F2, -6.7)],
}
const ROUTES := {
	"front": [Vector3(13.6, F1, 8.4), Vector3(12.0, F1, 7.0), Vector3(10.4, F1, 6.4), Vector3(10.05, 2.475, 10.2),
		Vector3(9.2, 2.475, 11.4), Vector3(8.35, 2.475, 10.2), Vector3(8.35, F2, 6.4), Vector3(6.2, F2, 4.4)],
	"back": [Vector3(-19.4, F2, -5.0), Vector3(-19.7, F2, 1.4), Vector3(-19.5, F2, 4.0), Vector3(-9.0, F2, 4.0)],
}

static func other(side: String) -> String:
	return "back" if side == "front" else "front"

static func prefer(wave: int, squad: int, player: Vector3) -> String:
	var left := player.x < DOOR.x
	if absf(player.x - DOOR.x) < 1.0: left = wave != 2
	var side := "front" if left else "back"
	return side if squad % 2 == 0 else other(side)

## Прозрачное окно не считается укрытием при появлении. Преграда должна
## скрывать и голову, и плечи. Дистанция действует даже сквозь перекрытие.
static func concealed(camera: Camera3D, start: Vector3) -> bool:
	if camera.global_position.distance_squared_to(start + Vector3.UP * 1.5) < MIN_SPAWN * MIN_SPAWN:
		return false
	var space := camera.get_world_3d().direct_space_state
	for offset in [Vector3(0, 1.8, 0), Vector3(0.35, 1.2, 0), Vector3(-0.35, 1.2, 0), Vector3.UP * 0.2]:
		var point: Vector3 = start + offset
		if not camera.is_position_in_frustum(point): continue
		var q := PhysicsRayQueryParameters3D.create(camera.global_position, point, 1)
		var hit := space.intersect_ray(q)
		# Стекло пропускает взгляд. Перепроверяем, есть ли за ним стена.
		if hit and hit.collider.has_method("shatter"):
			q.exclude = [hit.collider.get_rid()]
			hit = space.intersect_ray(q)
		if hit.is_empty() or hit.collider.has_method("shatter"): return false
	return true

static func spawn_point(game: Node, side: String) -> Vector3:
	for p: Vector3 in STARTS[side]:
		if game.player.global_position.distance_squared_to(p) < MIN_SPAWN * MIN_SPAWN: continue
		if not concealed(game.player.cam, p): continue
		var q := PhysicsRayQueryParameters3D.create(p + Vector3.UP, p - Vector3.UP * 0.25, 1)
		var floor_hit: Dictionary = game.get_world_3d().direct_space_state.intersect_ray(q)
		if floor_hit and absf(floor_hit.position.y - p.y) < 0.15: return p + Vector3.UP * 0.05
	return Vector3.INF
