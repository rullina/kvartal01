# Other physics symptoms

## Simulation and timing

When queries hit but motion stops, check `Time.timeScale`, intentional pause, the active physics scene, constraints and whether a step actually ran. In [SimulationMode.Script](https://docs.unity.com/en-us/engine/<VERSION>/script-reference/unityengine/simulationmode/script), check manual stepping. Do not reset the game clock or simulate the user’s scene to test a hunch.

## Settled body

Trace the actual call and vector. A nonzero [AddForce](https://docs.unity.com/en-us/engine/<VERSION>/script-reference/unityengine/rigidbody/addforce) normally wakes an active dynamic body. Check active state, `isKinematic`, constraints, elapsed steps, competing velocity writes and the body receiving the force. Inspect sleep before and after the call. Use `WakeUp` only for a demonstrated need. Do not disable sleeping globally.

## Stale pose or visible gap

Compare physics poses, collider geometry and interpolated visuals at the same step. For a query immediately after a Transform edit test [SyncTransforms](https://docs.unity.com/en-us/engine/<VERSION>/script-reference/unityengine/physics/synctransforms) after the batch of writes. For kinematic motion examine `MovePosition` and timing. If the contact offset explains the gap, keep it positive and check resting stability.

## Player only

Match scene, revision, input, layers, timestep and build settings. Compare Player logs with the Editor. Test stripping, build-only code, missing assets, mesh cooking or Read/Write requirements only where the difference points. Confirm the fix in the affected build.
