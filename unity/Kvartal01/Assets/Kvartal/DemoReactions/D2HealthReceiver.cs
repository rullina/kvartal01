using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    // Optional adapter for a player collider without an existing IBulletTarget.
    // The integrator owns this same PlayerHealth, its stance, position and revive.
    [DisallowMultipleComponent]
    public sealed class D2HealthReceiver : MonoBehaviour, IBulletTarget
    {
        public PlayerHealth Health { get; set; }
        public bool BulletHit(BulletHitInfo info) => Health != null && info != null &&
            enabled && gameObject.activeInHierarchy && Health.BulletHit(info);
    }
}
