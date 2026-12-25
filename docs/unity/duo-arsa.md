# I-13 · ARSA for Two Fighters · #286

Base [rullina/kvartal01](https://github.com/rullina/kvartal01/tree/18677ba2370f1c256646716164fa2c7f77b18440), branch `duo/arsa`. [ARSA f93b0d8](https://github.com/thecapibara/ARSA/tree/f93b0d864304123d0ca2f792dc8d5a20e5de368a), [attribution and terms](../../credits/i13-zvezda.md). Keep LICENSE and NOTICE alongside the library.

## Coordinator integration

1. Apply the patch. For the Duo build, in `tools/unity-i13/native.py` inside `lib.write_bytes(...)` append **`+ (here/'duo-arsa/contact.rs').read_bytes()`** immediately after `(here/'impulse.rs').read_bytes()`. Apply once to clean C ABI source. To leave the shared script unchanged, run `build.py --win64` below after normal preparation and use its ARSA build with the notices. Verify the player received this DLL. With an old DLL both methods return false and report a missing export.
2. On `new NativeBody(false, seed)` call **one** of `DuoArsaShot(slot, from, at, dir, out status)` and `DuoArsaPunch(slot, from, at, dir, out status)` on the simulation thread before the normal Step. The coordinator handles single contact, fist reach and courtyard obstacles. On rejection record status without repeating the impact. The patch leaves scenes, entry points, shared scripts and solver unchanged.
3. `from` is the ray origin and `at` the confirmed D2 proxy point, both in meters relative to the initial foot location. `dir` is a unit direction in Unity axes. The origin stays fixed when the fighter moves. The contact projection must be finite and on or ahead of the ray origin. Native geometry finds the surface point without retargeting the bone center.

### Why an extra function is necessary

In the [C ABI](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/bindings/c-abi/src/lib.rs#L605-L656), `arsa_world_fire_weapon` returns a hit **count** (0 or 1 for a pistol). `arsa_world_apply_punch` returns a body index or −1. Both already modify the world on a hit. The telemetry region number cannot distinguish forearm from upper arm.

`kv_duo_arsa_part` only reads existing world w through `ArsaWorld::raycast` using the same 100 m limit and normalization as each command. A miss, obstruction or mismatch with `MapA[slot]` suppresses the command. On a match, the standard command repeats the ray and applies one impact. The world must stay unchanged between queries. Prohibit concurrent changes and external ray handlers that vary between queries. For a pistol, true requires exactly one hit. For a punch it requires the same index. In status, part is the native body index. Mismatches also include expected. Neither method calls Hit or Step.

The world contains one fighter with body indices 0…16 in BoneId order. Officer indices 0…20 map to `0,11,12,13,14,15,16,1,1,2,2,3,4,2,5,6,7,2,8,9,10`. Slots 9, 10, 13 and 17 share Chest. Because the Officer proxy uses interpolation and IK, a confirmed Unity contact may genuinely miss the ARSA capsule. In particular, extending D2 arms leaves ARSA colliders in place. Measure this in the combined scene.

## Comparison with standard behavior

* [Playground](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/playground/src/main.ts#L1043-L1087) fires from ray.origin and uses the muzzle point for the tracer. WASM also returns point and index. The pistol’s documented 32 m value controls miss rendering. A [punch](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/playground/src/main.ts#L2105-L2128) uses 140 N·s. Legacy WASM compatibility paths are disabled here.
* [ArsaRagdollAgent](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/bindings/unity/Runtime/ArsaRagdollAgent.cs#L118-L183) converts world coordinates to local and reflects X through ArsaNative. Its default punch is 150 N·s. In this lab the fighter faces −Z with +X on the left. The inverse of NativeBody.RawPoint reflects only Z for origin and direction. Wound side and a left-side hit confirmed the mapping. Both labs step at 1/60 s.
* The [pistol](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/world.rs#L1757-L1840) uses kind 0, one ray, 38 N·s, severity 0.58 and damage 22. After the impulse it calls [register_hit_with_dir](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/reflex.rs#L172-L241). This immediately sets active_wound and bone damage of 0.493. On the next step apply_procedural_reflexes changes damage_scale and [processes the wound](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/reflex.rs#L933-L1044). Guard pose depends on state, free hands and other reflexes. Hand motion toward the wound lacks visual confirmation.
* A [punch](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/world.rs#L1671-L1687) registers no wound. Above 12 N·s it interrupts recovery. Linear and angular velocity changes are capped at 10 m/s and 22 rad/s for a punch and 11 m/s and 22 rad/s for a pistol. When another part is hit, the chest receives 65% or 35% of the excess respectively. Legacy kv_impulse applies impulse directly.

## Settings

[BodyProfile](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core/src/skeleton.rs#L12-L52) enforces the core bounds below. Compare the sliders in playground/index.html.

| Parameter | Core | Playground | ARSA default | NativeBody(false, 1301) |
|---|---|---|---|---|
| Height, m | 1.40–2.40 | 145–230 cm | 1.78 | 1.78 |
| Mass, kg | 40–180 | 45–160 | 75 | 77.69 |
| Muscle strength multiplier | 0.25–2 | 0.30–1.80 | 1 | 1 |

`arsa_world_update_all_profiles(w, height_m, mass_kg, muscle_ratio)` updates the profile without reset. A separate test verified boundary updates. `arsa_world_set_active` and `arsa_world_set_auto_get_up` take bool, default to enabled and apply without reset. Create a new NativeBody for a clean repeat. Constructor parameter baseline=true gives 75 kg. Main measurements used the standard project profile without baseline.

Pistol impulse and damage are fixed. Each call specifies weapon type (0 pistol, 1 shotgun, 2 rifle), always 0 here. A punch takes a finite float in N·s per call with no standard slider range. The patch exposes no additional settings. Keep the ARSA panel empty until the coordinator connects and verifies individual setters, especially when changing height relative to D2.

## Reproduce from the rullina/kvartal01 root

Use Linux x64, Python 3, Cargo and Rust, and .NET SDK 8. Keep the work directory outside Unity. build.py uses a temporary copy of the pinned revision and adds only two files to the C ABI. Cargo dependency access is required, plus NuGet for API checks.

```bash
set -eu
work=$(mktemp -d)
t=tools/unity-i13/duo-arsa
git init -q "$work/ARSA"
git -C "$work/ARSA" fetch --depth=1 https://github.com/thecapibara/ARSA.git f93b0d864304123d0ca2f792dc8d5a20e5de368a
git -C "$work/ARSA" checkout --detach FETCH_HEAD
python3 "$t/build.py" "$work/ARSA" "$work/linux"
dotnet build "$t/Probe.csproj" -c Release -p:CheckUnityApi=true --disable-build-servers
dotnet build "$t/Probe.csproj" -c Release --disable-build-servers
LD_LIBRARY_PATH="$work/linux" dotnet "$t/bin/Release/net8.0/Probe.dll" > "$work/measurements.csv" 2> "$work/calls.log"
tail -1 "$work/calls.log"
# Win64 requires x86_64-w64-mingw32-gcc in PATH
rustup target add x86_64-pc-windows-gnu
python3 "$t/build.py" "$work/ARSA" "$work/win64" --win64
objdump -p "$work/win64/arsa_c_abi.dll" | grep -E 'kv_duo_arsa_part|arsa_world_(fire_weapon|apply_punch)'
```

## Isolated results

All 13 native tests passed. Rust checks include wound age 0 → 0.016666668 s and, in separate diagnostics, a forced initial Recovering state transitioning to Falling after a punch before stepping. A static obstacle blocks both impacts. C# used the actual NativeBody, NativeBody.Arsa, NativeBody.DuoArsa and Linux C ABI. Standalone.cs supplies value types in place of the editor. A separate build with UnityEngine.Modules 2021.3.33 and NUnit 3.13.3 checks API compatibility and test compilation. Two CS0649 warnings concern P7 fields in the old lab. Unity Editor tests were not run.

Each of 19 scenarios used a new world, seed 1301 (the constructor does not forward it to ARSA) and 45 warmup steps. Rays point along +Z from 3 m for shots and 0.7 m for punches. Step 0 is immediately after the command and 1 follows the first external Step. Sampling continues through 60. ΔZ refers to the selected part at the first step. Legacy Hit uses 7.5 N·s from Bench.Pistol or 11 N·s for an unblocked punch from Bench.Duel.

| Case | Officer → ARSA | Immediate HP and region | damage_scale at step 1 | ΔZ, mm | Legacy Hit ΔZ, mm |
|---|---|---|---|---:|---:|
| PM, chest | 10 → 2 | 78, Torso (3) | 0.64504 | 24.43 | 4.68 |
| PM, left forearm | 15 → 6 | 78, LeftArm (1) | 0.64504 | 103.39 | 55.74 |
| Punch, chest | 10 → 2 | 100, none | 1 | 82.43 | 6.84 |
| Punch, left forearm | 15 → 6 | 100, none | 1 | 94.26 | 80.28 |

At equal impulse, legacy Hit to the chest at 38 N·s gave 23.93 mm, HP 100, no wound and no reduction in damage_scale. At 140 N·s to the chest both paths gave identical ΔZ at step 1. On the forearm, legacy Hit at 140 N·s gave 715.76 mm. Never substitute a direct impulse for a punch.

At step 60, misses and mismatches (actual 2 versus expected 1 and 6 versus 5) matched the no-impact run’s transforms, telemetry and joint parameters. Restart reproduced the chest shot. Two full runs yielded identical CSV files and call logs. CSV columns cover step after command, expected part, health, wound region and point, damaged joint coefficient, state, selected slot displacement and both hands’ coordinates in Unity meters. See calls.log for actual index or rejection reason.

The Win64 DLL build and exports were verified. Windows execution, Unity 6000.3.30f1, visual response, CourtyardNiva, -kvI13 and combined -kvDuo remain open for integration. Playground was checked against source.
