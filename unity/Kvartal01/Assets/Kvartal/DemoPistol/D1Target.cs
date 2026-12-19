using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.DemoPistol
{
    // Intended only for an inert range target; tracks abstract health points for the bench.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(D1Impact))]
    public sealed class D1Target : MonoBehaviour, IBulletTarget
    {
        public const int MaxHealth = 100;
        public int Health { get; private set; } = MaxHealth;
        public int Hits { get; private set; }

        public bool BulletHit(BulletHitInfo info)
        {
            if (info == null || !isActiveAndEnabled) return false;
            Hits++;
            var damage = info.Damage;
            if (damage > 0 && !double.IsInfinity(damage))
                Health -= (int)Math.Ceiling(Math.Min(Health, damage));
            GetComponent<D1Impact>().Show(info, SurfaceKinds.ForImpact(info.Collider));
            return true;
        }

        public void ClearMarks()
        {
            Hits = 0;
            Health = MaxHealth;
            GetComponent<D1Impact>().ClearMarks();
        }
    }
}
