# Адаптер ядра состояния для Unity: настройки, главы, слоты, цели и меню (U-10)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Чистая логика `Settings`, `CheckpointStore`, `Objectives`, `Route`, `Chapter` и `MenuFlow` уже в `unity/Kvartal01/Assets/Kvartal/Core/State/` (не менялась), адаптер ввода и паузы `Core/Controls` — из PR #67. Здесь добавлен Unity-адаптер состояния: `unity/Kvartal01/Assets/Kvartal/Core/StateUnity/`, тесты: `unity/Kvartal01/Tests~/CoreStateUnity/` (`dotnet test`).

**Честно о статусе.** Редактор Unity, Windows, видеокарта, FPS и звук в наушниках не проверялись. Адаптер проверен через `dotnet test` на Linux против **минимальных заглушек** (`Tests~/CoreStateUnity/Stubs/UnityStubs.cs`), набранных по документации Unity 6 / uGUI 2.0 / `AudioMixer`, а также прогнаны все 89 тестов чистой логики `Tests~/CoreState`.

## Состав

| Файл | Что делает |
|---|---|
| `Unity/CoreStateAxes.cs` | Перевод координат Godot (`−Z`) ↔ Unity (`+Z`) |
| `Unity/UnitySettingsAdapter.cs` | `UnityAudioMixerAdapter` (`IAudioMixer` поверх `AudioMixer.SetFloat` с mute = `−80 дБ`), `UnityCorePaths` (`Application.persistentDataPath` для `settings.cfg`, миграции `quality.cfg` и `checkpoint.save`), `UnityCameraFovSync` (`Settings.VerticalFov` → `Camera.fieldOfView`) |
| `UnityObjectivesAdapter.cs` | `UnityGoalTarget` (`IGoalTarget`) и `UnityMarkerCamera` (`IMarkerCamera` с переворотом `Z` и переводом экранного `Y`) |
| `ObjectivesOverlayBehaviour.cs` | Компонент uGUI для плашки цели и маркера расстояния |
| `Unity/UnityChapterWorld.cs` | `UnityChapterWorld` (`IChapterWorld` с очередью отложенных действий `Defer`/`FlushDeferred`, уведомлениями контрольной точки и вызовом `MenuFlow.ShowResult`) и контракт снимка мира `IWorldSnapshotBridge` |
| `Unity/UnityMenuUiBehaviour.cs` | Реализация `IMenuUi` (из `Core/Controls/Logic/PauseHost.cs`) на uGUI: экраны `Title`/`Confirm`/`Pause`/`Death`/`End`, панель настроек, сводка `Chapter.Summary()` и строка статуса `MenuFlow.Status` |
| `Unity/CoreStateBehaviour.cs` | Тонкий `MonoBehaviour`: исполняет `FlushDeferred`, тикает `Chapter.Tick` по реальному времени при замедлении Q и останавливает при паузе (`Time.timeScale == 0`), тикает `Route`, связывает `Route.Reached` → `Chapter.Checkpoint` и `Settings.Changed` → FOV камеры, сохраняет слот при выходе (`OnApplicationQuit`) |

## Как подключить вместе с PR #67 (Bootstrap, U-00)

```csharp
var mixer      = new UnityAudioMixerAdapter(audioMixer);
var settings   = new Settings(mixer);
UnityCorePaths.ConfigureAndLoad(settings); // settings.cfg + миграция quality.cfg + checkpoint.save

var objectives = new Objectives();
var route      = new Route(objectives);
var chWorld    = new UnityChapterWorld(snapshotBridge);
var chapter    = new Chapter(chWorld);
var actions    = new ActionState(settings);
var gate       = new TimeScaleGate(new UnityTimeScale());
var menu       = new MenuFlow(new PauseHost(menuUi, gate, new UnityCursor(), actions), settings);

menuUi.Bind(chapter, objectives, menu);
coreStateBehaviour.Bind(settings, objectives, route, chapter, chWorld, menu,
    new UnityCameraFovSync(settings, playerCam), new UnityMarkerCamera(playerCam),
    objectivesOverlay, menuUi, ReadRouteInput);
```

## Соблюдение правил владельца

- `build-32` не тронут.
- Субтитры (`Settings.Subtitles`) включены по умолчанию, голос Ярика не синтезируется.
- Сюжетные решения и тексты контрольных точек не менялись.

## Не сделано / не проверено

- Сцена `Game.unity`, экран загрузки (`loading.gd`), динамическое качество (`quality.gd`) и префаб панели настроек uGUI остаются за интеграцией в редакторе Unity.
- Параметры `fps_floor`, `colorblind` и `crosshair` из #95 ещё нужно перенести в C#-модель `Settings`.
- Реальный редактор Unity 6 (URP), `AudioMixer` (exposed-параметры), Windows, видеокарта, FPS и звук в наушниках не проверялись.
