# DemoCompare C2 · Local anchor contract for C3

Create one `MannequinView` per actor instance and session. C2 renders snapshots. It neither controls physics nor connects to a scene or SDK automatically. Apply the complete snapshot before passing an anchor to C3. The caller must match the confirmed result to the actor, session generation, backend and tick. A local numeric ID alone is ambiguous.

```csharp
// Run only after validating the event for this actor.
if (view.ApplySnapshot(source, parts) &&
    view.TryAnchor(source, confirmedNativePartId, out var anchor))
{
    Vector3 localPoint = anchor.InverseTransformPoint(worldPoint);
    Vector3 localNormal = anchor.InverseTransformDirection(worldUnitNormal).normalized;
    // Pass anchor, localPoint and localNormal to C3. Never resolve body parts by mesh name.
}
```

* Resolve `PoseSource.Arsa/Open` and a native ID to a live `UnityEngine.Transform`. Keep the two ID namespaces separate. Pass the transform directly so C3 needs no reference to C2.
* Use Unity world coordinates in meters. X points right, Y up and Z forward for a neutral +Z view. Actors can face any direction. Convert SDK orientations to Unity axes once in the adapter. Keep unit scale throughout the anchor hierarchy. Reject negative and nonuniform scales.
* Bind the anchor to the native part frame. Keep it independent of joints, the actor root and scaled meshes. Measure `ShellLocalCenter/Rotation` from an authorized bind pose to correct pivot and axis differences without moving the anchor. Use `offset = inverse(nativeRot) * (shellCenter-nativeCenter)` and `qOffset = inverse(nativeRot) * shellRot`. These offsets calibrate geometry only. Mark uncalibrated adapters unsupported.
* Submit complete snapshots with finite positions and unit quaternions. Empty snapshots remove all anchors. Reject the entire frame and immediately deactivate old anchors on corrupt data, unknown IDs or duplicate IDs. Never substitute a nearby part or the root. Only create extra Open anchors present in the snapshot.
* Switching backend, disabling or destroying the view, losing a part or calling `ResetView()` deactivates the old node and destroys it at the end of the Play Mode frame. Never pool or rebind old transforms. Call `ResetView()` before the first frame of a new actor or generation and on upstream errors. Never keep stale poses or queue bare IDs across resets.
* C3 parents the mark to the anchor and retains its local point and normal. Invalidate it on `!anchor || !anchor.gameObject.activeInHierarchy`. Ignore misses, unsupported results, stale generations and unknown IDs. Static background surfaces lie outside C2.
