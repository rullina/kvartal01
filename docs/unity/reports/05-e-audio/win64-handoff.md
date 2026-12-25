# 05‑E · Win64 checks after review #154

**Input** [#154](https://github.com/rullina/kvartal01/pull/154), `ce2e06b7d76d19e0c88aeace0d4b2b90c82e759e`. Prior profile and six approved recordings preserved. Strengthened packager checks and local acceptance tooling. Scene and controls unchanged. Combat events excluded.

## Verified before revision

[Native CI on base revision](https://github.com/rullina/kvartal01/actions/runs/50372964399/job/155404607841) passed **21/21 EditMode** and Win64 build. Build log recorded `05E_WIN64 packed=6/6 [idle.wav, asphalt.wav, gravel.wav, pads.wav, step_grass0.wav, step_gravel0.wav] fallback=0 []`. Automated CourtyardNiva route passed in Wine (CI merge SHA `5ca31651b4091f9f01627ba788defefeeeb654d6`). Retained log lacks `05E_WIN64_PLAYER` because workflow prints `KV-` lines from Player.log. Runner ALSA lacked default PCM. Player loading and audibility remain unverified. Win64 archive unpublished. Only EditMode XML available.

## Changes

- Missing NOTICE or mismatch with approved UTF‑8 blocks WAV registration. SHA‑256 after CRLF → LF only is `cd069882f656bb4ad04c137444413efad6bc3523909ad4535327fa47e16e3476`. Reject placeholders, changed text and invalid encoding.
- Check reserved name `Kvartal05E` case-insensitively among direct children of `Assets/StreamingAssets`, both files and directories. Conflict stops build and preserves files.
- Explicit scene or active scene with an empty list must match canonical generator path `Assets/Kvartal/Vehicles/NivaPilot/Generated/CourtyardNiva.unity`. Filename alone cannot trigger packaging.
- [Local verifier](../../../../unity/Kvartal01/Assets/Kvartal/DemoAudio/Tests~/HostChecks/verify_win64_player_log.py) checks one Player marker against six known names and detects duplicates, omissions, extras and unexpected fallbacks.

## Revision checks

- [24 combined packager checks](win64-harden-build-checks.txt) on Linux / .NET 8.0.408 with Unity API stubs cover LF/CRLF, placeholder/missing/corrupt NOTICE, different scene path, case-insensitive file and directory conflicts, original WAVs and absence of private Editor profile from registered paths.
- [10 synthetic log parser checks](win64-log-checker-checks.txt). Native EditMode tests added for approved NOTICE, conflict and canonical path. Verify at patch SHA.

## Acceptance 06/07

Build standard CourtyardNiva for Win64 from a local working copy into a normal local folder. For each trial start a **new Player process** with `-logFile <new-file>`, enter the courtyard, then close the process. Run from repository root.

```powershell
py -3 "unity/Kvartal01/Assets/Kvartal/DemoAudio/Tests~/HostChecks/verify_win64_player_log.py" "<new-file>"
```

Expect six loaded WAVs and empty fallback in a clean build. In a separate build copy temporarily remove one WAV and repeat in a fresh process with e.g. `--expect-fallback pads.wav`. This checks clip selection/loading. **Audibility requires separate testing.** On working Windows output listen to courtyard, footsteps, driving, braking and cabin, reset twice and verify sources never accumulate. This report authorizes no merge or publication of builds or WAVs.
