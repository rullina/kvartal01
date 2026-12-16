extends RefCounted
## Магазины и запас патронов оружия игрока (АК, ПМ): патроны в магазине, запас, ход перезарядки.
## Перезарядку запускает оружие (reload), здесь только счёт и таймер.

var mag_size := 30
var mag := 30
var reserve := 0
var t := -1.0          # перезарядка: сколько прошло, −1 — не идёт
var length := 0.0

func _init(size := 30, spare_mags := 6) -> void:
	mag_size = size; mag = size; reserve = size * spare_mags

func reloading() -> bool: return t >= 0.0

func can_reload() -> bool: return not reloading() and mag < mag_size and reserve > 0

func start(seconds: float) -> void:
	t = 0.0; length = maxf(seconds, 0.05)

func cancel() -> void: t = -1.0

## Идёт время перезарядки; true — магазин сменён именно на этом шаге.
func step(dt: float) -> bool:
	if t < 0.0: return false
	t += dt
	if t < length: return false
	var n := mini(mag_size - mag, reserve)
	mag += n; reserve -= n
	t = -1.0
	return true

## Забрать один патрон из магазина; false — магазин пуст или идёт перезарядка.
func take() -> bool:
	if mag <= 0 or reloading(): return false
	mag -= 1
	return true

func low() -> bool: return mag <= maxi(1, mag_size / 4)

## Надпись для HUD: «30 / 240» или «ПЕРЕЗАРЯДКА».
func text() -> String:
	return "ПЕРЕЗАРЯДКА" if reloading() else "%d / %d" % [mag, reserve]
