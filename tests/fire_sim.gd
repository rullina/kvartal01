extends SceneTree

const Grid := preload("res://scripts/school/fire/fire_grid.gd")
var failures := 0

func check(condition: bool, label: String) -> void:
	if not condition:
		failures += 1
		printerr("[check] FAIL ", label)

func _initialize() -> void:
	var coverings := Grid.new()
	var wood := coverings.add(Vector3.ZERO, Grid.Kind.WOOD)
	var lino := coverings.add(Vector3(10, 0, 0), Grid.Kind.LINO)
	var parquet := coverings.add(Vector3(20, 0, 0), Grid.Kind.PARQUET)
	check(wood.material.rate == 1.0 and wood.material.capacity == 16.0 and wood.material.ignition == 285.0, "furniture parameters unchanged")
	check(lino.is_covering() and parquet.is_covering() and not wood.is_covering(), "separate floor materials")
	check(lino.intensity() < wood.intensity() and parquet.intensity() < wood.intensity(), "low covering intensity")
	for cell in [wood, lino, parquet]:
		coverings.heat(cell, 1000)
	coverings.tick()
	for i in 85:
		coverings.tick()
	check(wood.fuel == 0 and lino.fuel > 0 and parquet.fuel > 0, "covering lasts longer than wood")
	var ceiling := Grid.new()
	var board := ceiling.add(Vector3(0, 3.8, 0), Grid.Kind.CEILING)
	check(board.is_ceiling() and not board.is_covering(), "ceiling finish is its own kind")
	ceiling.heat(board, 1000)
	ceiling.tick()
	var burn_steps := 0
	while board.fuel > 0.0 and burn_steps < 400:
		ceiling.tick()
		burn_steps += 1
	var burn_seconds := (burn_steps + 1) * Grid.STEP
	check(burn_seconds >= 8.0 and burn_seconds <= 12.0, "ceiling section burns 8-12 s (%.1f)" % burn_seconds)
	ceiling.heat(board, 5000)
	for i in 10:
		ceiling.tick()
	check(not ceiling.burning.has(board) and board.fuel == 0.0, "burnt-out ceiling never reignites")
	var overhead := Grid.new()
	for i in 40:
		overhead.heat(overhead.add(Vector3(i * 4, 1, 0), Grid.Kind.WOOD), 500)
	for i in 40:
		overhead.heat(overhead.add(Vector3(i * 4, 3.8, 9), Grid.Kind.CEILING), 500)
	overhead.tick()
	var ceilings := 0
	for cell in overhead.burning:
		ceilings += 1 if cell.is_ceiling() else 0
	check(ceilings == Grid.MAX_CEILING and overhead.burning.size() - ceilings == Grid.MAX_BURNING, "ceiling has its own fire cap and does not crowd out furniture")
	var grid := Grid.new()
	var origin := grid.add(Vector3.ZERO, Grid.Kind.FUEL)
	origin.draft = Vector3.RIGHT
	var up := grid.add(Vector3.UP, Grid.Kind.WOOD)
	var down := grid.add(Vector3.DOWN, Grid.Kind.WOOD)
	var left := grid.add(Vector3.LEFT, Grid.Kind.WOOD)
	var right := grid.add(Vector3.RIGHT, Grid.Kind.WOOD)
	var far := grid.add(Vector3.RIGHT * 1.7, Grid.Kind.WOOD)
	var behind := grid.add(Vector3.BACK, Grid.Kind.WOOD)
	var stone := grid.add(Vector3.FORWARD, Grid.Kind.STONE)
	grid.heat(stone, 10000.0)
	grid.heat(origin, 300.0)
	grid.advance(0.1, grid.tick)
	check(grid.burning.is_empty(), "fixed step")
	grid.advance(0.1, grid.tick)
	check(grid.burning.size() == 1 and up.temperature == Grid.AMBIENT, "no same-tick cascade")
	for i in 10:
		grid.tick(func(_a, b): return b != behind)
	check(up.temperature > down.temperature and right.temperature > left.temperature, "buoyancy and draft")
	check(right.temperature > far.temperature and behind.temperature == Grid.AMBIENT, "falloff and barrier")
	check(grid.burning.has(up) and not grid.burning.has(down), "neighbour ignites above first")
	check(not grid.burning.has(stone), "inert")
	grid.move(behind, Vector3(-12, 1, 4))
	check(not grid.nearby(Vector3.ZERO).has(behind) and grid.nearby(behind.pos).has(behind), "move")
	grid.remove(up)
	check(not grid.burning.has(up) and not grid.nearby(up.pos).has(up), "remove")
	for i in 600:
		grid.tick()
	grid.heat(origin, 2000)
	grid.tick()
	check(origin.fuel == 0 and grid.burning.is_empty() and grid.warm.is_empty(), "burnout and cooling")
	for i in 500:
		grid.heat(grid.add(Vector3(i * 4, 30, 0), Grid.Kind.CLOTH), 500)
	check(grid.warm.size() == Grid.MAX_WARM, "warm cap")
	grid.advance(10.0, grid.tick)
	check(grid.burning.size() == Grid.MAX_BURNING and grid.burning.keys()[0].fraction() > 0.9, "fire cap and backlog")
	print("[fire_sim] failures=", failures)
	quit(1 if failures else 0)
