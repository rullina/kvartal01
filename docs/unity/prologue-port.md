# U-81 · Niva prologue state sequence

See U-81 in `docs/unity/parity-table.md` in rullina/kvartal01. Code lives in `unity/Kvartal.Story/Arrival/` and tests in `unity/Kvartal.Story.Tests/PrologueFlowTests.cs`.

## Ported logic

The port covers `scripts/arrival/prologue.gd`, `lines.gd` and the phases in `cases.gd`. Nodes, cameras, models and audio playback remain separate.

- **Sequence.** `Beat` runs DRIVE → PARK → BOOT → LIFT → ROOM → REPLY → EVAC → HATCH → CLIMB → RADIO → LIVE → LATER.
- **Timed transitions.** DRIVE lasts 6.4 s, LIFT 4.99 s, REPLY 18.47 s, EVAC 18.23 s, CLIMB 6.13 s and LIVE 7.83 s. LATER returns control to the roof at 1.68 s.
- **Key transitions.** E, Space or Enter advances DRIVE, PARK, HATCH and RADIO immediately, BOOT from 1.05 s and ROOM from 3.7 s. R restarts. F2 jumps to LATER from every other beat.
- **Dialogue.** The 21 `ArrivalLines` entries specify a time window, recording ID, character, text and delivery. Wording and profanity stayed intact. The recording key is `roll_<id>`.
- **Subtitles.** While a cue is active and `SubtitlesEnabled` is true, show `Persona`, four spaces and the text. Never synthesize Yarik’s voice. `VoiceRequested` requests a recording. The adapter checks availability.
- **Events.** Microphone taps (DRIVE, LIVE), sounds (`fence`, `land`, `metal`, `boot1` and ladder steps `rung0/1`), staging (`ask`, `speaker`, `turn`, `rx`), captions and hints, fades and world state (rain, wind, school lighting and visibility of actors, cases and receiver).

## Checks

```
cd unity && dotnet test Kvartal.Story.Tests
```

Tests cover the full sequence with input, automatic progression without input, rejection of early E in BOOT and ROOM, F2 and R, ordered dialogue windows ending before their beat ends, subtitles and their setting, one playback per window, the same recording twice in REPLY, timed sounds and events, captions and world state.

In the Godot archive, `tests/prologue_dump.gd` writes `tests/golden/prologue_lines.json` from `lines.gd` and reads beat names and transition thresholds from the source of `prologue.gd`.

```
godot --headless --path . --script tests/prologue_dump.gd -- --out=tests/golden/prologue_lines.json
```

After refreshing the reference, a changed Godot line or threshold without the matching C# change fails the test.

## Outstanding Unity adapter work

Beat cameras (`_view` and manual mouse look), car and trunk motion from `DriveProgress`/`BootOpen`, case lift positions and rotations, audience, receiver and hatch, room audio (17 s, U-70), engine (U-51), recorded voice, return to the roof (`_resume_roof`, U-80/U-82) and legacy `--skip-drive` and `--rollcall` flags. Unity and Windows were untested. The comparison covered data and order only, with no visual checks.
