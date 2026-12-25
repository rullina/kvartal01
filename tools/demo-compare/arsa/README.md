# DemoCompare B2 · ARSA · Bookish 316

Isolated candidate for [#316](https://github.com/rullina/kvartal01/issues/316) at base c60710c44b98a9d5df371f9f7b6f242bfd406fd1. Apply only after confirming B1. This candidate leaves game integration, root object/folder, UI, legacy NativeBody and -kvDuo untouched. C# uses the B1 managed interface through DemoSession without third-party DLLs or prior lab snapshots.

## Runtime

The project's kv_dc_arsa bridge calls [arsa-core](https://github.com/thecapibara/ARSA/tree/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core) directly. Only the test depends on the official WASM wrapper. Cargo.lock pins versions. Never substitute arsa_c_abi.dll or rename the old courtyard plugin. Its ABI differs. The adapter checks SDK revision and ABI version from the loaded bridge. Build from the pinned tree because an ABI identifier alone cannot authenticate an arbitrary DLL.

- Scenarios are `flat-lab` and `trip-test`. Profile `arsa-standard` uses 1.78 m, 75 kg, 1× strength, active muscles and automatic recovery. `arsa-standard-no-get-up` changes only automatic recovery. The shared step runs at 60 Hz. ARSA chooses native substeps. Only seed 0 is supported, meaning no external generator or seed setting. The caller's presentation profile leaves physics unchanged. Trip Test adds a separate **dynamic** bar outside the dummy's 17 parts.
- Reflect X from ARSA local coordinates to the port's world axes. Negate Y and Z for XYZW. Snapshots for one dummy use bone_id 0..16 and a dedicated body index array. No retargeting, visual bones or fallback poses.
- Segment commands pass strength 1:1 to native shove up to and including 190. The source Shove button uses 190. This neither guarantees a delivered impulse nor defines a cross-engine unit. Native finite-segment testing checks hits **before** mutation. Reject lengths above 100 m and strengths outside the supported range. The bar remains separate. Events carry the actual ID and point from application. Misses and rejections produce no effect or substitute physics.
- Each session owns a world. Reset recreates the native world with the same profile. Reject repeated Dispose/Reset, stale input and unsupported parameters. Missing or incompatible libraries yield Unavailable without fallback to Open, ARSA or a fabricated frame.

## Reproduce on Linux x64 from this directory

```sh
cargo build --manifest-path native/Cargo.toml --locked --release
cargo test --manifest-path native/Cargo.toml --locked --release -- --nocapture
dotnet build probe/Probe.csproj -c Release
# 1. Start a fresh process without kv_dc_arsa installed.
dotnet probe/bin/Release/net8.0/Probe.dll missing
# 2. Start a fresh process with the newly built bridge.
LD_LIBRARY_PATH="$PWD/native/target/release" dotnet probe/bin/Release/net8.0/Probe.dll
```

To test before merging B1, add `-p:ContractsDir=/absolute/path/to/Contracts` to dotnet build. This patch excludes B1 source. Tested B1 candidate fb99902fd78eff9e05699d178c06c6a9767074d2 with IDemoBackend.cs SHA-256 e36814a23a84243e5fbb06b8a6b5243ef988994f0e0b8a6ebae27431b994d982, .NET SDK 8.0.428, Rust 1.100.1 and Linux x64. The original lab alone cannot verify separate builds of B1, B2 or the main project. For a future local Windows x64 run, build the same Cargo project on Windows, place **local** kv_dc_arsa.dll in the integrator's designated Unity plugin location and call DemoSession(new ArsaBackend()). This patch excludes the DLL.

## Checks and differences

Two native checks passed. Rust compared all 17 poses at each of 750 steps against official ArsaSim methods from the same commit built for the host, twice per scene and ON/OFF setting. Step 30 used one fixed frontal segment (0,1.3,3)→(0,1.3,-3), strength 190, ID 2. The maximum pose component difference on this machine was 0. States matched at every step. A miss, unsupported length or strength and a zero segment left subsequent motion identical to an untouched second world. C# through DemoSession and P/Invoke passed 1675 native-world checks and 6 checks in a separate process without the plugin, including both resets, repeats and duplicate delivery prevention.

[A2 observations in PR #328](https://github.com/rullina/kvartal01/pull/328) showed STUMBLING then FALLING in both browser scenarios. Trip Test showed RECOVERING with ON, never with OFF within twelve seconds. Native Flat ON first reached STUMBLING/FALLING/DOWNED at steps 1/13/37 after the shove. Trip ON reached them at 1/12/40 and first reached RECOVERING at step 149 (~2.48 s), returned to DOWNED and ended the window in RECOVERING. OFF stayed DOWNED in this window. A2 first **read the HUD** showing RECOVERING at 6.719 and 6.993 s. Browser clicks, frame rate and wall-clock readings cannot establish SDK transition times. The native run used a fixed ray and exact simulation ticks. Neither trajectories nor transition times are claimed to match the published demo. Unity Editor/Player, native Windows, FPS, graphics and sound were untested.

Per the [A3 register in PR #327](https://github.com/rullina/kvartal01/pull/327), ARSA is a local dependency. Original [Apache-2.0 license](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/LICENSE) and [NOTICE](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/NOTICE) apply to Vitaly and ARSA contributors. This delivery excludes SDK sources, visuals, binary libraries and builds. Address NOTICE, licenses and dependencies before any separate build transfer. The patch confirms neither Unity integration nor rights to third-party material.

## Grab probe

The bridge exposes the native `start_grab`, `move_grab` and `end_grab` operations for dummy parts. Inputs and grab points use Unity axes. ARSA computes the hold and release. The previous bridge still accepts a shove but returns `Unsupported` for grabs. Resetting the native world clears the grab.

After building the bridge and .NET probe, run from this directory.

```sh
LD_LIBRARY_PATH="$PWD/native/target/release" dotnet probe/bin/Release/net8.0/Probe.dll grab
```

The native test compares Flat Lab and Trip Test against ARSA Playground's `raycast_and_grab`, `move_grab` and `end_grab` at the same commit for 60 drag steps and 60 post-release steps. C# separately verifies a miss, lifting the selected part, release and reset during a grab. The DemoCompare scene connects cursor control and the visible tether. Visual verification requires Unity.
