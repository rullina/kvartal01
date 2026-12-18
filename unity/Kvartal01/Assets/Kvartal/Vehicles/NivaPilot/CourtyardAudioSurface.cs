using Kvartal.DemoAudio;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Collider))]
    public sealed class CourtyardAudioSurface : MonoBehaviour
    {
        public Footing footing = Footing.Hard;
    }
}
