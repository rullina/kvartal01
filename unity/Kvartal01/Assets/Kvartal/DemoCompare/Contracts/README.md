# DemoCompare B1: session contract 1.0

One `IDemoBackend` and `DemoSession` per side, on the simulation thread. This is a managed port, not a DLL ABI. It holds no physics, shared pose or effect logic.

## Rules

- **Schema.** Accepts 1.0. Another major, a negative or newer minor is rejected before native code. Removing or redefining a field needs a new major.
- **Init.** Fixed integer tick rate, seed, scenario, the engine's **own** physics profile and a **shared** presentation profile. Unknown names return Unsupported with a reason. Sides share game time, command and presentation, not native presets or part counts. Record both profiles, rate, seed and SDK revision before each run. Never silently accept a setting the adapter cannot apply.
- **Ticks and units.** Tick 0 is the initialized state. `Step(n)` advances n−1 to n by 1/TickHz s. Metres, m/s², seconds. Unity world frame: +X right, +Y up, +Z forward. Orientation is a unit XYZW quaternion, or null if the SDK reports none. Each adapter documents its basis conversion.
- **Contact.** Immutable world segment From→To and positive game Strength along it (not an equal N·s impulse across SDKs). The nearest valid native part within the segment is hit. Document the Strength calibration. If semantics cannot be guaranteed, return Unsupported **before** any force. Never apply force to test for a hit and then report Miss.
- **Ordering.** Commands carry the current Epoch and Tick and a strictly increasing Sequence. Repeats never reach the backend. An accepted contact needs exactly one native event. PartId is backend-specific; never compare numbers across engines. Point is null if the SDK returns only a part.
- **Presentation.** The port creates no sound, effects, contact points or poses. Present from `Reply.Event` once. Draw a new frame only after a successful Snapshot (non-empty, unique part IDs).
- **Reset.** Only after at least one accepted step or contact. Same backend, settings and seed; Epoch+1, Tick 0, sequence restarts.
- **Failure.** Missing feature: Unsupported. Missing or incompatible DLL: Unavailable. No hit: Miss. Bad order or data: Invalid. Execution error, or any error after possible mutation: Failed. All need a reason. Miss, Unsupported and Invalid leave the simulation unchanged. After Failed, Unavailable or an exception, Dispose once and create a new session. Never substitute another engine or a recorded pose.

## Use

```csharp
var s = new DemoSession(adapter); // one IDemoBackend instance per session
try {
    var init = s.Init(config);
    if (!init.Ok) { Report(init); return; }
    Reply contact = s.Contact(new ContactCommand(s.Epoch, s.Tick, 1,
        new Vec3(0, 1, -2), new Vec3(0, 1, 2), 1f));
    if (contact.Event.HasValue) Present(config.PresentationProfile, contact.Event.Value);
    if (!contact.Ok) Report(contact);
    var step = s.Step(1);
    if (!step.Ok) { Report(step); return; }
    var read = s.Snapshot(out var native);
    if (read.Ok) Draw(native); else Report(read);
} finally { var release = s.Dispose(); if (!release.Ok) Report(release); }
```

`Report`, `Present` and `Draw` belong to the caller.

## Checks

- Unity: Test Runner → EditMode → `Kvartal.DemoCompare.Contracts.Tests.SessionTests`.
- Without the editor, from this folder: `dotnet run --project Check~/Contracts.Check.csproj -- --noresult` (10 checks with test doubles). They do not replace a real plugin test.

`IRoomBackend.cs` adds what the room needs on top of this contract.
