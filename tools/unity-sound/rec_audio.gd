extends "res://scripts/sound/car/audio.gd"
## Узел звука машины, который записывает вызовы вместо воспроизведения: для эталонных векторов C#-порта
## (tools/unity-sound/export_vectors.gd). Логика движка, тормозов, дороги и контакта берётся из настоящих скриптов.

var log: Array = []
var cabin_log: Array = []

func _name_of(c) -> String:
	return String(c.resource_path.get_file().get_basename()) if c != null else ""

func layer(clip: AudioStream, at: Vector3, gain: float, pitch: float) -> void:
	log.append(["layer", _name_of(clip), at.x, at.y, at.z, gain, pitch])

func shot(clip: AudioStream, at: Vector3, db: float, pitch := 1.0, bus: StringName = &"Cars") -> AudioStreamPlayer3D:
	log.append(["shot", _name_of(clip), at.x, at.y, at.z, db, pitch, String(bus)])
	return null

func _cabin_mix(amount: float) -> void:
	if amount == _cabin: return
	_cabin = amount
	cabin_log.append(amount)

func take() -> Array:
	var out := log
	log = []
	return out
