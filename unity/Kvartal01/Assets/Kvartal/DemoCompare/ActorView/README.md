# I‑13 · C2 · One dummy with two independent mappings

[Task #319](https://github.com/rullina/kvartal01/issues/319) · [C2 → C3 contract](ANCHORS.md).

Both backends share 17 procedural shells made from faceted rings with a matte two-tone finish. Left hand and foot are light blue, right ones ochre. Only observed transforms and ID mapping vary. Open's four extra native frames support marks without adding a separate visual outfit. Omit both shell and anchor for any part missing from the SDK snapshot. Geometry, in-memory material, shader source and test pose are original to this module. It excludes third-party models, poses, images, DLLs and SDKs, following the [A3 register](https://github.com/rullina/kvartal01/blob/778e6d53718f927c895c985768f7b95fc8572c4c/credits/demo-compare/README.md) proposal.

## Verified native IDs

Use native part IDs, never snapshot row numbers. C2 selects the mapping explicitly. Shared shell roles imply neither common joints nor identical physics.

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
| Native anchor only, no shell | none | 8, 9 (Spine1/2), 13, 17 (clavicles) |

See numeric IDs in [ARSA BoneId, f93b0d8](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/skeleton.rs#L80-L98). [Open 2ff3653 nm_part_name](https://github.com/lucsss86/Open-Delirium-PlusPlus/blob/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c/crates/delirium-sdk/src/lib.rs#L195-L200) refers to [part order](https://github.com/lucsss86/Open-Delirium-PlusPlus/blob/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c/crates/delirium-data/src/nm_asset.rs#L383-L385). These links document interfaces. No SDK code, game assets or data were copied. Recheck the map after any version or ordering change. Never truncate unknown IDs or infer them from text.

## Integration

Use the `Kvartal.DemoCompare.ActorView` assembly and matching namespace. For **each** visible instance, the calling coordinator creates and owns a neutral object at scale 1 with `MannequinView`. Select the actual backend's map. Convert snapshot positions and rotations to Unity meters and axes, accounting for measured pivot/bind offsets. Pass the full set through `ApplySnapshot` after the physics step. Share size, style, camera and lighting across both backends. This folder leaves the standard courtyard, legacy startup, physics adapters, initial scene and automatic launch unchanged.

Integrate with [B1](https://github.com/rullina/kvartal01/issues/315) **only after schema agreement**. This module neither approves the B1 contract nor adds types to it. Once ready, the coordinator must check actual native IDs, actor, generation and tick, handle unsupported results and verify calibration on both real backends. A pose held after failure cannot serve as a physics result.

## Reproduce

Run Editor 6000.3.30f1 from the repository root.

```sh
"$UNITY" -batchmode -projectPath "$PWD/unity/Kvartal01" -runTests -testPlatform EditMode \
  -testFilter Kvartal.DemoCompare.ActorView.Tests -testResults /tmp/C2-tests.xml -logFile /tmp/C2-editor.log
```

On Windows use Test Runner → EditMode → `PresentationTests`. Rendering requires a graphics device. The image test skips on Null graphics or unsupported render requests. Geometry tests cover maps, axes, shell pivot independence from anchors, marker motion and absence of fabricated IDs. The graphics test verifies that the model renders and compares every pixel of two nonempty frames showing the same original asymmetric pose through one camera. It checks presentation only. For final acceptance after B1, launch standalone DemoCompare on desktop and verify both real backends and reset with a visible mark. See the PR description for actual run results.
