extends Resource
## СИ. Оси от проекции середины базы на дорогу, нос -Z.
@export_group("Кузов")
@export var kg := 1210.0
@export var size := Vector3(1.68, 1.64, 3.74)
@export var wheelbase := 2.20
@export var tracks := Vector2(1.43, 1.40)
@export var radius := 0.346
@export var half_width := 0.095
@export var com := Vector3(0, 0.68, -0.10)
@export var max_steer := 28.0
@export_group("Трансмиссия")
@export_range(0,1) var front_share := 0.5
@export var gears := PackedFloat32Array([3.67, 2.10, 1.36, 1.0, 0.82])
@export var reverse := 3.53
@export var transfer := 1.2
@export var final_drive := 3.9
@export var efficiency := 0.83
@export var torque := PackedVector2Array([Vector2(850,78), Vector2(1800,104), Vector2(3200,127), Vector2(4200,121), Vector2(5200,109), Vector2(6000,0)])
@export var engine_brake := 16.0
@export_group("Подвеска")
@export var bump := 0.115
@export var droop := 0.15
@export var spring := Vector2(25500, 22300)
@export var compression := 2350.0
@export var rebound := 3350.0
@export var bump_stop := 98000.0
@export var antiroll := Vector2(7200, 3300)
@export_group("Тормоза и шины")
@export var brakes := 12600.0
@export var bias := 0.67
@export var handbrake := 8400.0
@export var grip := Vector4(1.0, 0.76, 0.52, 0.66) # сухо, мокро, газон, грунт
@export var rolling := Vector4(0.017, 0.021, 0.068, 0.046)
@export var corner_stiffness := 9.5
@export var slide := 0.83

@export_group("Схождение после удара")
## Эквивалентное изменение скорости (Н·с/кг) у ступицы, затем предел в градусах.
@export var toe_threshold := 2.2
@export var toe_severe := 8.0
@export var toe_limit_deg := 8.0

func nm(rpm: float) -> float:
	for i in range(1, torque.size()):
		var lo := torque[i-1]
		var hi := torque[i]
		if rpm <= hi.x:
			return lerpf(lo.y, hi.y, clampf(inverse_lerp(lo.x, hi.x, rpm), 0, 1))
	return 0.0
