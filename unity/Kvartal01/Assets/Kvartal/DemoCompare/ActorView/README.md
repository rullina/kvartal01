# I-13 · C2 · One dummy with two independent mappings

[Issue #319](https://github.com/rullina/kvartal01/issues/319) · [C2 to C3 contract](ANCHORS.md)

Both backends use 17 procedural shells built from faceted rings with a matte two-tone finish. Left hands and feet are cyan. Right ones are ochre. Only observed transforms and the ID map vary. Open has four extra native frames for markers without extra visible shells. Omit missing parts and their anchors. The geometry, in-memory material, shader source and test pose are original. This module includes no external models, poses, images, DLLs or SDKs. See the [A3 register](https://github.com/rullina/kvartal01/blob/778e6d53718f927c895c985768f7b95fc8572c4c/credits/demo-compare/README.md).

## Verified native IDs

Map native part IDs independently of snapshot row order. Select the projection explicitly. Matching shell roles imply no equivalence between joints or physics.

| Shell | ARSA | Open |
|---|---:|---:|
| Pelvis | 0 | 0 |
| Lower torso | 1 | 7 (Spine0) |
| Upper torso | 2 | 10 (Spine3) |
| Neck / head | 3 / 4 | 11 / 12 |
| Left upper arm / forearm / hand | 5 / 6 / 7 | 14 / 15 / 16 |
| Right upper arm / forearm / hand | 8 / 9 / 10 | 18 / 19 / 20 |
| Left thigh / shin / foot | 11 / 12 / 13 | 1 / 2 / 3 |
| Right thigh / shin / foot | 14 / 15 / 16 | 4 / 5 / 6 |
| Anchor only | None | 8, 9 (Spine1/2), 13, 17 (clavicles) |

Check [ARSA BoneId, f93b0d8](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/skeleton.rs#L80-L98) and [Open nm_part_name, 2ff3653](https://github.com/lucsss86/Open-Delirium-PlusPlus/blob/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c/crates/delirium-sdk/src/lib.rs#L195-L200) against the [part order](https://github.com/lucsss86/Open-Delirium-PlusPlus/blob/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c/crates/delirium-data/src/nm_asset.rs#L383-L385). These references identify interfaces. The module copies no SDK code, game assets or data. Recheck on revision or order changes. Never truncate unknown IDs or infer them from names.

## Integration

Use assembly and namespace `Kvartal.DemoCompare.ActorView`. The coordinator owns a neutral, unit-scale `MannequinView` per visible actor. Select the active backend map, convert the snapshot into Unity axes and meters, apply measured pivot and bind offsets, then call `ApplySnapshot` with all parts after the physics step. Share camera, lighting, dimensions and styling. Leave the courtyard, legacy launch, adapters, startup scene and autorun unchanged.

Confirm the [B1](https://github.com/rullina/kvartal01/issues/315) schema before integration. C2 defines no B1 types. Validate native IDs, actor, generation and tick. Handle unsupported results and verify calibration on both backends. A stale pose after an error cannot represent current physics.

## Reproduce

Run Unity Editor 6000.3.30f1 from the repository root.

```sh
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -runTests -testPlatform EditMode \
  -testFilter Kvartal.DemoCompare.ActorView.Tests -testResults /tmp/C2-tests.xml -logFile /tmp/C2-editor.log
```

On Windows use Test Runner → EditMode → `PresentationTests`. The image test skips Null graphics and devices without render request support. Geometry checks cover ID maps, axes, independent shell pivots and anchors, marker motion and rejection of fabricated IDs. The graphics test verifies that both frames contain a rendered model and compares every pixel of an original asymmetric pose from a shared camera. Test real native reactions separately in the standalone PC demo. Check both backends and reset with a visible mark. See the PR for recorded results.
