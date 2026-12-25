using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Window glass adapter (<see cref="IGlass"/>).
    /// On a collider, this component also tells <see cref="UnityYarikWorld.Blocked"/>
    /// to let the leader's ray pass through the glass.
    /// </summary>
    public sealed class UnityGlassAdapter : MonoBehaviour, IGlass
    {
        public event Action<Vector3> Shattered;

        public bool Broken { get; private set; }
        public Vector3 LastImpulseUnity { get; private set; }

        public void Shatter(Vec3 impulse)
        {
            if (Broken) return;
            Broken = true;
            LastImpulseUnity = YarikAxes.ToUnity(impulse);
            gameObject.SetActive(false);
            Shattered?.Invoke(LastImpulseUnity);
        }
    }
}
