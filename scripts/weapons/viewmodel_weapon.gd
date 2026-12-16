extends "res://scripts/weapons/weapon.gd"
## Оружие с анимированным видом от первого лица (viewmodel.gd): руки в рукавах и хват
## идут из анимации пака. Подкласс задаёт vm_config(); нет файла — прежняя модель из примитивов.

const Viewmodel := preload("res://scripts/weapons/viewmodel.gd")
var vm: Node3D = null

## Переопределить: конфиг для viewmodel.gd, пустой словарь — без анимированных рук.
func vm_config() -> Dictionary: return {}

## Скорость проигрывания выстрела (у разных паков разная длина анимации).
func shot_speed() -> float: return 1.0

## Строит vm; true — модель в руках готова (muzzle создан). Вызывать из build_model().
## Без игрока (стойка в машине) руки не нужны — остаётся статичная модель.
func build_vm() -> bool:
	var c := vm_config()
	if c.is_empty() or player == null: return false
	if not ResourceLoader.exists(String(c.get("path", ""))): return false
	var v: Node3D = Viewmodel.new()
	model.add_child(v)
	if not v.setup(c):
		v.queue_free(); return false
	vm = v
	muzzle = Node3D.new(); muzzle.position = c.get("muzzle", Vector3(0, 0, -0.9)); model.add_child(muzzle)
	bob_scale = float(c.get("bob_scale", 0.35))
	if c.has("hip"): hip_pos = c.hip
	if c.has("aim"): aim_pos = c.aim
	return true

func flash() -> void:
	super()
	if vm: vm.play_once("shot", shot_speed())

func on_draw() -> void:
	super()
	if vm and vm.has_role("draw"): vm.play_once("draw")

func _process(dt: float) -> void:
	super(dt)
	if vm == null or player == null: return
	var b: float = player.bob
	vm.update(b > 0.2, b > 1.15, dt / Engine.time_scale)
