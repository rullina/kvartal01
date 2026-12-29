# E3 / #326 · Native Win64 player acceptance

**Win64 remained unverified on recheck.** The combined D3/E1/E2 revision with a ready player and a connected Windows PC were unavailable. This kit documents how to reproduce the checks. No gameplay run was completed.

| Check on 23 December 2026 UTC | Status | Evidence |
|---|---|---|
| Base and project version | Verified | `git ls-remote https://github.com/rullina/kvartal01.git refs/heads/main` → `3dba573f66248702ad6878c142d40527a71366a7` (first check `c60710c44b98a9d5df371f9f7b6f242bfd406fd1`). ProjectVersion.txt showed 6000.3.30f1 (2fdaaa454674). |
| Integrated build | Blocked | This base lacked DemoCompare/Host, tools/demo-compare/replay and docs/unity/demo-compare/acceptance. Draft [D3 PR #333](https://github.com/rullina/kvartal01/pull/333) at `e669d0d7c342ef53467485c691ee775f331247b2` had a separate scene and flag but lacked both native adapters and E1. **Never use this base SHA as the final player SHA.** |
| Plan, copy isolation, hashes, build stamp, rejection of corrupt tapes and mixed runs | Fixture checks passed | Linux x86_64, Python 3.12.16. The command below passed 19 tests and skipped one Windows Job test. Fixtures contain no SDKs. |
| Wrong OS guard | Verified | Linux `run` exited 1 before reading the player with `BLOCKED: native Windows x64 and a 64-bit x64 Python are required`. Plan returned 12 NOT_RUN rows. |
| ARSA and Open execution, separate repeats and missing SDK rejection | Unverified | 0/8 native runs. No Win64 player with verified real SDK versions. Historical mode runs excluded. |
| Courtyard / `-kvDuo`, absence of new objects and recovery after exit | Unverified | 0/4 runs. Legacy modes remained unrun and unchanged. |
| Physical input, sound, FPS and orphan processes on Windows | Unverified | No desktop Windows session, hardware or real run logs. |

## Prerequisites

1. Integrate [D3](https://github.com/rullina/kvartal01/issues/324), [E1](https://github.com/rullina/kvartal01/issues/323), [E2](https://github.com/rullina/kvartal01/issues/325) and their dependencies. Record the **full** integrated test commit SHA separately from this patch SHA. Check E2 `docs/unity/demo-compare/acceptance/README.md` at that revision. Its observations of the originals cannot replace player runs.
2. Use a separate clean checkout at that SHA and a trusted local Unity Win64 build with authorized real ARSA/Open SDKs. At build time write one ASCII line with the full SHA **from that build's HEAD** to a stamp in the output directory. Retain the original build log, exact command, Unity version and revision, SDK versions or commits and file lists. Never stamp retroactively or assign a SHA to another player. Verify the actual `-kvDemoCompare` entry at this revision. If it uses another entry or scene, adapt the matrix first. An ignored flag cannot count as a run. The old Courtyard release workflow is unsuitable for the standalone demo.
3. Use a dedicated Windows test profile on desktop with physical devices. Exclude Wine, WARP, `-batchmode`, `-noaudio` and previous players. Check for external SDK copies and search variables. Remove them from the test environment only, leaving the system unchanged. Temporary copies retain Unity PlayerPrefs. Restore identical game settings before each case via the built-in reset or a test profile snapshot. Never delete user data. Check for running game or diagnostic processes between cases.
4. Use **one** real E1 tape with an adjacent `.sha256` and separate authorized file lists for each SDK. If static linking prevents removal of just one SDK in a copy, mark that negative test blocked. Never substitute a dummy file. Without DLLs, `seal` cannot record a positive test. Exclude unverified DLLs, licenses and assets.

## Commands

Replace example paths with actual **Windows** operator values. Derive D3 CLI details and SDK names from the build. Runner E3 uses only the Python 3.10+ standard library. The full E1/E2 chain needs Python 3.11+, .NET 8 and Git. Run PowerShell from the clean checkout root.

```powershell
$tool = 'tools/demo-compare/win64/verify.py'
py -3 -B -m unittest discover -s tools/demo-compare/win64 -v
py -3 -B $tool plan
$sha = git rev-parse HEAD                                 # verified integrated SHA
$build = 'D:\private-e3\trusted-player'                   # build files only
$tape  = 'D:\private-e3\input\tape.xml'                   # plus tape.xml.sha256
$lock  = 'D:\private-e3\locked-build.json'                # new file outside the build
$out   = 'D:\private-e3\run-set-01'                       # new directory outside the build
# Use the values from the actual build manifest.
$exe = Read-Host 'Relative player path (use /)'
$stamp = Read-Host 'Relative path to existing build-time SHA stamp'
$arsa = Read-Host 'Relative path to ARSA SDK file'
$open = Read-Host 'Relative path to Open SDK file'
$arsaVersion = Read-Host 'Verified ARSA upstream version/SHA'
$openVersion = Read-Host 'Verified Open upstream version/SHA'
dotnet run --project tools/demo-compare/replay -- verify $tape
if ($LASTEXITCODE -ne 0) { throw 'E1 tape verification failed' }
# Repeat --arsa or --open for each additional file belonging to that SDK.
py -3 -B $tool seal --repo . --source $sha --source-stamp $stamp --build $build --exe $exe --arsa $arsa --arsa-version $arsaVersion --open $open --open-version $openVersion --tape $tape --out $lock
if ($LASTEXITCODE -ne 0) { throw 'Build was not sealed' }
foreach ($round in 1,2) {
    foreach ($case in 'arsa','open','no-arsa','no-open','yard','duo') {
        py -3 -B $tool run --lock $lock --build $build --tape $tape --out $out --case $case --round $round --timeout 900
        if ($LASTEXITCODE -ne 0) { Write-Warning "Check case.json for $case / $round (not counted)" }
    }
}
py -3 -B $tool inventory --lock $lock --out $out
```

`seal` checks checkout cleanliness, D3/E1/E2 paths and the build-time SHA. It computes SHA-256 for **every** build file and the tape. This establishes consistency only. Verify SDK origin, rights and execution separately. A DLL hash cannot prove loading.

Each row gets a fresh working directory. Cleanup removes only the temporary copy. The player runs directly as a GUI process in a Windows Job without a shell. On timeout, the worker and child tree terminate together. If Job creation or assignment fails, the game never starts. Verify exit and absence of orphans on a real PC, especially after launching separate diagnostics. Retry interrupted or failed attempts in a new directory. Preserve old `case.json` files unchanged.

## In-game checks

| Case (twice each) | Flags and files | Required actions and pass criteria. Otherwise do not count the run. |
|---|---|---|
| arsa / open | `-kvDemoCompare`, both SDKs present | In each separate process manually select the requested backend. Record its actual ID, version/SHA and capabilities in both UI **and** fresh native responses. Reset, restore the same profile, seed and view, and replay the same tape path printed by the runner. Save fresh RUN and sidecar in the case directory outside the temporary copy. Never load saved poses in place of execution. |
| no-arsa / no-open | `-kvDemoCompare`, omit only files exclusive to the requested SDK | Select the missing SDK. Record the exact explicit rejection and status from UI/events. Verify no native success or automatic backend switch. Check the other SDK remains present and separately selectable. Exit, restart and restore a healthy copy. Silence, crashes, game load failures and accidental substitution all fail. |
| yard | No mode flag | Open the normal courtyard. Check familiar controls, camera, interaction and exit. Compare objects and mode with the baseline courtyard. Diagnostics or an object snapshot must show no DemoCompare host, dummy or UI. Missing log entries alone prove nothing about object absence. |
| duo | Only `-kvDuo` | Verify legacy Duo launch and normal actions against the [courtyard route](../../duo-yard.md). Check for no DemoCompare objects or events and a clean exit. The ordinary courtyard cannot count as Duo. |

For every case record the PID from case.json, normal exit and a clean next launch. Begin round two from scratch. Retain both results without ranking engines or requiring matching physics. Separately record physical keyboard and mouse response, whether the operator heard the expected sound, FPS/frame time measurement duration and method, resolution, settings and hardware profile without personal data. Compare to the previous build under identical conditions. Mark unavailable devices or measurements “unverified”. Label window observations, log evidence and native data separately.

For real outputs saved as `run.xml` plus `.sha256` in each positive case, run these checks.

```powershell
dotnet run --project tools/demo-compare/replay -- verify $tape "$out/arsa-1/run.xml" "$out/open-1/run.xml" "$out/arsa-2/run.xml" "$out/open-2/run.xml"
dotnet run --project tools/demo-compare/replay -- spread $tape "$out/arsa-1/run.xml" "$out/arsa-2/run.xml"
dotnet run --project tools/demo-compare/replay -- spread $tape "$out/open-1/run.xml" "$out/open-2/run.xml"
py -3 tools/demo-compare/compare/pair_evidence.py $tape "$out/arsa-1/run.xml" "$out/open-1/run.xml"
```

`inventory` checks all 12 results against the lock and tape digest, entry commands, excluded SDK files, nonempty logs and exits. Even 12 EXITED results cannot establish a match automatically. If D3 cannot load the tape or export RUN through its actual game entry, report an integration blocker. Never substitute the E1 selftest.

## Delivery

Copy the [table](RESULTS.tsv) outside the checkout. For each row enter “passed”, “failed” or “unverified”, the reason, SHA-256 values for the corresponding case.json, log and/or RUN, and **separate** native and visual findings. In the header record merged SHA, Unity and SDK versions, build lock ID, shared tape SHA and exact commands. Hash local materials with `Get-FileHash -Algorithm SHA256 <path>`. Send only anonymized text, checksums and patch SHA. Never publish raw logs, PlayerPrefs, player, dumps, DLLs, media or assets. The owner decides acceptance.

## Verification at #326

Rechecked main at `3dba573f66248702ad6878c142d40527a71366a7` with project Unity `6000.3.30f1 (2fdaaa454674)`.
Linux passed 19 preparation, isolation and tracking tests and rejected a Win64 launch. One Windows test was skipped.
**Native acceptance blocked. Confirmed processes 0/12.** Missing final integration SHA, Win64 player with both verified SDKs, physical input, sound and FPS measurements.
After integration run two rounds of ARSA, Open, no ARSA, no Open, standard courtyard and legacy Duo on a dedicated Windows PC and fill in RESULTS.tsv.
Fixtures established neither acceptance nor rejection for any mode. The owner makes the final decision.
