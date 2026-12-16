extends Node
## Звук короткой эвакуации. Все проигрыватели принадлежат прологу.
## Единые часы сцены позволяют остановить всё сразу при повторе или пропуске.
const LIMIT := 16
const LENGTH := 17.0
const DOORS := [1.5,-9.1,-19.6]
var _pool: Array[AudioStreamPlayer3D] = []
var _events: Array[Dictionary] = []
var _active: Array[Dictionary] = []
var _rng := RandomNumberGenerator.new()
var _time := 0.0
var _cursor := 0
var _duration := LENGTH
var _scrape: AudioStreamWAV

var _crowd: Node
var _footsteps := {}

func setup(crowd: Node = null) -> void:
	if crowd: _crowd = crowd
	if not _pool.is_empty(): return
	_scrape = _chair_sound()
	for i in LIMIT:
		var p := AudioStreamPlayer3D.new()
		p.name = "RoomSound%d"%i
		p.bus = "Near"
		p.attenuation_model = AudioStreamPlayer3D.ATTENUATION_INVERSE_DISTANCE
		p.attenuation_filter_cutoff_hz = 3450
		p.attenuation_filter_db = -17.0
		p.max_distance = 36
		p.panning_strength = 0.82
		add_child(p)
		_pool.append(p)
	reset_scene()

func reset_scene() -> void:
	set_process(false)
	for p in _pool:
		p.stop()
		p.stream = null
	_footsteps.clear()
	_events.clear()
	_active.clear()
	_cursor = 0
	_time = 0.0

func _exit_tree() -> void:
	reset_scene()

func play_evacuation(seconds := LENGTH) -> void:
	setup()
	reset_scene()
	_duration = maxf(seconds,1.0)
	_rng.randomize()
	# Щелчок, короткая тишина, первые отдельные голоса. Сначала слышно ближний ряд.
	_cue(0.0,"metal",Vector3(-3.2,7.93,9.2),-13.0,1.27,0.13)
	_cue(0.063,"land",Vector3(-3.2,7.93,9.2),-19.0,0.86,0.19)
	_cue(0.38,"scream3",Vector3(-4.0,5.7,11.7),-17.5,0.83,0.48)
	_cue(1.28,"scream1",Vector3(-2.8,5.8,7.4),-19.5,0.95,0.66)
	_cue(2.56,"scream5",Vector3(0.5,5.9,8.0),-18.0,0.75,0.72)
	_cue(4.34,"scream0",Vector3(-8.6,5.9,4.8),-20.0,0.9,0.55,"World")
	_cue(7.04,"scream4",Vector3(2.4,5.86,4.55),-23.0,0.72,0.47,"Distant")
	# Разные фрагменты общего гула. Никаких зацикленных восьмисекундных повторов.
	_cue(0.88,"panic",Vector3(-2.5,5.8,9.3),-19.5,0.78,6.7,"Near",0.21,1.04,2.65)
	_cue(4.54,"panic",Vector3(-9.1,5.9,4.0),-21.0,0.69,6.85,"World",2.4,1.6,2.8)
	_cue(9.51,"panic",Vector3(5.7,5.9,4.3),-21.5,0.88,5.35,"Distant",1.83,1.05,3.91)
	for room in DOORS.size():
		_group(room)
	# Тихие шаги последних людей на лестнице.
	for step in 5:
		_cue(14.82+step*0.32,"boot%d"%(step%2),Vector3(8.0,4.15-step*0.24,6.9+step*0.64),
			-16.0-step*1.25,0.87+step*0.01,0.32,"Distant",0,0.014,0,18)
	_events.sort_custom(func(a: Dictionary,b: Dictionary): return a.at < b.at)
	set_process(true)
	_process(0.0)

func _group(room: int) -> void:
	var door := Vector3(DOORS[room],4.48,6.11)
	var bus := "Near" if room==0 else "World"
	for i in 5:
		var seat := door+Vector3(_rng.randf_range(-6.1,-0.2),0,_rng.randf_range(1.2,5.8))
		var shift := 0.52+0.24*room+i*_rng.randf_range(0.32,0.67)
		_cue(shift,"chair",seat,_rng.randf_range(-17,-12),_rng.randf_range(0.69,1.18),0.41,bus)
		_cue(shift+0.23,"boot0",seat,-18.0,_rng.randf_range(0.73,1.02),0.29,bus)
	# Несколько пар шагов на переднем плане. У каждой свой темп и высота.
	for i in 6:
		var start := 1.42+0.28*room+1.84*i+_rng.randf_range(-0.32,0.31)
		var gap := _rng.randf_range(0.255,0.337)
		var pitch := _rng.randf_range(0.87,1.16)
		var seat := door+Vector3(_rng.randf_range(-4.2,-1.5),0,_rng.randf_range(2.2,4.1))
		var hall := door+Vector3(3.4,0,-2.1+0.45*room)
		for j in 11:
			var pos := seat.lerp(door,j/5.0) if j<=5 else door.lerp(hall,(j-5)/5.0)
			var at := start+j*gap+_rng.randf_range(-0.028,0.028)
			var db := _rng.randf_range(-14.5,-10.5)-smoothstep(9.5,15.1,at)*6.5
			_cue(at,"boot%d"%((j+i)%2),pos,db,pitch+_rng.randf_range(-0.055,0.055),0.34,bus if j<=5 else "World",0,0.014,0,room*6+i)

