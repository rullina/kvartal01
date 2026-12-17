extends Node
## Погода вокруг слушателя: дождь по поверхностям + ветер порывами.
## Дождь: общий фон (2D, глухой) + 4 точечных источника вокруг игрока. Каждые 0.4 с луч сверху вниз
## находит, что под каждой точкой (жесть, асфальт, листва, трава, лужа), и переключает шину Rain_*.
## Если над головой крыша/козырёк — фон уходит в Rain_Roof («барабанит сверху»), открытые точки тише.
## Тип поверхности: meta "surface" у коллайдера или его родителя, либо группа surface_<тип>;
## иначе угадывается по имени узла (roof/крыш → metal, tree/дерев → leaves, ...), по умолчанию asphalt.

const OFFSETS := [Vector3(3.5, 0, 0), Vector3(-3.5, 0, 0.6), Vector3(0.4, 0, 3.8), Vector3(-0.6, 0, -3.5)]
const SURF_DB := {"asphalt": -22.0, "metal": -15.0, "leaves": -19.0, "grass": -24.0, "water": -20.0, "roof": -20.0, "wood": -21.0, "glass": -18.0, "gravel": -23.0}
const SURF_PITCH := {"asphalt": 1.0, "metal": 1.18, "leaves": 0.92, "grass": 0.9, "water": 0.82, "roof": 0.8, "wood": 0.95, "glass": 1.15, "gravel": 0.96}

var rain := 0.0
var wind := 0.0
var bed_rain: AudioStreamPlayer
var bed_wind: AudioStreamPlayer
var spots: Array[AudioStreamPlayer3D] = []
var _spot_surf: Array[String] = []
var _t := 0.0
var _scan := 0.0
var _gust := 0.0
var _gust_target := 0.0
var _covered := false
var _cover_k := 0.0
var _puddle: AudioStreamPlayer3D

func _sfx() -> Node: return get_parent()

func set_rain(k: float) -> void:
	rain = clamp(k, 0.0, 1.0)
	_ensure()

func set_wind(k: float) -> void:
	wind = clamp(k, 0.0, 1.0)
	_ensure()

func _ensure() -> void:
	var sfx := _sfx()
	if bed_rain == null and sfx.get_stream("rain"):
		bed_rain = AudioStreamPlayer.new(); bed_rain.stream = sfx._stream("rain", true)
		bed_rain.bus = "Ambience"; bed_rain.volume_db = -80.0; add_child(bed_rain); bed_rain.play()
		for i in OFFSETS.size():
			var p := AudioStreamPlayer3D.new()
			p.stream = sfx._stream("rain", true)
			p.bus = "Rain_Asphalt"; p.unit_size = 3.5; p.max_distance = 30.0
			p.attenuation_filter_db = -6.0; p.volume_db = -80.0; p.panning_strength = 1.0
			add_child(p); p.play(randf() * 10.0)
			spots.append(p); _spot_surf.append("asphalt")
		_puddle = AudioStreamPlayer3D.new(); _puddle.stream = sfx._stream("water", true)
		_puddle.bus = "Rain_Water"; _puddle.unit_size = 3.0; _puddle.max_distance = 25.0; _puddle.volume_db = -80.0
		add_child(_puddle); _puddle.play()
	if bed_wind == null and sfx.get_stream("wind"):
		bed_wind = AudioStreamPlayer.new(); bed_wind.stream = sfx._stream("wind", true)
		bed_wind.bus = "Ambience"; bed_wind.volume_db = -80.0; add_child(bed_wind); bed_wind.play()

