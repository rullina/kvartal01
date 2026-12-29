# Raycast misses

Check the exact [Physics.Raycast](https://docs.unity.com/en-us/engine/<VERSION>/script-reference/unityengine/physics/raycast) overload, physics scene, world origin, direction, distance, nearest obstruction and target state. Test from outside the collider. Check enabled, `activeInHierarchy`, mesh cooking, face orientation and [transform synchronization](other-symptoms.md#stale-pose-or-visible-gap).

Compare the target layer to the effective mask, including default exclusions. A layer index is not a mask. Check `QueryTriggerInteraction` and `Physics.queriesHitTriggers`. If this query must include triggers, test `QueryTriggerInteraction.Collide` locally. Avoid global changes to trigger or backface behavior. For Canvas graphics inspect `GraphicRaycaster` instead.
