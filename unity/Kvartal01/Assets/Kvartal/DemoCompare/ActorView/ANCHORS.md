# DemoCompare C2 · Local anchors for C3

Each `MannequinView` belongs to **one** actor instance in a session. It presents physics results without supplying them. C2 never connects itself to a scene or SDK. The integration layer applies a full snapshot before passing C3 a `Transform` for a confirmed result. The caller must match actor, session generation, backend and tick. A local numeric ID alone is ambiguous.

```csharp
// Inside a verified single-actor route, outside input handling.
if (view.ApplySnapshot(source, parts) &&
    view.TryAnchor(source, confirmedNativePartId, out var anchor))
{
    Vector3 localPoint = anchor.InverseTransformPoint(worldPoint);
    Vector3 localNormal = anchor.InverseTransformDirection(worldUnitNormal).normalized;
    // Pass anchor, localPoint and localNormal to C3. Never look up parts by mesh name.
}
```

* `PoseSource.Arsa/Open` and the real native ID resolve a live `UnityEngine.Transform`. IDs belong to separate namespaces. Never compare them across backends. C3 has no assembly dependency on C2. The coordinator can pass the Transform directly.
* Use meters in **Unity world space** (X right, Y up, Z forward for a neutral +Z view). Actor facing remains independent. Pass the converted **orientation**. Raw SDK quaternion components in other axes are invalid. The adapter converts SDK → Unity exactly once. Require unit scale on the anchor and every ancestor. Reject negative or nonuniform scale.
* Anchor at the **native part frame**. Never substitute a joint, character root or scaled mesh. For different SDK pivots or axes, `ShellLocalCenter/Rotation` map the native frame to the shell using measurements from an authorized starting stance. They leave the anchor fixed. Bind-frame formulas are `offset = inverse(nativeRot) * (shellCenter-nativeCenter)` and `qOffset = inverse(nativeRot) * shellRot`. This calibrates geometry only. It performs no IK, pose calculation or contact response. Mark incomplete adapters unsupported. Never invent bind frames.
* Send complete frames, never deltas. Require finite positions and rotations and unit quaternions. Empty frames remove all anchors. Unknown or duplicate IDs and corrupt data invalidate the whole frame and immediately disable stale anchors. Never substitute the nearest part or root. An Open extra ID gets an anchor **only when present in the snapshot**.
* Switching backends, destroying or disabling the view, losing a part or calling `ResetView()` deactivates and destroys the old node (at frame end in Play Mode). Never pool or rebind old Transforms. For a new actor or generation on the same backend, call `ResetView()` before the first frame. Never carry bare IDs across resets in asynchronous queues. On upstream failure call `ResetView()` instead of holding a resting frame.
* C3 parents the mark to the anchor and stores its local point and normal. The mark expires when `!anchor || !anchor.gameObject.activeInHierarchy`. Apply no effect on a miss, unsupported result, generation change or unknown ID. Static background surfaces are outside C2.
