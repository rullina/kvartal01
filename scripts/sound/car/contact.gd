extends RefCounted
## Jolt сообщает импульс отдельного контакта кузова, а не всей машины.
const TAP := preload("res://audio/cars/tap.wav")
const DENT := preload("res://audio/cars/dent.wav")
const CRUSH := preload("res://audio/cars/crush.wav")
const CAB := preload("res://audio/cars/crush_cab.wav")
const GLASS := preload("res://audio/cars/glass.wav")
const SCRAPE := preload("res://audio/cars/scrape.wav")
var broken := 0
var hold := 0.0
var speed := 0.0
var gain := 0.0
var point := Vector3.ZERO
# Пользовательские записи из уже имеющегося пакета Gemini. В публичный Git
# не попадают. Если ни одного файла нет, используются штатные WAV.
const LOCAL_DIR := "user://car_audio_gemini/"
const LOCAL_NAMES := ["car_hit_med_0", "car_hit_med_1", "car_hit_heavy_0", "car_hit_heavy_1", "car_glass_break_0", "glass_break_0"]
static var _local_bank: Dictionary = {}
var variant := 0
var allow_local := true
var estimate_glass := true

func preload_local_bank() -> void:
	if not allow_local or not _local_bank.is_empty(): return
	for clip_name: String in LOCAL_NAMES:
		var path := LOCAL_DIR + clip_name + ".ogg"
		_local_bank[clip_name] = AudioStreamOggVorbis.load_from_file(path) if FileAccess.file_exists(path) else null

func local_clip(name: String) -> AudioStream:
	if not allow_local: return null
	return _local_bank.get(name) as AudioStream

func impact_db(dv: float) -> float:
	# Касание остаётся тихим. Среднее и тяжёлое столкновения заметно выделяются.
	if dv < 1.1: return lerpf(-22.0, -10.0, smoothstep(0.12, 1.1, dv))
	if dv < 3.65: return lerpf(-9.0, -2.5, smoothstep(1.1, 3.65, dv))
	return lerpf(-1.5, 3.0, smoothstep(3.65, 10.0, dv))


func hit(out, at: Vector3, normal: Vector3, dv: float, slide: float, inside: bool) -> void:
	var side := absf(normal.y) < 0.72
	if side and slide > 1.5:
		# Шасси посылает не чаще раза за 0,16 с. Продлеваем одну и ту же петлю.
		hold = 0.22
		speed = slide
		point = at
	if dv < 0.12: return
	var clip: AudioStream = TAP
	var heavy := dv >= 3.65
	if heavy: clip = CAB if inside else CRUSH
	elif dv >= 1.10: clip = DENT
	var db := impact_db(dv)
	var pitch := 1.07-0.18*smoothstep(0.1, 8.0, dv)
	if dv >= 1.10:
		var alternative := local_clip(("car_hit_heavy_" if heavy else "car_hit_med_") + str(variant % 2))
		variant += 1
		# У Gemini записи плотнее, оставляем запас по уровню. В салоне
		# тяжёлый удар сохраняет подлинную запись из салона с внешним акцентом.
		if alternative != null:
			if heavy and inside:
				out.shot(alternative, at, db-10.0, pitch, &"CarImpacts")
			else:
				clip = alternative
				db -= 3.0
	out.shot(clip, at, db, pitch, &"CarImpacts")
	# У процедурного кузова звук оценивается по стороне и силе удара.
	if not estimate_glass or not side or dv < 5.2: return
	var pane := (1 if at.x > 0 else 2) if absf(normal.x)>absf(normal.z) else (4 if at.z < 0 else 8)
	if broken & pane: return
	broken |= pane
	if pane == 4: return
	var window := Vector3(clampf(at.x, -0.74, 0.74), 1.16, clampf(at.z, -0.65, 1.34))
	glass(out, window, minf(-3.0, db-1.5), pitch)

func glass(out, at: Vector3, db := -4.5, pitch := 1.0) -> void:
	var shards := local_clip("car_glass_break_0")
	if shards == null:
		shards = local_clip("glass_break_0")
	out.shot(shards if shards != null else GLASS, at, db, pitch, &"CarImpacts")

func update(out, dt: float) -> void:
	hold = maxf(0.0, hold-dt)
	var level := 0.68*smoothstep(1.4, 9.0, speed) if hold > 0 else 0.0
	gain = lerpf(gain, level, 1.0-exp(-dt*(32.0 if level > gain else 15.0)))
	out.layer(SCRAPE, point, gain, 0.69+minf(0.54, speed/26.0))

func stop() -> void:
	gain = 0.0
	hold = 0.0
