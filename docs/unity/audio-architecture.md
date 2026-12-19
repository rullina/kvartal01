# U-70. Аудио-архитектура: шины Godot как данные для Unity

Задача: перенести шины звука Godot (`scripts/sound/buses.gd`) и правила `scripts/sound/sound.gd` в данные и чистый C#, чтобы адаптер для Unity AudioMixer собирался из таблицы, а не по памяти. Подгонки на слух нет: числа взяты из настоящих скриптов Godot.

## Что сделано

| Что | Где |
| --- | --- |
| 28 шин: порядок, отправки, громкость, эффекты с параметрами; пары «за стеной» | `unity/Kvartal01/Assets/Kvartal/Sound/Data/audio_buses.json` |
| 29 профилей звуков (шина, `unit`, `max`, фильтр, лимит голосов, разброс тона, эхо), виды выстрела, звуки интерфейса, петли, константы | `Data/sfx_profiles.json` |
| Реальные вызовы `Sfx.*` в игре (149 вызовов, 45 файлов) | `Data/sfx_usage.json` |
| Контракт `ISfx` (те же вызовы и умолчания, что у автозагрузки Sfx) | `Sfx.cs` |
| Выбор профиля, шины, план выстрела и попадания, подтверждение попадания, урон | `SfxRouting.cs`, `SfxTable.cs` |
| Приглушение голосом, контузия и звон в ушах, `apply_mix` | `MixController.cs` |
| Таблица шин, проверка целостности, пути групп, соответствие эффектов Godot → Unity | `BusTable.cs` |
| Тесты dotnet | `unity/Kvartal01/Tests~/Sound/` |

Сборка `Kvartal.Sound` без UnityEngine (`noEngineReferences`), C# 9, ссылается на `Kvartal.Contracts`. Общие типы `ISfxService`, `ISoundHandle`, `IPositionSource`, `Vec3` и `SurfaceKinds` берутся из `Kvartal.Contracts`; в `Sfx.cs` оставлено только расширение `ISfxClipBank : ISfxService` (`ClipNames`, `GetClip`).

## Как перевыгрузить данные из Godot

```
godot --headless --path . -s res://tools/unity-sound/godot/export_buses.gd -- --out=/абсолютная/папка
python3 tools/unity-sound/sfx_usage.py > unity/Kvartal01/Assets/Kvartal/Sound/Data/sfx_usage.json
```

`export_buses.gd` строит настоящие шины через `Buses.build()` на настоящем `AudioServer` и пишет три файла: `audio_buses.json`, `sfx_profiles.json`, `sound_golden.json`. Первые два идут в `Assets/Kvartal/Sound/Data/`, эталон в `Tests~/Sound/golden/`. Два прогона дают одинаковые файлы.

## Что проверяют тесты

`cd unity/Kvartal01/Tests~/Sound && dotnet run -c Release` (CI делает то же).

- 28 точек `Buses.apply_mix(duck, muffle)` из настоящего Godot: громкость Mix и ФНЧ контузии.
- 20 запросов `Sound.profile(name)` из настоящего Godot: имя с цифрами в конце, первое слово до `_`, запасной профиль.
- Таблица шин целостна: `Master` первая, каждый приёмник стоит левее источника, дерево групп, шины «за стеной» (−7 дБ, ФНЧ 900 Гц), все 9 типов эффектов описаны. Валидатор ловит порчу (проверено на сломанных копиях).
- Каждый вызов `Sfx.*` из `sfx_usage.json` есть в `ISfx`; значения по умолчанию совпадают с `sound.gd`.
- Правила: подтверждение попадания не чаще 40 мс, урон игроку, дальний выстрел (>180 м, задержка d/343), рикошет (<65 м), свист (<6 м), приглушение голосом, звон в ушах.

Изменение любой константы (например −16 дБ на `duck` или разбор имени профиля) роняет тесты.

## Как собирать AudioMixer в Unity (план адаптера, не сделано)

1. Редакторный скрипт читает `audio_buses.json` и создаёт группы по `BusTable.GroupPath`. Шины Godot образуют дерево (у каждой одна отправка), как группы Unity: `Master/Mix/World/Cars`. `Voice`, `UI` и `Music` лежат прямо под `Master`, мимо `Mix`, как в Godot.
2. Эффекты ставятся по `EffectMapping`. Полосовой фильтр, лимитер, EQ6 и многоотводный Delay точных аналогов не имеют: нужны цепочки или свои фильтры.
3. `Mix` получает exposed-параметры громкости и среза ФНЧ; адаптер каждый кадр зовёт `MixController.Update(dt, timeScale, talking)` и пишет `MixOutput`.
4. Окклюзия: источник за стеной переключается на группу из `OccludedBusFor` (World → Occluded, Heli → HiddenHeli, Guns → HiddenGuns, Booms → HiddenBooms).
5. Эхо по зоне (`RoomShots` и `YardShots`), отражения от стен и лучи слушателя остаются на стороне адаптера: им нужна физика Unity.

## Что не проверено

- Unity не запускался: C#-файлы компилируются только под dotnet 8 (C# 9), в Unity не собирались, `JsonUtility` на таблицах не пробовался (классы сделаны под него, но поля `@params` и `@base` стоит проверить).
- AudioMixer, группы и эффекты не создавались. Соответствие эффектов в `EffectMapping` проектное, не прослушанное.
- Звук на слух, наушники, Windows, видеокарта и FPS не проверялись.
- Голос Ярика остаётся записанным: синтетическим не заменяется, субтитры должны остаться.
