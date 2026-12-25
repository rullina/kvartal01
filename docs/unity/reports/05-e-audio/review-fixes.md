# 05-E · Review fixes for #152

Base `e71f831ed8db8e305388e6097e2e6aa8316c60f2`. [Review](https://github.com/rullina/kvartal01/pull/152#pullrequestreview-6416634450). Astra 6.2 Ultra handled separate importer, playback and chassis signal tasks. Diff excludes builds and recordings.

| Finding | Fix |
| --- | --- |
| Menu reported ready after WAV disappeared | Recheck six slots. Importer reports missing files, modified copies or no-op. With consent fill empty slots only. Preserve user assignments. |
| Repeating `pads.wav` jumped at loop boundary | One brake source plays once per braking interval with smooth attack and fade, no loop. Reset clears old scene state without carrying audio over. |
| Handbrake sounded with only front wheels grounded | Require rear wheel contact for handbrake sound. Service brake remains proportional to its command. Disabled vehicles supply no current telemetry. Physics and input unchanged. |

## Evidence

- [34 host checks](host-checks-review-fix.txt) on Linux x86_64/.NET 8.0.408 include six original WAVs. Pure C# only, no Unity import.
- [14 recovery checks](host-checks-import-recovery.txt) with real temporary files and Unity API stubs cover normal repeat, refusal, missing WAV recovery, user assignments, differing copies, corrupt and missing sources. No native Unity Editor.
- [9 checks of actual SampleBrake](host-checks-brake-envelope.txt) with stubbed AudioSource and time cover silent start, softened attack/release and tail, no repeats, gain cap and pause. Added Unity PlayMode test for one recording per interval, fade and immediate reset. Requires audio output.
- [8 checks of actual handbrake getter](host-checks-handbrake-contact.txt) with stubbed chassis data cover front axle, rear axle, separate handbrake and service brake, no contact, Park, disabled object and missing chassis.
- [Last CI before fixes](https://github.com/rullina/kvartal01/actions/runs/50365612553) passed 20/20 EditMode, Win64 build and automated Wine route. Wine lacked audio output, leaving audibility unverified.
- Verify new CI and Unity PlayMode at the patch SHA. Listen to final audio including the short brake recording on Windows.

## Manual acceptance in Unity 6000.3.30f1

1. Connect WAVs in a separate local copy. Back up and remove one imported WAV copy. Wait for Unity import. Repeat command and confirm the missing slot appears. Recovery must restore only that slot. Canceling or encountering a different existing copy must preserve profile and user recordings.
2. In neutral CourtyardNiva test short, sustained and repeated braking. Expect no loop seam on long holds or abrupt cutoff on release. Restart twice and check no old tail remains.
3. In the neutral contact test keep front axle grounded and lift rear. Handbrake alone must be silent, service brake audible. Check cabin and exterior camera separately with working audio output.
