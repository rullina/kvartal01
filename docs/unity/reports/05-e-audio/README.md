# 05-E · Courtyard, footsteps and Niva audio

18 December 2026. Git excludes builds, source recordings and the private preview mix.

| Stage | Result |
| --- | --- |
| [#149](https://github.com/rullina/kvartal01/pull/149) | Separate profile and AudioMixer, courtyard ambience, surface footsteps, engine, tires and braking. |
| [#151](https://github.com/rullina/kvartal01/pull/151) | Automatic binding only in CourtyardNiva. One existing listener and five sources. Actual movement drives steps, chassis state drives braking, cabin quieter than exterior. Shared scene, generator, packages and controls unchanged. |
| [#148](https://github.com/rullina/kvartal01/pull/148) | Three-way comparison at 4dfd09c against #151 found no text conflicts in shared vehicle files. Nothing merged. |

## Revisions

- Main snapshot `2caee74f9fd645c3d754fa27bd94f9633ff8b0b5`. Working base [#144](https://github.com/rullina/kvartal01/pull/144), `610c445122d4c872122ee41a1b73efd75d447bba`.
- #149 code `8c0a88a40a1c20b95491c0827180ab347036f824`, final `534c63356101133c9fd0686e852d5e8a12d71deb`. [Changes](https://github.com/rullina/kvartal01/compare/610c445122d4c872122ee41a1b73efd75d447bba...534c63356101133c9fd0686e852d5e8a12d71deb).
- #151 code `7183de27ef719135002abcec12df348e8ce4d1bf`, final `539f97dd1a4a076ff39d6a96970e8a002d96928e`. [Changes](https://github.com/rullina/kvartal01/compare/534c63356101133c9fd0686e852d5e8a12d71deb...539f97dd1a4a076ff39d6a96970e8a002d96928e).

## Checks

- Linux x86_64, .NET SDK 8.0.408. 24/24 for [module](host-checks-module.txt) and [binding](host-checks-scene.txt), including 27,200 vehicle states and eight original procedural signals.
- [Git and Unity structure](repository-checks.txt) had zero errors. Warnings outside 05-E diff.
- [Unity CI #149](https://github.com/rullina/kvartal01/actions/runs/50358507834) passed 18/18 EditMode including profile loading and three buses. Win64 build and automated Wine route passed. PlayMode compiled only. Wine had no audio device.
- [Unity CI #151](https://github.com/rullina/kvartal01/actions/runs/50362831813) EditMode XML (artifact 17256676155) reported 18 passed, 0 errors, 1 skipped. `CourtyardAudioStartup.StandardPlayInstallsTheScopedPreset` skipped because the open scene already had an AudioListener. Automatic binding remains unverified by this run.
- [First corrected run #152](https://github.com/rullina/kvartal01/actions/runs/50363937205) at `0fa573c` had [19 passed, 1 failed](unity-editmode-152-first.txt). Local profile selection passed. Binding stopped before assertions because Unity rejected adding a scene over an unsaved one.
- New `RuntimeBindingWiresTheScopedPreset` leaves editor scenes open and unsaved. It creates a temporary scene in Play Mode and explicitly binds to check listener reuse, five sources, bus, reset and unload. Automatic load events and audio output remain outside this test. A separate PlayMode test covers automatic loading in generated CourtyardNiva.
- FFmpeg measured [source peaks](source-peaks.txt) at the pinned base. [Offline mix levels](offline-preview-levels.txt) cover a separate listening preview only, excluding Unity master output.

## Local recordings

Outside Play Mode, select **Kvartal → Звук 05-E → Подключить локальные WAV** to validate and assign six existing local WAVs for Editor Play Mode only. The default profile, builds, ambience and asphalt footsteps stay unchanged. Git ignores the clips, local profile and their .meta files. Standard Player builds exclude the folder, which is outside Resources.

[34 C# checks](host-checks-local-wav.txt) cover all six formats and reject incomplete WAVs, malformed layouts and bad channels. [Hashes and source parameters](local-wav-sources.tsv) apply to this exact base. Menu invocation, native Unity import and listening to the short brake clip transition remain unchecked.

## Review fixes

[Changes, logs and test cases](review-fixes.md).

## Win64 profile

[Neutral Win64 profile setup and acceptance](win64-profile.md).

## Neutral Win64 acceptance

[Load log, compatibility and double reset test](neutral-ci-events.md).

## Reproduce

```sh
dotnet run -c Release --project "unity/Kvartal01/Assets/Kvartal/DemoAudio/Tests~/HostChecks/Run.csproj"
```

[Unity setup, events and commands](../../../../unity/Kvartal01/Assets/Kvartal/DemoAudio/README.md) · [Source credits](../../../../credits/demo-audio-05.md).

Final verification requires Unity 6000.3.30f1 and working Windows audio output. Run PlayMode, walk, enter, switch camera, brake, exit and restart the scene twice. Confirm single ambience, silent footsteps in the car and audible output without clipping. Excludes gunfire and combat glass breakage.
