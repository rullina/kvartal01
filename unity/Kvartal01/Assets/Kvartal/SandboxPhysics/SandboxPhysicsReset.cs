using UnityEngine;

namespace Kvartal.SandboxPhysics
{
    public sealed class SandboxPhysicsReset : MonoBehaviour
    {
        // The shared sandbox owns reset timing. No input binding or global scene reload.
        public void ResetAll() => ResetUnder(transform);

        public static void ResetUnder(Transform scope)
        {
            foreach (var window in scope.GetComponentsInChildren<SandboxWindow>(true))
                window.ResetState();
            foreach (var prop in scope.GetComponentsInChildren<SandboxPhysicsProp>(true))
                prop.ResetState();
            Physics.SyncTransforms();
        }
    }
}
