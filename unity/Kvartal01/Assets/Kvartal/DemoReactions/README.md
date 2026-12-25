# 04-D2 · Officer and window

[rullina/kvartal01 · draft #157](https://github.com/rullina/kvartal01/pull/157) · [D2 only](https://github.com/rullina/kvartal01/compare/d60e5f3919ed865e3a801f09f0c7582e3c8d4e74...unity/demo-04-reactions) · [Assets and notices](../../../../../credits/demo-reactions.md)

Input [#144](https://github.com/rullina/kvartal01/pull/144) `610c445122d4c872122ee41a1b73efd75d447bba`, [D1](../DemoPistol/README.md) `d60e5f3919ed865e3a801f09f0c7582e3c8d4e74`. This D1 version tests contact with zero damage. Only explicit calls generate prefabs. 06 owns shared courtyard scene, generator, layers and packages.

## Integration for 06 and 03

After courtyard setup in Play Mode pass the root with three child points and the existing camera. [Layout #156](https://github.com/rullina/kvartal01/blob/669a45f4acf726f5244f97158c6f9c26592df172/docs/unity/demo-yard.md) uses meters and degrees around Y.

| Point | X, Y, Z | Yaw | Purpose |
|---|---|---|---|
| SwatStart | 6.90, 0, 10.15 | −97 | Feet at exit |
| Cover | 6.78, 0, 6.86 | −76 | End of straight path |
| Pane | 7.55, 0.90, 4 | −90 | Frame bottom, glass center at height 1.80 |

```csharp
// Once during setup. D1 owner keeps calling TickAfterView.
session.Bind(camera, walker.transform, D2Encounter.BulletMask);
var encounter = D2Encounter.Install(yard, camera.transform);

// After each vehicle exit.
encounter.AfterExit();

// On full reset before the next drive.
session.ResetSession();
target.ClearMarks(); // if the scene includes a D1Target practice target
encounter.ResetEncounter();
```

- D1 mask includes 0, 8, 9, 10, 11 and excludes shards on layer 12. Keep window opening clear. Glass already has UnityGlassPaneBehaviour and each body has its own SwatSegment. Only a separate target needs D1Target. HitLanded is a notification.
- One session owns bullet physics stepping. For agreed gameplay mode 03 may pass root, camera, its BulletSimulator and PlayerHealth to Install. Use D2HealthReceiver for a collider lacking IBulletTarget. The owner updates health coordinates and player state. Agree the gameplay path to arbitrary IBulletTarget and simulator before F1 integration.
- Range D1Session publishes no external shot event. For hearing pass ShotFired to GameEvents or connect the shared simulator with Discharged. Sight and contact work independently. 05 can use GameEvents.Subscribe<SwatSound>, position via UnityAxes, Cue and Surface fields. Breaking a window plays one glass_break and publishes GlassShattered.
- Uses Resources/D2Officer, D2Window and D2Swat. To replace the model assign another SwatProfile on the prefab. Preserve joint map keys in slots and supply actual names in names. Profile defines clips, stride length, weapon bindings, mesh part surfaces and UV rectangles with refined responses.

## Checks

Run from a full checkout root with Unity 6000.3.30f1, URP 17.3.0, Input System 1.14.2 and glTFast 6.16.0. Graphics checks need a display. Xvfb works on Linux.

```sh
dotnet run -c Release --project unity/Kvartal01/Assets/Kvartal/DemoReactions/Tests~/D2Logic.csproj
python3 tools/unity-clips/clip_table.py check
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -runTests -testPlatform EditMode \
  -testFilter Kvartal.DemoReactions.Tests -testResults "$PWD/d2.xml" -logFile "$PWD/d2.log"
```

Save open scenes first. In Test Runner select EditMode → Kvartal.DemoReactions.Tests. Manual PhysX stepping window test runs only in batch Editor. D2RangeTests opens generated D1 range and enters Play Mode with original courtyard points, virtual mouse and one D1Session. Each frame logs stage, number, counters and SHA-256. KV-D2 PIXELS counts changes with model and rifle hidden separately, ignoring unstable control-frame pixels. Includes shadows, so measures image contribution. KV-D2 HEIGHT compares pelvis height near ground and after rising. Path logged as `KV-D2 LOCAL EVIDENCE`. Editor keeps frames in BenchOut, batch in temporary run folder. Standard CI retains XML without images. [PR #157](https://github.com/rullina/kvartal01/pull/157) lists latest checked SHA and test links.

| Marker | Coverage |
|---|---|
| KV-D2 RIG PASS | Actual profile, skeleton, material maps, clips, crouch, grip and barrel direction |
| KV-D2 SKIN PASS | Two back-edge points and one between, pose change, front panel, helmet, face, fabric and grounding |
| KV-D2 PANE PASS | Three cycles, one sound and event per break, 24 shards, total cap 32 and cleanup |
| KV-D2 RANGE PASS | Miss, target, two window breaks with repeat pass through empty frame, six contacts, recovery and reset during second fall |
| KV-D2 VISIBILITY PASS | Separate receiver and wall-interrupted burst check. F1 retains shared gameplay acceptance |

## Limits

Response uses a point on the deformed mesh. On the body atlas vest center uses gear response. Edges and other areas retain base fabric response. Scalp, helmet, gear and holster are distinct. Rifle and alpha-cutout details excluded. Grazing contacts search within 7 cm of the collider. Along the ray the window is −14 to +16 cm. Beyond these limits a reaction may leave no mark. Sample points cannot guarantee full-surface accuracy.

Three contacts within two seconds trigger a reversible fall without health loss on D1. Route assumes level ground and a fixed cover point. Check foot sliding, intersections on recovery, silhouette against facade, audio, frame rate and repeat on actual Windows in the integrated scene. Generic Win64 Wine checks alone do not launch D2.

## Re-export

Standard Unity import needs only D2Swat.d2swat and original textures in assets/characters. Reimport D2Swat.d2swat after external map changes. For re-export use an imported copy with Police_Male_02, swat_rifle.glb and both Rocketbox libraries. From rullina/kvartal01 root with Godot 4.7.2 generate a comparison file without overwriting the original.

```sh
rig=unity/Kvartal01/Assets/Kvartal/DemoReactions/Rig
mkdir -p builds
godot --headless --path . --script "res://$rig/Source~/extract.gd" -- "$PWD/builds/D2Swat.d2swat"
cmp builds/D2Swat.d2swat "$rig/Resources/D2Swat.d2swat"
```
