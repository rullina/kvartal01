# DemoCompare D2 · AudioView (#322)

Use one `Kvartal.DemoCompare.AudioView.DemoCompareAudioView` in the shared room for both backends. It never installs itself, adds an AudioListener or changes DemoAudio, the courtyard, `-kvDuo`, global pause or AudioSettings. The module synthesizes reference cues from simple decaying tones without third-party recordings, assets or Phoria audio. Both backends share one profile with master, Action and Contact levels and 1–16 voices (default 4).

## Lead integration in D3 after B1 agreement

Get or add the component on an active room object with one listener. At round start or after a physics switch, store `ulong session = view.BeginSession()` in **that session's** handler. On the main thread submit only confirmed game **results**. Exclude inputs, attempts, unconfirmed collisions and contacts inferred from snapshots.

```csharp
view.Submit(session, confirmedActionId, AudioCueKind.Action);
view.Submit(session, confirmedContactId, AudioCueKind.Contact, materialKey);
```

Submit independently. A miss produces no Contact. Action stays silent without separate confirmation. Give Action and Contact distinct stable IDs. Never allocate a new ID per delivery. A repeated ID stays silent even if its kind changes. Case-insensitive `wood` and `metal` select distinct variants. Empty or unknown material selects neutral contact. Only neutral contact may replace a missing specific clip. If both are missing, return Unavailable. This layer leaves B1 schema decisions and physics outcomes to their producers.

`SetPaused(true)` stops active one-shots. Count events during pause without queueing. `SetPaused(false)` replays nothing. A full pool returns Busy for a new unique ID without stealing a voice or replaying later. Save `view.Counts` before `BeginSession()` for reporting. On exit unsubscribe the source and call `EndSession()`. OnDisable also ends the session. A new round stops old voices and permits ID reuse. Late callbacks must retain their **old** token. Generation counters are component-local. Never rebind old callbacks to a new component.

`Received` splits into WrongSession, Duplicates, SessionFull and Unique. Unique splits into ActionIssued, ContactIssued, WhilePaused, Unsupported, NoVoice and Unavailable. GenericContacts separately counts neutral selections. After 131072 distinct IDs per session, reject new ones until reset without evicting or replaying old ones. Issued records a request to AudioSource.Play(). **Audibility still requires listening.**

## Candidate dependency checks

In provisional B1 `fb99902f` (#315), `ContactEvent` has `PartId` and optional `Point` but **lacks** eventId, material and a confirmed action event. Wait for B1 agreement before connecting the room. Assign a separate D2 generation per backend instance and epoch. For each `DemoSession.Contact(command)`, submit only its own successful `Reply` with `Event.HasValue` and a stable shared-stream ID. Never derive IDs from PartId, point or receipt time. Never mix command responses. Submit nothing without a shared ID. Add Action alongside Contact only with separate confirmation. Use neutral contact for unverified materials. Open a new generation only after successful Reset/Epoch++. Unsubscribe the old source before switching backends. `Tests~/B1` contains a compilable example using real types, excluded from Unity imports.

A1 [#329](https://github.com/rullina/kvartal01/pull/329) observed no grab after a miss. Its headless run establishes no audio reference. A3 [#327](https://github.com/rullina/kvartal01/pull/327) proposes a procedural substitute. No Phoria or SDK code or recordings are included. Neither PR is claimed accepted.

## Checks

- Logic and PCM — `dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoCompare/AudioView/Tests~/Logic/Logic.csproj`.
- B1 interface — `dotnet run --project unity/Kvartal01/Assets/Kvartal/DemoCompare/AudioView/Tests~/B1/B1.Check.csproj -p:B1Dir=/absolute/path/to/Contracts`. Use IDemoBackend.cs and DemoSession.cs from the pinned B1 revision. Never copy them into D2.
- Unity 6000.3.30f1 → Test Runner → PlayMode → `AudioViewPlayModeTests` checks the component, pool, round boundaries and counters. Hearing and hardware remain untested.
- Before integration, use a clean unsaved Windows Editor scene with one active camera and AudioListener. Add `DemoAudioListeningCheck` to an empty object and enter Play Mode with audio enabled. Listen for eight steps 1.4 s apart in order — action, metal, silence, neutral contact, silence, silence, silence, action after reset. Expect ActionIssued=1, ContactIssued=2, Duplicates=2, WhilePaused=1 in the first session. **Listen directly** alongside Console checks. The component is Editor/Development Build only. Never add it to standard scenes or D3. The test source neither simulates a backend nor replaces real room listening.
- After integrating approved B1 and D3, separately listen on Windows PC with sound enabled and an output device selected. In the shared room run one sequence per backend — action without contact, action with confirmed contact, duplicate ID delivery, unknown material, pause/resume and reset. Match audible cues to counters, distinguishing action from contact. Record build version, backend, profile/volume, device, what you heard and discrepancies. Audibility stays unverified without a separate run.
