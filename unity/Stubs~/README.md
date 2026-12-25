# UnityEngine stubs for CI (U-00b)

When Unity is unavailable in the cloud or CI, compile adapters using `MonoBehaviour`, `Physics.Raycast` and `UnityEngine.Vector3` against these stubs.

| Directory | Purpose |
|---|---|
| `UnityEngine/` | `Kvartal.UnityStubs.dll` implements only the parts of `UnityEngine`, `UnityEngine.Profiling`, `Unity.Profiling` and `UnityEditor` that repository adapters use. |
| `AdapterCheck/` | Compile adapters including `Contracts`, `Core/Ballistics` and `Parity` against the stubs with `UNITY_5_3_OR_NEWER` and run NUnit tests. |

```
cd unity/Stubs~/AdapterCheck && dotnet test
```

## Implemented behavior

- **Math.** `Vector3`, `Quaternion` (`Euler` in Z, X, Y order, `LookRotation` and vector multiplication) and `Mathf` follow Unity formulas for Godot-to-Unity axis conversion and parity cameras. `ParityMathTests` pass against these implementations.
- **Object hierarchy.** `GameObject`, `AddComponent`, `GetComponentInParent` (including interfaces), `Transform.parent`, `IsChildOf` and `FindObjectsByType`. Destroyed objects compare equal to `null`.
- **JSON.** `JsonUtility` uses System.Text.Json with public fields and ignores extra keys. Its `ToJson` also writes public properties and escapes non-ASCII characters.
- **Raycasts.** `Physics.RaycastNonAlloc` returns the results the test supplies through `Physics.Handler`. With no handler, rays hit nothing.

## Limits

A pass confirms compilation and adapter logic on simulated inputs. It cannot establish that the adapter works in Unity.

The stubs omit physics, rendering, sound, input, scenes, the Editor, Input System, uGUI/TMP, URP/HDRP and profiler counters. Tests must supply frames for `ScreenCapture`, advance coroutines manually and call lifecycle methods via `StubScene.Invoke`. The stubs never call `Awake`, `Start` or `Update` automatically.

## Add an adapter

1. Add missing types under `UnityEngine/`. Match Unity signatures and include only required members. Invented members can compile here and fail in the Editor.
2. Include the adapter directory in `Compile` in `AdapterCheck/Kvartal.AdapterCheck.csproj`.
3. Add a test in `AdapterCheck/*Tests.cs`.
4. Check new APIs against the Unity 6 (6000.3) documentation. The cloud stubs cannot verify them.
