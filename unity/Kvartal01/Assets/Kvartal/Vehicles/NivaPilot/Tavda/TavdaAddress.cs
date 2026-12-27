using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    // Attach source identity to each participating lot mesh, including its contact surface.
    [DisallowMultipleComponent]
    public sealed class TavdaAddress : MonoBehaviour
    {
        internal long Feature { get; set; }
    }
}
