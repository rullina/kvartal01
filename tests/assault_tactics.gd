extends "res://tests/integration.gd"
## Обычное здоровье, настоящие актёры, геометрия и попадания. Первую пару
## пропускаем без вмешательства Ярика. Затем возвращаем ему выбор целей.
const Plan := preload("res://scripts/school/assault/plan.gd")
const Role := Plan.Role

var fight: SchoolDefense
var t := 0.0
var log_times := {}
var roles := {}
var entrants := {}
var alerts := {}
var last_call := -1.0
var impacts: Array[float] = []
var hint := false
var glint := false
var incoming := 0
var bad_spawn := false
var shortest := INF

func _observe(key: String, a: Node) -> void:
	var role := int(a.get_meta("assault_role")) if a else -1
	if not log_times.has(key): log_times[key] = t
	print("[event] %.2f %s %d" % [t, key, role])
	match key:
		"front", "back": last_call = t
		"spawn":
			if fight.wave == 1: roles[role] = a
			if t - last_call < 2.3 or not Plan.concealed(player.cam, a.global_position):
				bad_spawn = true
		"inside":
			if a.global_position.z > Plan.DOOR.z + 0.1: entrants[role] = t
		"alert": alerts[a] = t
		"attack":
			var interval := t - float(alerts.get(a, t))
			var limit: float = 2.25 if role == Role.SNIPER else Plan.WAVES[fight.wave - 1].reaction
			shortest = minf(shortest, interval)
			check(interval >= limit - 0.015, "response %.2f >= %.2f role %d" % [interval, limit, role])

func _wait_until(until: float, key := "") -> void:
	while t < until and (key == "" or not log_times.has(key)):
		await get_tree().physics_frame
		t += get_physics_process_delta_time()
		hint = hint or fight.cues.hit_left > 0.0
		for squad in fight.squads:
			if is_instance_valid(squad.glint) and squad.glint.visible: glint = true

func _ready() -> void:
	await _start_world()
	story.rifle_item.hide()
	story._set_phase("school")
	district.sky.freeze = true
	district.sky.set_time(0.11)
	player.give_weapon("ak", preload("res://scripts/weapons/ak.gd").new())
	player.reset_to(Transform3D(Basis(), SchoolDefense.PLAYER_SPOT), PI, 0.0)
	yarik.global_position = SchoolDefense.YARIK_SPOT
	yarik.visible = true
	yarik.look_target = null
	yarik_combat.gun._rng.seed = 872
	yarik_combat.gun.target_groups.clear()
	fight = SchoolDefense.new()
	add_child(fight)
	fight.skip_intro = true
	fight.event.connect(_observe)
	player.damaged.connect(func(amount):
		if amount < 100.0:
			impacts.append(t)
			print("[hit] %.2f amount=%.1f hp=%.1f" % [t, amount, player.hp]))
	Ballistics.discharged.connect(func(_point, source):
		if source == "police": incoming += 1)
	fight.begin(self)
	await _wait_until(8.8)
	check(roles.size() == 4 and fight.spawned == 4, "four different roles")
	check(not bad_spawn and log_times.has("front"), "concealed, 15m clearance and called in advance")
	check(glint and incoming > 0, "window glint and shot")
	player.yaw = 0.0
	await _wait_until(26.5)
	check(log_times.has("pair") and entrants.has(Role.SHIELD) and entrants.has(Role.ASSAULT), "both through the door")
	check(log_times.has("suppression"), "cover fire")
	check(shortest < INF and impacts.size() > 0 and player.hp > 0.0 and hint, "real hit, direction indicator, alive")
	for i in range(1, impacts.size()):
		check(impacts[i] - impacts[i - 1] > 1.4, "no simultaneous damage")
	if roles.has(Role.ASSAULT) and roles.has(Role.SHIELD):
		var wounded: Node = roles[Role.ASSAULT]
		var start: Vector3 = wounded.global_position
		wounded.apply_fire(wounded.hp * 0.5)
		await _wait_until(t + 1.7)
		check(log_times.has("retreat") and start.distance_to(wounded.position) > 0.6, "wounded moves away")
		roles[Role.SHIELD].apply_fire(1000.0)
		await _wait_until(t + 0.4)
		check(log_times.has("loss") and fight.killed == 1, "loss reaction")
	yarik_combat.gun.target_groups.append("swat")
	await _wait_until(t + 6.0)
	check(yarik_combat.gun.shots > 0, "Yarik fires in support")
	for a in fight.units:
		if is_instance_valid(a) and a.alive: a.apply_fire(1000.0)
	await _wait_until(t + 28.0, "smoke")
	check(fight.wave == 2 and log_times.has("back") and log_times.has("smoke"), "new route and smoke warning")
	var ammo = player.weapons["ak"].ammo
	var mag: int = ammo.mag
	ammo.mag = 1
	player.damage(500.0)
	await _wait_until(t + 2.65)
	check(fight.wave == 2 and fight.deaths == 1 and player.hp == player.MAX_HP and player.controls_enabled, "restart same wave")
	check(ammo.mag == mag and fight.effects.ready_for_effect() and fight.squads.is_empty(), "restored ammo, no old effects or enemies")
	fight.stop()
	var total := fight.spawned
	await wait_frames(210)
	check(total == fight.spawned and get_tree().get_nodes_in_group("swat").is_empty(), "stop cancels pending events")
	print("[assault_tactics] failures=", failures)
	get_tree().quit(failures)
