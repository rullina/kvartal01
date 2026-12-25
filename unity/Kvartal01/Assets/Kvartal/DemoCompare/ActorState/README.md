# D1 · Dummy state

D1 tracks appearance and event history for one fictional dummy per DemoCompare session. D3 supplies both visual variants using original or verified assets. This assembly includes no third-party assets, colliders, detachment solver or automatic startup.

## Host integration

1. Attach `ActorIntegrityView` to the dummy root. Call `BindVisual(partId, intact, variant)` for each replaceable panel. Use two dedicated child renderers per panel. Enable the intact renderer and disable its alternative.
2. Call `ConfigureOptions(visualVariant, nativeDetachment)` explicitly. Both options default to off. Changes affect future events. Confirmed marks persist until reset.
3. Call `Apply(eventId, partId, accepted, requested, sdkSupportsDetachment, sdkConfirmedDetachment)` only after the active backend returns a result. Input, motion and Unity collisions alone do not qualify. Assign no ID on rejection. For unsupported requests pass `accepted: false, backendReportedUnsupported: true`. Use nonempty, case-sensitive IDs without normalization. One ID describes at most one outcome.
4. `VisualOnly` switches the two renderers. `NativeDetachment` records SDK support and explicit confirmation for this event and part. Missing confirmation returns `NotConfirmed`. Missing support returns `Unsupported`. Neither result automatically selects the visual variant.
5. Display `Apply` or `LastResult` and read the first visual and native event IDs via `GetPartState(partId)`. Unity logs `Unsupported`, `NotConfirmed` and `UnavailableVisual`.
6. Before reset or switching, disconnect the old session's events. Call `ResetState()` to restore visuals and clear IDs. Disabled options remain disabled. A new session may reuse IDs. Never deliver late events from a previous session. Ordinary motion requires no D1 calls.

D1 consumes gameplay results through the host. Keep `IDemoBackend` separate. Verify B1/B2/B3 mapping and D3 room integration with their actual dependencies. D1 assumes no native ARSA or Open detachment support and creates no substitute pose, impulse or material copy.

## Verification

Run `dotnet run --project Tests~/StateChecks.csproj` here with SDK 8. In Unity Test Runner, select EditMode → `Kvartal.DemoCompare.ActorState.Tests.ActorIntegrityViewTests`. Tests cover disabled options, rejection, repeated IDs, distinct visual and native outcomes, motion with an active variant and reset. Run native Win64 separately.

`dotnet build Tests~/UnityApiCheck.csproj` checks both runtime classes against UnityEngine.Modules 2021.3.33. Run Editor 6000.3.30f1 separately. [A1](https://github.com/rullina/kvartal01/blob/b427fa8d01035410dfda509486aef6d1f7887dbf/docs/unity/demo-compare/phoria/README.md) observed a miss and a held grab during rotation. It did not establish native detachment. Per the [A3 register](https://github.com/rullina/kvartal01/blob/778e6d53718f927c895c985768f7b95fc8572c4c/credits/demo-compare/README.md), D1 uses no external demo models, shaders, textures or clips.

### Offline B1 check

B1 candidate 1.0 (`fb99902f`) was provisional. `Reply.Event` carries a native PartId and optional point. A contact alone cannot confirm detachment. Keep `NativeDetachment` unsupported without separate B2/B3 evidence. For `VisualOnly`, use the E1 eventId after accepted contact. Neither position nor part number uniquely identifies the event. Deliver events only to the live session for that dummy. Assign no ID on a miss. The runtime assembly avoids a dependency on provisional B1.

Run `dotnet run --project Tests~/B1ContactChecks.csproj -p:ContractsSource=/path/to/Contracts`. Omit the property when B1 sits beside ActorState. The test compiles B1 sources from that checkout and exercises D1 via DemoSession with a test backend. Validate real adapters separately.