func _process(dt: float) -> void:
	_t += dt
	var sfx := _sfx()
	var L: Vector3 = sfx.listener_pos
	_scan -= dt
	if _scan <= 0.0 and rain > 0.0:
		_scan = 0.4
		_rescan(L)
	_cover_k = move_toward(_cover_k, 1.0 if _covered else 0.0, dt * 2.5)
	var rk := rain
	if bed_rain:
		var db := linear_to_db(max(rk, 0.0001)) - 20.0
		bed_rain.volume_db = lerp(bed_rain.volume_db, db + 3.0 * _cover_k, min(1.0, dt * 3.0))
		bed_rain.bus = "Rain_Roof" if _cover_k > 0.5 else "Ambience"
		bed_rain.pitch_scale = lerp(1.0, 0.85, _cover_k)
		for i in spots.size():
			var p := spots[i]
			var s := _spot_surf[i]
			var target: float = SURF_DB.get(s, -9.0) + linear_to_db(max(rk, 0.0001)) - 8.0 * _cover_k
			p.volume_db = lerp(p.volume_db, target, min(1.0, dt * 4.0))
			p.pitch_scale = SURF_PITCH.get(s, 1.0)
	if _puddle:
		var any_water := _spot_surf.has("water")
		var pt := (linear_to_db(max(rk, 0.0001)) - 24.0) if any_water else -80.0
		_puddle.volume_db = lerp(_puddle.volume_db, pt, min(1.0, dt * 2.0))
	if bed_wind:
		# порывы: медленный случайный «ветер», на высоте сильнее
		if absf(_gust - _gust_target) < 0.03: _gust_target = randf_range(0.0, 1.0)
		_gust = move_toward(_gust, _gust_target, dt * randf_range(0.08, 0.3))
		var height: float = clamp((L.y - 2.0) / 14.0, 0.0, 1.0)
		var wdb := linear_to_db(max(wind, 0.0001)) - 17.0 + 7.0 * _gust + 5.0 * height - 6.0 * _cover_k
		bed_wind.volume_db = lerp(bed_wind.volume_db, wdb, min(1.0, dt * 2.0))
		bed_wind.pitch_scale = 0.9 + 0.2 * _gust

func _rescan(L: Vector3) -> void:
	var w: World3D = _sfx()._world()
	if w == null: return
	var ss := w.direct_space_state
	# крыша над головой?
	var up := ss.intersect_ray(PhysicsRayQueryParameters3D.create(L + Vector3(0, 0.3, 0), L + Vector3(0, 12, 0), 1))
	_covered = not up.is_empty()
	for i in spots.size():
		var top: Vector3 = L + OFFSETS[i] + Vector3(0, 30, 0)
		var r := ss.intersect_ray(PhysicsRayQueryParameters3D.create(top, top - Vector3(0, 80, 0), 1))
		var surf := "asphalt"
		var pos: Vector3 = L + OFFSETS[i] - Vector3(0, 1.5, 0)
		if not r.is_empty():
			pos = r.position
			surf = surface_of(r.collider)
		spots[i].global_position = pos
		_spot_surf[i] = surf
		var bus: String = "Rain_" + {"asphalt": "Asphalt", "metal": "Metal", "leaves": "Leaves", "grass": "Grass",
			"water": "Water", "roof": "Roof"}.get(surf, "Asphalt")
		if String(spots[i].bus) != bus: spots[i].bus = bus
		if surf == "water" and _puddle: _puddle.global_position = pos

static func surface_of(o: Object) -> String:
	var n := o as Node
	for k in 3:
		if n == null: break
		if n.has_meta("surface"): return String(n.get_meta("surface"))
		for s in ["metal", "asphalt", "leaves", "grass", "water", "roof", "concrete", "wood", "parquet", "glass", "gravel", "dirt"]:
			if n.is_in_group("surface_" + s):
				if s == "concrete": return "asphalt"
				if s == "parquet": return "wood"
				if s == "dirt": return "gravel"
				return s
		var nm := String(n.name).to_lower()
		if nm.contains("roof") or nm.contains("крыш") or nm.contains("garage") or nm.contains("car") or nm.contains("uaz") or nm.contains("metal"):
			return "metal"
		if nm.contains("tree") or nm.contains("дерев") or nm.contains("bush") or nm.contains("leaf"): return "leaves"
		if nm.contains("grass") or nm.contains("field") or nm.contains("газон") or nm.contains("поле"): return "grass"
		if nm.contains("puddle") or nm.contains("water") or nm.contains("луж"): return "water"
		if nm.contains("parquet") or nm.contains("паркет") or nm.contains("wood") or nm.contains("plank") or nm.contains("доск"): return "wood"
		if nm.contains("glass") or nm.contains("стекл") or nm.contains("оскол"): return "glass"
		if nm.contains("gravel") or nm.contains("грави") or nm.contains("dirt") or nm.contains("земл"): return "gravel"
		n = n.get_parent()
	return "asphalt"
