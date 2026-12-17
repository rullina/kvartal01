extends RefCounted
## Детерминированный xorshift32: те же шаги, что в Kvartal.Actors.AI.XorShiftRandom (C#).
## Подменяет randf()/randf_range() в копиях police_ai.gd и crowd.gd, чтобы золотая сверка шла по одному потоку чисел.

static var s := 2463534242

static func seed_with(v: int) -> void:
	s = v & 0xFFFFFFFF
	if s == 0: s = 0x9E3779B9

## randf(): число в [0, 1), 24 бита.
static func f() -> float:
	var x := s
	x ^= (x << 13) & 0xFFFFFFFF
	x ^= x >> 17
	x ^= (x << 5) & 0xFFFFFFFF
	s = x & 0xFFFFFFFF
	return float(s >> 8) / 16777216.0

## randf_range(a, b) = a + randf() * (b - a)
static func rr(a: float, b: float) -> float:
	return a + f() * (b - a)
