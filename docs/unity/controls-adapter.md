# Адаптер ядра к Input System: клавиши и пауза (U-10, адаптерная часть)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Логика ядра (`Settings`, `MenuFlow`, `K`) уже в `unity/Kvartal01/Assets/Kvartal/Core/State/` (не менялась). Здесь слой между ней и Unity: `unity/Kvartal01/Assets/Kvartal/Core/Controls/`, тесты `unity/Kvartal01/Tests~/CoreInput/` (`dotnet test`).

**Честно о статусе.** Unity не запускался. `Logic/` проверена на dotnet (42 теста). `Unity/` компилируется на dotnet только против **своих минимальных заглушек** (`Tests~/CoreInput/Stubs/UnityStubs.cs`), набранных по документации Unity 6 и Input System 1.x. Не проверено: сборка в Unity с настоящим пакетом `com.unity.inputsystem`, поведение на русской раскладке и в Windows, курсор в редакторе, звук и FPS.

## Состав

| Файл | Что делает |
|---|---|
| `Logic/PhysicalKeys.cs` | Имя элемента `Key` Input System → код Godot из `K`. `Key.W` — место клавиши, а не буква, поэтому на русской раскладке (клавиша «Ц») действие «Вперёд» работает. Левые и правые Shift/Ctrl/Alt/Meta сливаются в один код (как `physical_keycode`), цифровая клавиатура и OEM не привязываются |
| `Logic/ActionState.cs` | Удержание действий по привязкам `Settings.Keys`: `IsDown`, `JustPressed`, `JustReleased`, `Axis`, `EndFrame`, `ReleaseAll`. Перепривязка в настройках действует сразу, даже при зажатой клавише |
| `Logic/TimeScaleGate.cs` | Пауза через `Time.timeScale = 0`. Хранит «игровой» масштаб: замедление Q не теряется при паузе, а замедление, запрошенное во время паузы, не снимает её |
| `Logic/PauseHost.cs` | `IMenuHost` для Unity: пауза = нулевой масштаб времени, курсор свободен, все удержанные действия отпущены. Остальное (экраны меню, цели, повтор) отдаёт интерфейсу `IMenuUi` (его пишет Bootstrap/uGUI) |
| `Logic/InputRouter.cs` | Порядок как в Godot: клавиша → `MenuFlow.HandleKey` (Esc, B, захват клавиши в настройках) → игровые действия. Пока меню открыто, нажатия в игру не идут, отпускания проходят |
| `Unity/UnityPlatform.cs` | `UnityTimeScale` (`Time.timeScale`), `UnityCursor` (`Cursor.lockState/visible`), `UnityKeyTable` (таблица `Key` → код по `Enum.GetNames`), `KeyboardPoller` (опрос `Keyboard.current.allKeys`), `ControlsBehaviour` (Update/LateUpdate, потеря фокуса) |

## Как подключить (Bootstrap, U-00)

```csharp
var settings = new Settings(mixer); settings.Load();                    // settings.cfg
var actions  = new ActionState(settings);
var gate     = new TimeScaleGate(new UnityTimeScale());                 // замедление Q: gate.SetGameScale(0.3f)
var menu     = new MenuFlow(new PauseHost(ui, gate, new UnityCursor(), actions), settings);
var router   = new InputRouter(menu, actions);
gameObject.AddComponent<ControlsBehaviour>().Bind(router);
// игра читает ввод: actions.IsDown(K.W), actions.JustPressed(K.E), actions.Axis(K.A, K.D)
```

Требуется: пакет `com.unity.inputsystem` в `Packages/manifest.json`, Player Settings → Active Input Handling = Input System Package (New) или Both.

## Решения и оговорки

- **Пауза = `Time.timeScale = 0`.** `Update`, uGUI и этот опрос продолжают работать, `FixedUpdate`, физика, анимации с масштабируемым временем и `Timeline` на `FixedUpdate` стоят. Время главы по реальным часам (`Chapter`) должно идти от `Time.unscaledTime`/`Stopwatch`, а не от `Time.time` (проверить в адаптере главы). Звук при паузе не глушится (меню звучит); если нужно, `AudioListener.pause` выставляет `IMenuUi`.
- **Опрос по кадрам не даёт автоповтора:** `echo` всегда `false`, `MenuFlow` его и так игнорирует.
- **Клавиша, зажатая до паузы и всё ещё зажатая после:** после снятия паузы действие считается отпущенным, пока клавишу не нажмут заново (в Godot так же: `release_action`).
- **Esc в редакторе Unity** освобождает курсор сам и может не доходить до игры в окне Game: проверять в сборке.
- **Заглушки.** Заглушки контрактного треда (`unity/Stubs~/UnityEngine`, PR #37) в `main` не входят и не содержат `Time`, `Cursor`, `InputSystem`; мои лежат отдельно в тестовом проекте и ничего не ломают. Когда #37 слита, заглушки можно объединить отдельным шагом.
- `keycode` (символ по раскладке) в `MenuFlow.HandleKey` не передаётся (0): привязки только физические.

## Не сделано

Геймпад, экранные подсказки клавиш (`Settings.KeyName` уже есть), проверка на реальной раскладке «ЙЦУКЕН» и настоящем Input System, `IMenuUi` на uGUI, ввод мыши (обзор, чувствительность `Settings.MouseFactor`) для игрока.
