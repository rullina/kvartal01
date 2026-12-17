# Порт ИИ полиции и толпы на C# (U-32)

В [rullina/kvartal01](https://github.com/rullina/kvartal01) для [U-32](parity-table.md) реализован [адаптер навигации](navigation.md). Логика сверена с Godot. Интеграция с префабом и проверка в Unity остаются открытыми.

## Что портировано

| C# (`unity/Kvartal01/Assets/Kvartal/Actors/AI/`) | Godot | Что |
|---|---|---|
| `PoliceAI` | `scripts/actors/police_ai.gd` | Высадка (`Deploy`, волны 1 и 2 через `StartWave`), выбор укрытия (ближайшее незанятое плюс случайная добавка до 3 м, точка за укрытием с противоположной от игрока стороны), цикл «идёт → сидит → выглядывает → очередь → прячется», перебежки каждые 9–17 с, потеря разрушенного укрытия, подъём SWAT после падения, лимит расстояния до укрытия (школа) |
| `Crowd` | `scripts/actors/crowd.gd` | Расстановка у `CrowdCenter`, паника по выстрелу `rifle`/`mg` ближе 55 м или по сигналу сценария, отложенный разбег 0,15–1,2 с, пролом (`OpenBreach`: полоса, проход, исчезновение дальше 24 м), беглецы из `BackDoor` каждые 1,1–2,6 с, громкость гула паники (−60…−6 дБ, 20 дБ/с) |
| `IPoliceActor`, `ICrowdActor`, `ICover`, `ILineOfSight`, `IMapMarkers`, `IPoliceSpawner`, `ICrowdSpawner`, `IPanicBed`, `IAimTarget` | то, что эти два скрипта читают у `actor.gd`, группы `cover`/`player`, маркеры карты, `ActorPool`, `Sfx.play("panic")` | Граница адаптера: логика не знает про UnityEngine |
| `IRandom`, `XorShiftRandom`, `SystemRandom` | `randf()`, `randf_range()` | В игре подставляется любой источник; для сверки используется xorshift32 |
| `Vec3` | `Vector3` | `float`, как в Godot |

Порядок обращений к генератору случайных чисел совпадает с GDScript, включая неочевидное: `get_meta("lane", randf_range(...))` считает случайное число при каждом вызове, даже если полоса уже сохранена.

## Как проверено

`tools/unity-ai/godot/export_trace.gd` загружает настоящие `police_ai.gd` и `crowd.gd`, подменяет в их копиях только генератор (xorshift32 из `xrng.gd`), создание бойцов (`stub_actor.gd`), луч видимости, таймеры и звук, и вручную прогоняет три сценария по кадрам 1/60 с: `police_cover` (2 ППС и SWAT, 5 укрытий, разрушение укрытия на 700-м кадре, падение и подъём на 1000–1100, потеря видимости 1500–1800, гибель на 2000), `police_wave` (волны 1 и 2 по маркерам), `crowd` (24 человека, 12 беглецов, паника, пролом, упавший и мёртвый). Трасса записана в `unity/Kvartal01/Tests~/AI/golden/ai_trace.json`; `dotnet run -c Release --project "unity/Kvartal01/Tests~/AI"` воспроизводит её на C# с допуском 0,01 м. Кроме сверки, около 90 проверок границ и режимов (`PoliceTests.cs`, `CrowdTests.cs`). Намеренно неверный seed обрушивает сверку (проверено).

Обновить эталон:

```
godot --headless --path . -s res://tools/unity-ai/godot/export_trace.gd -- --out=$PWD/unity/Kvartal01/Tests~/AI/golden/ai_trace.json
```

Про `census` и `bodies`: `tests/census.gd` считает узлы сцены, `bodies.gd` — физические тела, ИИ они не проверяют. ИИ на деле охватывают `tests/integration.gd` (волны полиции), `defense.gd`, `assault_*`; их сценарии в Unity ждут U-22, U-30 и U-20.

## Что осталось подключить в Unity

- Связать [NavMeshActor](navigation.md) с префабом человека (U-30), анимацией и состояниями падения и подъёма. Он реализует `IPoliceActor` и `ICrowdActor` для `NavMeshAgent`.
- `ICover` из объектов с маркером `cover` (выгрузка U-01), `IsValid` — объект жив и всё ещё помечен `cover`.
- `ILineOfSight`: `Physics.Raycast` от груди (1,45 м) до точки прицеливания по слою мира; допуск 1 м до цели.
- `IMapMarkers` из маркеров выгрузки (`PoliceEntry`, `SwatEntry`, `PoliceStop1..4`, `SwatStop1..4`, `CrowdCenter`, `Breach`, `BackDoor`); `IPoliceSpawner` через пул (U-31).
- Вызывать `PoliceAI.Step(dt)` и `Crowd.Step(dt)` из `FixedUpdate` (60 Гц), `Crowd.OnShot` из события попадания (U-12), `Crowd.Remove` при удалении актёра.
- Подключить к сцене обе карты Unity (U-22/U-20). Отдельно остаются SWAT-щит, штурм и оборона 203 (`school/assault`, `defense.gd`), звук крика и гула (U-70).
- Заглушка актёра при сверке идёт по прямой с постоянной скоростью: реальные скорости и препятствия сравниваются уже в Unity.

## Что не проверено

Unity не запускался; настоящий `actor.gd` и навигация в сверку не входят; Windows, видеокарта, FPS и звук не проверялись.
