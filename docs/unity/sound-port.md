# Порт звуковой логики на C# (U-71, U-72)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Код: `unity/Kvartal.SoundDsp/` (netstandard2.1, C# 9, без `UnityEngine`), тесты: `unity/Kvartal.SoundDsp.Tests/` (xunit), эталонные векторы из Godot: `tests/vectors/sound.json`, их выгрузка: `sh tools/unity-sound/export_vectors.sh`.

**Что это.** Перенесена *логика* звука, а не воспроизведение: какой клип, с каким усилением и питчем нужен в каждый момент (`engine.gd`, `brakes.gd`, `road.gd`, `contact.gd`, `mechanics.gd`, `audio.gd` без узлов, `heli_audio.gd`, громкости из `weather.gd`, `footsteps.gd`) и единственный настоящий синтез без файлов: `hit_cues.gd` (сигналы попадания). Сами записи `audio/cars/*.wav` не меняются. Шины, эффекты, `AudioSource`, петли «голос только пока слышно» делает адаптер в Unity (U-70).

| C# | Godot |
|---|---|
| `EngineMix`, `BrakeMix`, `RoadMix`, `ContactMix`, `MechanicsMix` | `scripts/sound/car/{engine,brakes,road,contact,mechanics}.gd` |
| `CarAudio` (`Drive`, `Route`, `Arrival`, `Impact`, `Bottomed`, `CabinMix`) | `scripts/sound/car/audio.gd` |
| `HeliAudio` | `scripts/sound/heli_audio.gd` |
| `WeatherMix`, `SurfaceTables` | `scripts/sound/weather.gd` (`_process`, `surface_of`, таблицы) |
| `FootstepsMix` | `scripts/sound/footsteps.gd` |
| `HitCues` | `scripts/sound/hit_cues.gd` |
| `GodotRandom`, `GdMath` | PCG32 Godot, `smoothstep`/`lerp`/`move_toward`/`db_to_linear` |

## Как сверяется с Godot

`tools/unity-sound/export_vectors.gd` запускает настоящие скрипты Godot (запись вызовов `layer`/`shot` вместо воспроизведения: `rec_audio.gd`) на фиксированных сценариях (развёртка оборотов трёх профилей, торможение, дорога, `route`, `arrival`, `drive` с колёсами, удары и стекло, скрежет, передачи и стартёр, вертолёт двух типов, дождь и ветер с `seed`, шаги, сигналы попадания, генератор случайных чисел). Выгрузка повторяема (две выгрузки подряд совпали побайтно). Тесты проигрывают те же входы через C# и сверяют вызовы и состояние: допуск `1e-9` относительно, у float32-свойств узлов `1e-5…1e-6`, у PCM сигналов попадания не больше ±1 младшего разряда (`sin`/`pow` считают разные библиотеки). На момент записи все 21 тест проходят.

## Что не перенесено и не проверено

- **Слух.** Тембры, баланс, глушение салона, эхо, доплер, `AudioMixer`: на слух проверяет владелец. Формулы салонного глушения (`CabinMix`) выведены вручную, в Godot они живут на шинах `AudioServer` и векторов не имеют.
- Записи Gemini из `user://car_audio_gemini/` (необязательные, вне Git): не переносятся, остаются штатные `crush`/`dent`/`glass`.
- Лучи погоды (`_rescan`: покрытие под четырьмя точками, крыша над головой) и `Sfx`-слой (`play`, `_echo_tail`, окклюзия): хост передаёт результат лучей в `WeatherMix.Process`.
- Синтез WAV-ассетов `tools/sound/*.py` (шаги по покрытиям): файлы уже лежат в `audio/sfx/`, переносить нечего.
- Unity, Windows: не запускались. `IAudioOut`, `ICarTelemetry`, `ISurfaceNode` — контракты для адаптера, их стоит перенести в `Kvartal.Contracts` после U-00.
