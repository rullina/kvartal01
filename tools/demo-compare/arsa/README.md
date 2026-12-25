# DemoCompare B2 · ARSA · Bookish 316

Original scope of [#316](https://github.com/rullina/kvartal01/issues/316) at `c60710c44b98a9d5df371f9f7b6f242bfd406fd1`. This isolated candidate depends on B1 confirmation. It leaves the root object and folder, UI, legacy NativeBody and `-kvDuo` unchanged. C# uses the B1 managed port through `DemoSession`. It requires neither a third-party DLL nor snapshots from the previous demo.

## Runtime contract

The `kv_dc_arsa` bridge calls [arsa-core](https://github.com/thecapibara/ARSA/tree/f93b0d864304123d0ca2f792dc8d5a20e5de368a/core) directly. Only the test depends on the official WASM wrapper. Use `Cargo.lock` and build the pinned source tree. The adapter verifies the SDK revision and ABI version reported by the loaded bridge. An ABI identifier cannot authenticate an arbitrary DLL. `arsa_c_abi.dll` and the old courtyard plugin use a different ABI.

- Use `flat-lab` or `trip-test` with `arsa-standard` (1.78 m, 75 kg, 1×, active muscles, automatic recovery) or `arsa-standard-no-get-up` (only recovery changes). Step at 60 Hz. ARSA chooses native substeps. Seed 0 selects no external generator or seed configuration. Reject other seeds. The caller controls presentation independently of physics. Trip Test adds a separate dynamic block. The dummy still has 17 parts.
- Reflect X to convert local ARSA positions to world axes. Negate Y and Z for XYZW rotations. Read one dummy using `bone_id` 0–16 and its own body index array. Omit retargeting, visual bones and substitute poses.
- Pass segment strength directly to native shove. The source Shove button uses the upper limit of 190. This value neither guarantees delivered impulse nor defines a common unit across engines. Before mutation, query the finite segment and reject lengths above 100 m or excessive strength. Exclude the block from dummy parts. Report the applied hit ID and point. Misses and rejections produce no effects or substitute physics.
- Each session owns a world. Reset recreates it with the same profile. Reject repeated Dispose or Reset, stale input and unsupported parameters. Report `Unavailable` for a missing or incompatible library. Never switch engines or synthesize a frame.

## Reproduce on Linux x64 from this directory

```sh
cargo build --manifest-path native/Cargo.toml --locked --release
cargo test --manifest-path native/Cargo.toml --locked --release -- --nocapture
dotnet build probe/Probe.csproj -c Release
# 1. Start a fresh process without kv_dc_arsa installed.
dotnet probe/bin/Release/net8.0/Probe.dll missing
# 2. Start a fresh process with the new bridge.
LD_LIBRARY_PATH="$PWD/native/target/release" dotnet probe/bin/Release/net8.0/Probe.dll
```

To test before merging B1, append `-p:ContractsDir=/absolute/path/to/Contracts` to `dotnet build`. The original patch excluded B1 sources. The candidate used B1 `fb99902fd78eff9e05699d178c06c6a9767074d2`, `IDemoBackend.cs` SHA-256 `e36814a23a84243e5fbb06b8a6b5243ef988994f0e0b8a6ebae27431b994d982`, .NET SDK 8.0.428 and Rust 1.100.1 on Linux x64. Verify B1, B2 and the main project separately. For Windows x64 build this Cargo project on Windows, install the local `kv_dc_arsa.dll` in the designated Unity plugin folder and call `DemoSession(new ArsaBackend())`. The original patch excluded the DLL.

## Recorded results and limits

Both native checks passed. Rust compared all 17 poses at each of 750 steps with host builds of the official ArsaSim methods at the same revision. Each scene ran twice per recovery setting. Step 30 applied one frontal segment (0,1.3,3) → (0,1.3,-3), strength 190, ID 2. Maximum component difference was zero on the test machine. All states matched. Misses, invalid lengths or strengths and zero-length segments left subsequent motion identical to an untouched control world. The `DemoSession` P/Invoke probe passed 1,675 native checks and six checks in a fresh process without the plugin, including both resets, repeats and duplicate delivery prevention.

[A2 observations in PR #328](https://github.com/rullina/kvartal01/pull/328) recorded STUMBLING then FALLING in both browser scenarios. Trip Test showed RECOVERING with recovery on and none over 12 seconds with it off. Native Flat ON first reached STUMBLING, FALLING and DOWNED at steps 1, 13 and 37 after shove. Trip ON reached them at 1, 12 and 40. RECOVERING first appeared at step 149 (~2.48 s), followed by returns to DOWNED and finally RECOVERING. OFF remained DOWNED in that window. The browser HUD first displayed RECOVERING at 6.719 and 6.993 s. Browser clicks, frame rate and wall time differ from fixed rays and simulation ticks. These observations establish neither matching trajectories nor matching transition times. The original probe did not test Unity Editor or Player, native Windows, FPS, graphics or audio.

[A3 register in PR #327](https://github.com/rullina/kvartal01/pull/327) covers local ARSA dependency use. Preserve the [Apache-2.0 license](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/LICENSE) and [NOTICE](https://github.com/thecapibara/ARSA/blob/f93b0d864304123d0ca2f792dc8d5a20e5de368a/NOTICE) for Vitaly and ARSA contributors. The original patch distributed no SDK sources, visual assets, libraries or builds. Review dependency licenses and NOTICE before separate distribution. This probe establishes neither Unity readiness nor third-party asset rights.

## Grab probe

The bridge exposes native `start_grab`, `move_grab` and `end_grab` for dummy parts. Pass inputs and the grab point in Unity axes. ARSA solves holding and release. The earlier bridge still supports shove and returns `Unsupported` for grabs. World reset clears the grab.

After building the bridge and .NET probe, run from this directory.

```sh
LD_LIBRARY_PATH="$PWD/native/target/release" dotnet probe/bin/Release/net8.0/Probe.dll grab
```

The native test compares Flat Lab and Trip Test with ARSA Playground's `raycast_and_grab`, `move_grab` and `end_grab` at the same revision. It checks 60 drag steps and 60 steps after release. C# also checks misses, lifting a selected part, release and reset during a grab. DemoCompare connects the cursor and visible tether. Run Unity to verify rendering.
