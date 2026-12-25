# I-13 · Two Fighters · Open Delirium++ · #287

Module for [rullina/kvartal01 #287](https://github.com/rullina/kvartal01/issues/287), base `18677ba2370f1c256646716164fa2c7f77b18440`. Call only from the coordinator’s mode. Startup, scene, shared files and build are unchanged.

## Integration

For a confirmed contact, call exactly one method once on `new NativeBody(true, seed)` before the next `Step`.

```csharp
public bool DuoOpenShot(int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
public bool DuoOpenPunch(int slot, Vector3 from, Vector3 at, Vector3 dir, out string status)
```

* Use Officer indices 0…20. Points use Unity meters relative to the initial foot position. For a punch `from` is the attacker’s head position. `at` is the actual contact point and `dir` points into the target, |dir² − 1| < 0.001. The module swaps Y and Z. The lead handles range, target selection and deduplication. ClickToFight limits punches to 3 m. Skip the call on a miss.
* `true` means the native command succeeded. Log `status` for the actual part, code and, for a shot, input health. Both SDK pushes select the nearest capsule. A mismatch with `slot` returns `false` before impact. After warmup with seed 1301, clavicle centers 13 and 17 mapped to 10. The other 19 centers matched. This depends on the specific pose. Never substitute another bone’s center.
* On rejection, never repeat the contact or call Hit. In the SDK sequence the push precedes the task. If the task fails after a successful push, status contains `push=0` or `pushed=True`. Recreate the body for a clean repeat. Wrong mode, disposed body, invalid inputs, ABI error or missing export cause explicit rejection.
* Use the existing `a` and `w`. The constructor enables own, checks provisional, creates the floor and 21 parts, selects LEAD, starts balance and runs 45 steps. Restarting balance would disrupt the reaction. Both methods leave stepping to the coordinator.

## Sample parameters

Reviewed [SDK 2ff3653](https://github.com/lucsss86/Open-Delirium-PlusPlus/tree/2ff3653bf97b6edf44e1572fbdea45a8fd4b871c), specifically `bindings/unity/Samples~/ClickToFight/ClickToFight.cs`, `bindings/unity/Runtime/DeliriumRagdolls.cs`, `include/delirium_physics.h` and `src/lib.rs` under `crates/delirium-sdk`. For nearest-part selection see `crates/delirium/src/ragdoll.rs`. See [credits](../../credits/i13-zvezda.md) for material restrictions. Keep LICENSE and CREDITS.md with the local SDK. No third-party game data was loaded.

| Input | Units and bounds | Value and use |
|---|---|---|
| Shot | Impulse in N·s, no slider range specified | 40 along dir, multiplier 1. One nm_agent_apply_push followed by nm_agent_task_shot with POWERFUL_WEAPON |
| Task speed | m/s | task_shot defaults to 400, independent of impulse |
| Sample health | Points 0…200, typical SDK range 100…200 | Start at 200, subtract 40 per accepted shot, floor 0. The second shot leaves 120. A new instance resets the counter. Below 50 the SDK marks death. For head part 12 the SDK defaults to 0 inside the task |
| Melee | N·s, no slider range specified | 30 along dir, multiplier 1. nm_agent_task_melee_hit applies the impulse itself |
| passive | 0 or 1 | 0 for normal reaction. 1 maps to timid in the SDK and was not tested separately |

Task inputs apply to current contact without reset. These fixed ClickToFight values have no separate panel control. Selection of other taskparams sets, force ranges and override effects remain unconfirmed. The POWERFUL_WEAPON name alone cannot establish that an external weapon table loaded. Post-shot readings `shot.maxSteps=6` and `shot.bodyStiffness=10.5` apply to this profile.

## Isolated run

Run from the repository root in x64 PowerShell with .NET 8 SDK. Set OD to the SDK checkout at the specified SHA. Write output outside Assets.

```powershell
$out = Join-Path $env:TEMP ("duo-open-" + [guid]::NewGuid())
dotnet build tools/unity-i13/duo-open/Probe.csproj -c Release -o $out --artifacts-path "$out/build"
if ($LASTEXITCODE) { throw "build" }
Copy-Item "$env:OD/SDK/bin/windows/delirium_physics.dll","$env:OD/LICENSE","$env:OD/CREDITS.md" $out
Push-Location $out
try {
    dotnet Probe.dll
    if ($LASTEXITCODE) { throw "probe" }
} finally { Pop-Location }
```

Before loading, Probe checks the SHA-256 from `tools/unity-i13/native.py` and loads the DLL by absolute path. Expect PASS and steps.csv. The build compiles original NativeBody parts with local UnityTypes.cs structs for Unity types. The Win64 DLL performs the calculation. Do not copy the plugin into Assets. DuoOpenTests are Explicit because standard BenchTests verifies that plugins are absent from the editor.

### Recorded results

Linux, Wine 10.0, .NET 8.0.20 win-x64, .NET SDK 8.0.414. DLL `3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15`. Two runs with 19 create/dispose cycles each produced byte-identical CSV files. Each case used seed 1301, a 1/60 s step and 120 steps after the command. CSV step 0 is immediately after the command and before stepping. CSV vectors use Unity coordinates. Logged nm_agent_get_param responses use SDK coordinates. For dir (0.36, −0.48, 0.8) the SDK returned velocity (144, 320, −192) m/s. Part and point matched, including the extra contact offset by (1, 2, −3) cm.

The table gives maximum distance in meters between positions of the same part in two runs. The first comparison uses legacy Hit with 7.5 N·s for the PM and 11 N·s for an unblocked punch from Bench.Pistol and Bench.Duel. The second uses only the standard push at the same strength as the new command.

| Contact | Versus Hit | Versus push alone | First divergence >1 mm |
|---|---:|---:|---:|
| Chest 10, shot | 0.2660 | 0.4603 | Step 2 |
| Left forearm 15, shot | 0.4884 | 0.5096 | Step 2 |
| Chest 10, punch with gaze shift | 0.1307 | 0.0238 | Step 2 |
| Chest 10, punch with flinch | 0.2480 | 0.1675 | Step 2 |

* Codes for push, shot, melee and direct control apply_impulse calls were 0. Legacy Hit returns void and its trajectory matched the direct ABI call. Omitting the command simulated a miss. Both the miss and a rejected 15→10 contact matched rest with peak difference 0.
* The hybrid shot task remained active with `task_running=1` through the observation window. Across four punches, the attacker’s position appeared once in `bodyBalance.headLookPos` and three times in `upperBodyFlinch.pos`. For melee, `task_running=0` matches the SDK implementation. These counts cannot estimate probabilities. The reaction generator is process-wide. Immediately after firing at step 0 the balancing flag was 0. At steps 1…120 it was 1. It stayed 1 for punches. No falls occurred.
* NUnitLite 3.13.3 separately ran 4/4 tests outside the editor. Native Windows, Unity Editor, D2 visuals, paired -kvDuo, CourtyardNiva and -kvI13 were untested. The coordinator owns combined verification.
