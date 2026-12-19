using UnityEngine;

namespace Kvartal.DemoYard
{
    // The parking slab is flat. Ignore pitch and suspension travel, follow the interpolated chassis.
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class YardContact : MonoBehaviour
    {
        public Transform vehicle;
        MeshRenderer patch;

        void Awake() => patch = GetComponent<MeshRenderer>();

        void LateUpdate()
        {
            if (!vehicle || !vehicle.gameObject.activeInHierarchy)
            {
                patch.enabled = false;
                return;
            }
            Transform yard = transform.parent;
            Vector3 p = yard.InverseTransformPoint(vehicle.position);
            patch.enabled = Mathf.Abs(p.y) < .25f && Mathf.Abs(p.x) < 8.2f && Mathf.Abs(p.z) < 12.2f;
            p.y = .009f; // Clear the 6 mm parking lines.
            Vector3 heading = yard.InverseTransformDirection(vehicle.forward);
            transform.SetLocalPositionAndRotation(p, Quaternion.Euler(0, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg, 0));
        }
    }
}
