# Адаптер действий и ведущего Ярика для Unity (U-82)

Репозиторий: [rullina/kvartal01](https://github.com/rullina/kvartal01). Чистая логика `YarikActions`, `YarikLeader` и `LidShield` уже находится в `unity/Kvartal.Story/Yarik/` (не менялась). Здесь добавлен Unity-адаптер всех интерфейсов `Yarik/Interfaces.cs` и `LidShield`: `unity/Kvartal01/Assets/Kvartal/Story/Yarik/Unity/`, тесты: `unity/Kvartal01/Tests~/StoryYarik/` (`dotnet test`).

**Честно о статусе.** Редактор Unity, Windows, видеокарта, FPS и звук в наушниках не проверялись. Адаптер проверен через `dotnet test` на Linux против **минимальных заглушек** (`Tests~/StoryYarik/Stubs/UnityStubs.cs`), набранных по документации Unity 6, а также прогнаны все 93 теста чистой логики `unity/Kvartal.Story.Tests`.

## Состав

| Файл | Что делает |
|---|---|
| `Unity/YarikAxes.cs` | Перевод координат Godot (`−Z`) ↔ Unity (`+Z`), угла рыскания `TargetYaw` (рад → градусы с инверсией знака) и 12-числового базиса `CarryTransform` (`S·M·S`) в `localPosition`/`localRotation` |
| `Unity/UnityYarikBody.cs` | `UnityYarikBody` (`IYarikBody`, плавный доворот `ApplyYawRotation`, `Say` через `SpeechService` без синтеза речи), `UnityPlayerRef` (`IPlayerRef`), `SystemYarikRandom` (`IRandom`) |
| `Unity/UnityYarikWorld.cs` | `IYarikWorld` поверх `Physics.Raycast` / `RaycastAll` со слоями из `Kvartal.Contracts.CollisionLayers` (`GroundY` = слой 8 / Godot 1; `Blocked` = слои 8 и 12 / Godot 1 и 16 с пропуском стекла `IGlass` и обломков `< 6 кг`) |
| `Unity/UnityYarikProps.cs` | `UnityCarryProp` (`ICarryProp`), `UnityDesk` (`IDesk` поверх `Rigidbody.isKinematic` и `linearVelocity`), `UnityCoverObject` (`ICoverObject`), `UnityGlassAdapter` (`IGlass`), `UnityThreatRef` / `UnityThreatRegistry` (`IThreat`, `IThreatSource`) |
| `Unity/UnityHatchAndLid.cs` | `UnityLidPivot` (`ILidPivot`), `UnityLidShieldBehaviour` (попадания пуль → `LidShield.OnBulletHit`, дрожание в `Update`), `UnityHatchAdapter` (`IHatch`) |
| `Unity/YarikDirectorBehaviour.cs` | Тонкий `MonoBehaviour`: `FixedUpdate` → `YarikActions.Tick` + `YarikLeader.Tick`, `Update` → плавный доворот `ApplyYawRotation` |

## Соблюдение правил владельца

- `build-32` не тронут.
- Голос Ярика не заменяется синтетикой: `UnityYarikBody.Say` вызывает `SpeechService.Say` с ключом записи и обязательным субтитром.
- Реплики («Держи!», «Сюда, быстрее!», «За мной!», «Не стой, давай!», «Бегом, бегом!») не менялись и не смягчались.

## Не сделано / не проверено

- `yarik_gun.gd` и визуальная модель/аниматор Ярика (`yarik.gd`) ещё не портированы в чистую логику (остаются за будущей задачей).
- Реальный редактор Unity 6 (URP), физика PhysX (`Physics.RaycastAll` на реальных коллайдерах школы), Windows, видеокарта, FPS и звук в наушниках не проверялись.
