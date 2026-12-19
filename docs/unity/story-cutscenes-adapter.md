# Адаптер катсцен, субтитров и выбора для Unity (U-80 / U-13)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Чистая логика `Timeline`, `SkipHold`, `StoryOverlay`, `OverlayLayout` и `SpeechService` уже находится в `unity/Kvartal.Story/` (не менялась). Здесь добавлен слой адаптера Unity + чистая логика карточки выбора (`choice_panel.gd`, U-13): `unity/Kvartal01/Assets/Kvartal/Story/Cutscenes/`, тесты: `unity/Kvartal01/Tests~/StoryCutscenes/` (`dotnet test`).

**Честно о статусе.** Редактор Unity, Windows, видеокарта, FPS и звук в наушниках не проверялись. Чистая логика `ChoicePanelState` / `StoryOverlayPresenter` и Unity-адаптеры проверены через `dotnet test` на Linux против **минимальных заглушек** (`Tests~/StoryCutscenes/Stubs/UnityStubs.cs`), набранных по документации Unity 6, uGUI 2.0 и Input System 1.x.

## Состав

| Файл | Что делает |
|---|---|
| `Logic/ChoicePanelState.cs` | Порт `scripts/story/choice_panel.gd`: обычный режим («ЯРИК» / «УБИТЬ ИХ ВСЕХ») и режим переклички (`rollcall`: «СТАДИОН   /   ВХОДЯЩИЙ» / «ПРИНЯТЬ ВЫЗОВ»), подтверждение галочкой / `Space` / `Enter` / `NumpadEnter`, задержка `0,28 с` (стоит на паузе), однократное событие `Confirmed` |
| `Logic/OverlaySnapshot.cs` | `StoryOverlayPresenter`: собирает готовый `OverlayRenderState` из `StoryOverlay` + `OverlayLayout` (полосы 4,3 %, плашка пропуска, цель вне катсцены, подсказка `E`, субтитры с именем в верхнем регистре) |
| `Unity/StoryAxes.cs` | Перевод координат Godot (`−Z` вперёд) → Unity (`+Z` вперёд, смена знака Z) и дБ → линейная громкость `AudioSource.volume` |
| `Unity/UnityTimelineHost.cs` | `ITimelineHost` для Unity: переключение `storyCamera` / `playerCamera`, синхронизация `nearClipPlane`/`farClipPlane`, `SetCamera` со сменой знака `Z` и `LookAt`, сохранение/возврат состояния мира через `IStorySceneBridge` |
| `Unity/UnityAudioAdapters.cs` | `UnityVoiceOutput` (`IVoiceOutput`) и `UnityStorySfx` (`Kvartal.Contracts.ISfxService`, `ISoundHandle`). Если записи голоса по ключу нет — возвращает `null`, синтетическим голосом НЕ заменяется, субтитры остаются обязательными |
| `Unity/StoryInputPoller.cs` | Опрос `Keyboard.current` (Input System): приоритет видимой карточки выбора (`Space`/`Enter`/`NumpadEnter`), затем `Timeline.HandleKey` (`Space` на удержание/tap, физическая `E` на подсказку) |
| `Unity/StoryOverlayBehaviour.cs` | uGUI-отображение полос letterbox, полосы прогресса пропуска, цели, подсказки и субтитров |
| `Unity/ChoicePanelBehaviour.cs` | uGUI-обёртка карточки выбора (`Toggle`, заголовки, синхронизация с `ChoicePanelState`) |
| `Unity/StoryDirectorBehaviour.cs` | Тонкий `MonoBehaviour`: `FixedUpdate` → `Timeline.Tick`, `Update` → опрос ввода + `ChoicePanelState` + обновление оверлея, `OnApplicationFocus(false)` → `Timeline.FocusLost()` |

## Как подключить (Bootstrap, U-00)

```csharp
var host     = new UnityTimelineHost(storyCamera, playerCamera, sceneBridge);
var voice    = new UnityVoiceOutput(voiceSource, voiceClipMap); // без синтетики
var sfx      = new UnityStorySfx(ResolveSfxClip, RentAudioSource);
var speech   = new SpeechService(voice);
var timeline = new Timeline(host, sfx, speech);
var choice   = new ChoicePanelState();

var director = gameObject.AddComponent<StoryDirectorBehaviour>();
director.Bind(timeline, choice, overlayView, choiceView);
```

## Соблюдение правил владельца

- `build-32` не тронут.
- Голос Ярика не заменяется синтетикой: при отсутствии клипа `UnityVoiceOutput.Play` возвращает `null`, субтитры через `SpeechService` → `StoryOverlay` показываются всегда.
- Формулировки карточки выбора перенесены дословно из `scripts/story/choice_panel.gd` без смягчения и без выдуманных сюжетных решений.

## Не проверено

- Сборка и запуск в реальном редакторе Unity 6 (URP), uGUI 2.0 / TMP и `com.unity.inputsystem`.
- Перенос длинных строк субтитров реальным шрифтом (`ITextMeasurer` на `TextGenerator`/`TMP_Text`).
- Windows, видеокарта, FPS, фактическая громкость и 3D-позиционирование звука в наушниках.