func _cue(at: float, clip: String, pos: Vector3, db: float, pitch: float, life: float,
		bus := "Near", offset := 0.0, attack := 0.014, release := 0.0, walker := -1) -> void:
	var stream: AudioStream = _scrape if clip=="chair" else Sfx.get_stream(clip)
	if stream==null: return
	var factor := _duration/LENGTH
	var ends := minf(life*factor,(stream.get_length()-offset)/pitch)
	if ends<=0: return
	_events.append({"at":at*factor,"clip":clip,"stream":stream,"pos":pos,"walker":walker,"db":db,"pitch":pitch,
		"life":ends,"bus":bus,"offset":offset,"attack":minf(ends*0.45,attack*factor),
		"release":minf(ends*0.85,release*factor if release>0 else ends*0.48)})

# Сохраняем одного и того же исполнителя на серию шагов.
# Если ещё никто не встал, точкой звука остаётся исходное место в кабинете.
func _source(item: Dictionary) -> Vector3:
	var who: int = item.get("walker",-1)
	var pos: Vector3 = item.pos
	if not is_instance_valid(_crowd) or not _crowd.has_method("moving_people"): return pos
	if who<0 and not item.clip.begins_with("scream"): return pos
	var model: Node3D = _footsteps.get(who)
	var lift := Vector3.UP*(0.125 if who>=0 else 1.47)
	if is_instance_valid(model) and model.is_visible_in_tree(): return model.global_position+lift
	var best := 49.0
	var people: Array = _crowd.moving_people()
	for actor: Node3D in people:
		var away: float = item.pos.distance_squared_to(actor.global_position+lift)
		if away<best:
			best = away
			pos = actor.global_position+lift
			if who>=0: _footsteps[who] = actor
	return pos

func _process(dt: float) -> void:
	_time += dt
	if _time>=_duration:
		reset_scene()
		return
	for i in range(_active.size()-1,-1,-1):
		var item := _active[i]
		var p: AudioStreamPlayer3D = item.player
		var age: float = _time-item.at
		if age>=item.life:
			p.stop()
			p.stream = null
			_active.remove_at(i)
		else:
			p.volume_db = _gain(item,age)
	while _cursor<_events.size() and _events[_cursor].at<=_time:
		var item := _events[_cursor]
		_cursor+=1
		var age: float = _time-item.at
		if age>=item.life: continue
		for p in _pool:
			if p.stream!=null: continue
			p.stream = item.stream
			p.bus = item.bus
			p.global_position = _source(item)
			p.pitch_scale = item.pitch
			p.unit_size = 3.6 if item.clip.begins_with("boot") else 5.1
			p.max_db = item.db+1.0
			p.volume_db = _gain(item,age)
			p.play(item.offset+age*item.pitch)
			item.player = p
			_active.append(item)
			break

func _gain(item: Dictionary,age: float) -> float:
	var a := smoothstep(0.0,item.attack,age)
	var b := smoothstep(0.0,item.release,item.life-age)
	return item.db+linear_to_db(maxf(a*b,0.0001))

## Короткий звук ножки стула. Несколько резонансов, перемежающееся трение и затухание.
func _chair_sound() -> AudioStreamWAV:
	var sound := AudioStreamWAV.new()
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.mix_rate = 22050
	var frames := int(sound.mix_rate*0.34)
	var bytes := PackedByteArray()
	bytes.resize(frames*2)
	var noise := RandomNumberGenerator.new()
	noise.seed = 731
	var phase := 0.0
	var friction := 0.0
	for i in frames:
		var t := float(i)/sound.mix_rate
		phase += TAU*(327+83*sin(19*t)+25*sin(105*t))/sound.mix_rate
		friction = lerpf(friction,noise.randf_range(-1,1),0.35)
		var f := 0.63+0.22*sin(103*t)+0.15*sin(51*t)
		var env := smoothstep(0.0,0.023,t)*(1-smoothstep(0.155,0.34,t))
		var value := 0.17*sin(phase)+0.083*sin(2.25*phase)+0.28*friction
		bytes.encode_s16(i*2,roundi(32767*value*f*env))
	sound.data = bytes
	return sound
