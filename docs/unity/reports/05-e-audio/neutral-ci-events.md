# 05‑E · Neutral Win64 log and audio acceptance

**Input** [#154](https://github.com/rullina/kvartal01/pull/154) `fb9c97998724360ec5fdb969d0c127884cb91a06`, branch `unity/demo-05-audio-events`. Checked against [updated 05‑E brief](https://github.com/rullina/assets/blob/9a12c9a11b750e7005c83a4fd10970abd57a186c/docs/demo-prompts/05-E-audio.md). Previous profile, Win64 packager and clips retained. Shared generator, scene, packages, controls, physics and global ISfxService registration unchanged. Combat audio events excluded.

## Changes

- All three loader outcomes log `KV-AUDIO 05E_WIN64_PLAYER loaded=[…] fallback=[…]`. List format unchanged. Verifier still accepts old logs. The existing workflow already prints `KV-` lines.
- Optional `--expect-sha` requires one CourtyardNiva `KV-PLAYABLE START` line with that revision in the same full log. CI uses the build SHA, possibly a temporary merge commit distinct from PR branch head. The verifier does not check file age.
- A dedicated neutral EditMode test enters Play Mode, creates a temporary scene and explicitly binds. After two Bind + Install + ResetPlayback cycles it checks one original listener, the same five AudioSources and actual mixer group references. It separately checks silent stationary steps, exterior source positions and reduced cabin spatial blend. Unload must remove all five sources. Audibility and automatic standard scene load events remain outside coverage.

## Evidence limits

- Previous [Unity CI](https://github.com/rullina/kvartal01/actions/runs/50372964399/job/155404607841) at `ce2e06b7` passed 21/21 EditMode, registered 6/6 verified WAVs for packaging, built Win64 and ran CourtyardNiva in Wine. `05E_WIN64 packed=6/6` means registration only. The old retained log lacks the loader event. ALSA had no output device.
- At `fb9c979` both [Unity](https://github.com/rullina/kvartal01/actions/runs/50376967175/job/155420301059) and [.NET](https://github.com/rullina/kvartal01/actions/runs/50376967173/job/155419482147) stopped after repeated PR merge snapshot checkout failures. No tests or build ran for that revision.
- Compatibility from common base `610c445`. Current [#150](https://github.com/rullina/kvartal01/pull/150) `b33ffc06` and [#157](https://github.com/rullina/kvartal01/pull/157) `e74af2d4` leave the three neutral patch files untouched. All three inputs share Unity workflow blob `3cb73f7c94c846c5a579e51abc9e58e77e3be525` and retain neutral `NivaPilot.Configure` and `DrivingCheck` signatures. Board and status summary histories overlap. No combined three-branch build ran.

## Local branch checks

- [20 log parser cases](neutral-kv-audio-checks.txt) cover old and new prefixes, full and partial recordings, duplicate line and SHA mismatch. Synthetic `grep '^KV-'` filter passes the new marker.
- [12 decoder checks](neutral-kv-audio-decoder.txt) on Linux, .NET SDK 8.0.408 cover six pinned WAVs, corrupt/extra fields and the Windows branch with Unity API stubs. No Unity or audio device run.
- Unity 6000.3.30f1. Verify new test in native CI at final SHA. Local Unity Editor and Windows audio output unavailable.

## Acceptance 06 / 07

1. For 06 use a fresh standard CourtyardNiva build. Check `05E_WIN64 packed=6/6` and a separate `KV-AUDIO 05E_WIN64_PLAYER loaded=[…] fallback=[]` line. Full Player.log must cover one fresh launch. In CI match `KV-PLAYABLE START` SHA against build `SOURCE_SHA` and verify route success via `KV-PLAYABLE PASS`.
2. Check the full local log with a known SHA.

```sh
python3 "unity/Kvartal01/Assets/Kvartal/DemoAudio/Tests~/HostChecks/verify_win64_player_log.py" --expect-sha "$SOURCE_SHA" "$report/player.log"
```

3. For 07 run the neutral route on real Windows audio output. Check courtyard, footsteps, engine, tires, brake, cabin/exterior cameras and two resets. Measure Master peaks. Six loaded AudioClips prove selection only. Audibility needs listening. [Clip and level matrix](win64-profile.md), [packager and path checks](win64-handoff.md). Never publish builds, recordings or full Player.log with local data externally.
