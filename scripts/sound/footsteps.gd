extends RefCounted
## Шаги игрока по покрытию под ногами (свод 9.4). Покрытие берётся лучом вниз и тем же `Weather.surface_of`,
## что у дождя: метка `surface`, группа `surface_*` или имя узла. Плитка, асфальт и бетон остаются на записях boot0/1,
## трава и листва, металл (крыша, кузов) и вода получают свои синтезированные шаги (tools/sound/steps.py).

const Weather := preload("res://scripts/sound/weather.gd")
const VARIANTS := {"grass": 4, "metal": 4, "water": 3, "wood": 4, "glass": 4, "gravel": 4}
const FALLBACK := "boot"
static var _last := {}

## Покрытие под ногами: "tile" (записи boot), "grass", "metal", "water", "wood", "glass" или "gravel".
static func ground(player: CharacterBody3D) -> String:
	var from := player.global_position + Vector3.UP * 0.3
	var q := PhysicsRayQueryParameters3D.create(from, from + Vector3.DOWN * 1.2, 1, [player.get_rid()])
	var r := player.get_world_3d().direct_space_state.intersect_ray(q)
	if r.is_empty(): return "tile"
	return kind_of(Weather.surface_of(r.collider))

## Соответствие типа поверхности погоды звуку шага.
static func kind_of(surface: String) -> String:
	match surface:
		"grass", "leaves": return "grass"
		"metal", "roof": return "metal"
		"water": return "water"
		"wood", "parquet": return "wood"
		"glass", "shards": return "glass"
		"gravel", "dirt", "soil": return "gravel"
	return "tile"

## Имя звука шага для покрытия; два одинаковых подряд не выдаём.
static func clip(kind: String) -> String:
	var n: int = VARIANTS.get(kind, 2)
	var base: String = ("step_" + kind) if VARIANTS.has(kind) else FALLBACK
	var i := randi() % n
	if i == _last.get(kind, -1): i = (i + 1 + randi() % maxi(1, n - 1)) % n
	_last[kind] = i
	return "%s%d" % [base, i]

## Громкость шага, дБ: бег громче ходьбы, присед и лёжа тише; ориентир — прежние -10 дБ.
static func volume_db(run: bool, crouch: float, prone: float) -> float:
	return -10.0 + (3.0 if run else 0.0) - 5.0 * clampf(crouch, 0.0, 1.0) - 6.0 * clampf(prone, 0.0, 1.0)
