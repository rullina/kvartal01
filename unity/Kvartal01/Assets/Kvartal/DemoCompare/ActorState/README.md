# D1 · Test dummy state

D1 tracks only the appearance and state of one fictional dummy in one DemoCompare session.
The assembly excludes third-party materials, colliders, detachment calculations and automatic startup.
D3 supplies materials and geometry for both visual variants from original or verified sources.

## Host integration

1. Attach `ActorIntegrityView` to the dummy root. Call `BindVisual(partId, intact, variant)` per replaceable panel. Give each panel two dedicated child Renderers, original enabled and variant disabled.
2. Pass the explicitly selected profile to `ConfigureOptions(visualVariant, nativeDetachment)`. Both options default to off. Profile changes affect future events. Confirmed marks persist until reset.
3. Call `Apply(eventId, partId, accepted, requested, sdkSupportsDetachment, sdkConfirmedDetachment)` **after** the active backend returns a result. Input, movement and Unity collisions alone never qualify. Never create an eventId for a rejection. For unsupported requests pass `accepted: false, backendReportedUnsupported: true` using the final optional parameter. IDs are nonempty, case-sensitive and unnormalized. Each eventId describes at most one outcome.
4. `VisualOnly` changes only the two bound Renderers. `NativeDetachment` records **both** SDK support and confirmation for that specific event and part. Support without confirmation returns `NotConfirmed`. Missing support returns `Unsupported`. Neither triggers visual fallback.
5. The host may display `Apply` / `LastResult` in the UI and read the first visual and native event IDs via `GetPartState(partId)`. The component logs `Unsupported`, `NotConfirmed` and `UnavailableVisual` to Unity.
6. On reset or switch, stop **old** session events before calling `ResetState()`. It restores the original visuals and clears IDs without enabling disabled options. New sessions may reuse IDs. Never deliver late events from a previous session to the new dummy. Normal movement requires no D1 calls.

This game-layer entry leaves `IDemoBackend` intact. Verify real B1/B2/B3 mapping and D3 room startup separately when dependencies arrive. Native ARSA/Open detachment support remains unconfirmed. D1 creates no fallback pose, impulse or material copies.

## Checks

From this directory run `dotnet run --project Tests~/StateChecks.csproj` (SDK 8).
In Unity Test Runner → EditMode select `Kvartal.DemoCompare.ActorState.Tests.ActorIntegrityViewTests`.
Checks cover disabled presets, rejection, duplicate IDs, native versus visual outcomes, movement with an active variant and reset. Native Win64 still requires a separate run.

`dotnet build Tests~/UnityApiCheck.csproj` checks both runtime classes against UnityEngine.Modules 2021.3.33 using the repository's existing approach. It does not launch Editor 6000.3.30f1.
[A1](https://github.com/rullina/kvartal01/blob/b427fa8d01035410dfda509486aef6d1f7887dbf/docs/unity/demo-compare/phoria/README.md) observed a miss and a sustained grab during rotation. Native detachment was untested.
Per [A3](https://github.com/rullina/kvartal01/blob/778e6d53718f927c895c985768f7b95fc8572c4c/credits/demo-compare/README.md), no external demo models, shaders, textures or clips are used.

### Offline B1 check

B1 1.0 candidate (`fb99902f`) remains provisional. `Reply.Event` carries only native PartId and an optional point. A successful contact **cannot establish detachment**. NativeDetachment stays unsupported without separate B2/B3 evidence. For VisualOnly, take the shared E1 eventId after an accepted contact. Neither position nor part number can replace it. Deliver only to the dummy's own live session. Assign no ID on a miss. The runtime assembly excludes the provisional B1 reference.

`dotnet run --project Tests~/B1ContactChecks.csproj -p:ContractsSource=/path/to/Contracts` compiles actual B1 files from that checkout and exercises D1 via DemoSession with a test backend. Omit the parameter if B1 sits beside ActorState. This checks compatibility only. Real adapters remain separate.
