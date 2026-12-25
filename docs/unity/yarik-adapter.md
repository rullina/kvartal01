# U-82 · Unity adapter for Yarik’s actions and route guidance

In [rullina/kvartal01](https://github.com/rullina/kvartal01), this stage left `YarikActions`, `YarikLeader` and `LidShield` unchanged in `unity/Kvartal.Story/Yarik/`. It added the adapter for all interfaces in `Yarik/Interfaces.cs` and for `LidShield` under `unity/Kvartal01/Assets/Kvartal/Story/Yarik/Unity/`. See `unity/Kvartal01/Tests~/StoryYarik/`.

**Recorded checks.** Linux `dotnet test` exercised the adapter using minimal stubs (`Tests~/StoryYarik/Stubs/UnityStubs.cs`) based on Unity 6 documentation. All 93 logic tests in `unity/Kvartal.Story.Tests` also ran. See the outstanding checks below.

## Components

| File | Behavior |
|---|---|
| `Unity/YarikAxes.cs` | Converts between Godot (`−Z`) and Unity (`+Z`) coordinates. Converts `TargetYaw` from radians to degrees and negates it. Maps the 12 values of `CarryTransform` (`S·M·S`) to `localPosition`/`localRotation`. |
| `Unity/UnityYarikBody.cs` | `UnityYarikBody` implements `IYarikBody` with smooth turning via `ApplyYawRotation` and `Say` through `SpeechService` without synthesis. Also supplies `UnityPlayerRef` (`IPlayerRef`) and `SystemYarikRandom` (`IRandom`). |
| `Unity/UnityYarikWorld.cs` | Implements `IYarikWorld` using `Physics.Raycast` / `RaycastAll` and `Kvartal.Contracts.CollisionLayers`. `GroundY` uses layer 8 (Godot 1). `Blocked` uses layers 8 and 12 (Godot 1 and 16), ignoring glass (`IGlass`) and debris under 6 kg. |
| `Unity/UnityYarikProps.cs` | `UnityCarryProp` (`ICarryProp`), `UnityDesk` (`IDesk` using `Rigidbody.isKinematic` and `linearVelocity`), `UnityCoverObject` (`ICoverObject`), `UnityGlassAdapter` (`IGlass`), `UnityThreatRef` / `UnityThreatRegistry` (`IThreat`, `IThreatSource`) |
| `Unity/UnityHatchAndLid.cs` | `UnityLidPivot` (`ILidPivot`), `UnityLidShieldBehaviour` (routes bullet hits to `LidShield.OnBulletHit` and applies shake in `Update`), `UnityHatchAdapter` (`IHatch`) |
| `Unity/YarikDirectorBehaviour.cs` | A `MonoBehaviour` calls `YarikActions.Tick` and `YarikLeader.Tick` in `FixedUpdate` and smooths turns with `ApplyYawRotation` in `Update`. |

## Owner rules

- `build-32` stayed untouched.
- Never synthesize Yarik’s voice. `UnityYarikBody.Say` calls `SpeechService.Say` with the recording key and a required subtitle.
- All lines («Держи!», «Сюда, быстрее!», «За мной!», «Не стой, давай!», «Бегом, бегом!») retained their exact wording and intensity.

## Outstanding at this stage

- Port `yarik_gun.gd` and Yarik’s visual model and animator (`yarik.gd`) to engine-independent logic in a future task.
- The Unity 6 Editor (URP), PhysX (`Physics.RaycastAll` on actual school colliders), Windows, GPU, FPS and headphone audio were unverified.
