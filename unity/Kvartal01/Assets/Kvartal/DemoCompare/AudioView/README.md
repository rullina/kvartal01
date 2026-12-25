# DemoCompare D2 · AudioView (#322)

Use one `Kvartal.DemoCompare.AudioView.DemoCompareAudioView` in the shared room for both backends. Add it explicitly. It adds no AudioListener and leaves DemoAudio, the courtyard, `-kvDuo`, global pause and AudioSettings unchanged. Original decaying tones provide game cues without external recordings or Phoria assets. Both backends share master, Action and Contact levels and 1–16 voices (default 4).

## Integrate in D3 after confirming B1

Add or retrieve the component on an active room object with one listener. At round start and after a backend change, capture `ulong session = view.BeginSession()` in that session's handler. On the main thread submit only confirmed gameplay results. Never infer contacts from raw input, attempts, unconfirmed collisions or snapshots.

```csharp
view.Submit(session, confirmedActionId, AudioCueKind.Action);
view.Submit(session, confirmedContactId, AudioCueKind.Contact, materialKey);
```

Submit the two calls independently. A miss produces no Contact. Only play Action if separately confirmed. Assign each a stable ID. Repeated IDs remain silent even when the cue kind changes. Never generate IDs on delivery. Match `wood` and `metal` without case sensitivity. Use the generic contact for unknown or empty keys and as the only fallback for a missing specific clip. Return Unavailable if neither exists. D2 defers to B1 for physics results.

`SetPaused(true)` stops one-shots. Count paused events without queuing them. `SetPaused(false)` never replays them. When all voices are busy, consume the new ID and return Busy without stealing a voice. Capture `view.Counts` before `BeginSession()`. Unsubscribe on exit and call `EndSession()`. OnDisable ends the session too. New rounds stop old voices and permit ID reuse. Late callbacks retain the old token. Generations are component-local. Never bind old callbacks to a replacement component.

Partition `Received` into WrongSession, Duplicates, SessionFull and Unique. Partition Unique into ActionIssued, ContactIssued, WhilePaused, Unsupported, NoVoice and Unavailable. GenericContacts also counts generic material selections. At 131,072 distinct IDs, reject new ones until reset and retain all old IDs. Issued counts `AudioSource.Play()` requests. Verify audibility separately.

## Dependency checks

Provisional B1 `fb99902f` (#315) supplies `PartId` and optional `Point` in `ContactEvent`. It supplies no eventId, material or confirmed Action. Confirm the interface before connecting. Give each backend instance and epoch a distinct D2 generation. For `DemoSession.Contact(command)` accept only the matching successful `Reply` with `Event.HasValue` and a stable shared stream ID. Skip results without a shared ID. Never derive it from part, location or delivery time. Require separate Action confirmation. Use the generic contact without verified material. Begin a generation only after successful Reset/Epoch++. Unsubscribe before switching backends. The example in `Tests~/B1` compiles against real types outside Unity.

[A1 #329](https://github.com/rullina/kvartal01/pull/329) observed a missed grab in headless mode, which provides no audio reference. [A3 #327](https://github.com/rullina/kvartal01/pull/327) proposes procedural cues. This module contains no Phoria or SDK code or recordings. These references imply no PR approval.

## Verification

- Check logic and PCM with `dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoCompare/AudioView/Tests~/Logic/Logic.csproj`.
- Check B1 with `dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoCompare/AudioView/Tests~/B1/B1.Check.csproj -p:B1Dir=/absolute/path/to/Contracts`. Reference pinned IDemoBackend.cs and DemoSession.cs without copying them into D2.
- Run Unity 6000.3.30f1 → Test Runner → PlayMode → `AudioViewPlayModeTests` for component, pool, round boundaries and counters.
- In a clean unsaved Windows Editor scene, keep one active camera with AudioListener. Attach `DemoAudioListeningCheck` to an empty object and enter Play Mode with sound enabled. Listen at 1.4 s intervals for action, metal, silence, generic contact, three silent steps and action after reset. Expect ActionIssued=1, ContactIssued=2, Duplicates=2 and WhilePaused=1 in session one. This isolated Editor/Development Build check uses no simulated backend. Keep it out of production scenes and the D3 room.
- After B1/D3 integration, listen on a Windows PC with the intended device selected. On each backend test action without contact, confirmed contact, duplicate ID delivery, unknown material, pause, resume and reset. Compare audible Action and Contact cues separately against counters. Record build, backend, profile, volume, device, observations and discrepancies. Only an actual listening run verifies audibility.
