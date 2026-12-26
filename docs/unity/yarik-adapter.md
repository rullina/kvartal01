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
- The adapter preserves all five lines and their intensity.
  “Here!” («Держи!»), “Over here, hurry!” («Сюда, быстрее!»), “Follow me!” («За мной!»), “Don’t just stand there, move!” («Не стой, давай!»), “Run, run!” («Бегом, бегом!»).

## Outstanding at this stage

- Port `yarik_gun.gd` and Yarik’s visual model and animator (`yarik.gd`) to engine-independent logic in a future task.
- The Unity 6 Editor (URP), PhysX (`Physics.RaycastAll` on actual school colliders), Windows, GPU, FPS and headphone audio were unverified.

## Yarik in the courtyard · I-23

`CourtyardNiva` installs `YarikCompanion` (`DemoRange/`), not during `-kvDuo`. Body and pose: `Story/Yarik/Bird/YarikBird.cs`. Trigger rules: `Kvartal.Story/Yarik/YarikGunLogic.cs`.

- **G**: lead from the car into room 203, stop, resume, or lead back. He calls the owner's four lines when the player falls 8.5 m behind, and waits while the player drives.
- **T**: walk behind the player (`Kvartal.Story/Yarik/YarikFollow.cs`, the player's own trail); again to wait. If left more than 6 m away behind a wall, he appears at the player.
- **H**: cover the player with the PM once the officer is alerted. Off by default, so the officer stays a reaction test. Bullets use the shared simulation, source `yarik`, and never hit the player.
- No voice: subtitles only. `yarik_intro.mp3` and `yarik_choice.mp3` are story lines and stay unused.
- Not ported: window stops, hatch and carry actions, story scenes, Animator rig.

Checks: `dotnet test unity/Kvartal.Story.Tests` (trigger rules), EditMode `Kvartal.DemoRange.Tests` (route clearance, model), Unity CI `-kvYarikCheck` (Win64 under Wine: leads both ways, follows, covers, saves frames). Native Windows, GPU, FPS and headphone audio need the owner's PC.
