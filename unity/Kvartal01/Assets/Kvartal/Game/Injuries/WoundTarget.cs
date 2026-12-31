using System;
using UnityEngine;

namespace Kvartal.Game.Injuries
{
    public enum WoundKind { Player, Adult, Animal }
    public enum WoundChange { Hit, Bleed, Clot, Death, Reset, Removed }

    /// <summary>One health owner per life. Only positive HP losses may start wounds.</summary>
    public sealed class WoundTarget : IDisposable
    {
        readonly WoundSystem owner;
        readonly Func<bool> alive;
        readonly Action<double> applyBleed;
        readonly Bleeding bleeding = new Bleeding();
        internal Action Detach;
        internal Action<float> SetBloodIntensity;
        internal Func<bool> CanBleed;
        bool applying, dead, removed;
        int generation;
        internal int Generation => generation;
        internal bool Neutral { get; set; }

        public Transform Root { get; }
        public WoundKind Kind { get; }
        public Vector3 Point { get; private set; }
        public string Zone { get; private set; }
        public double LastLoss { get; private set; }
        public int HitCount { get; private set; }
        public bool IsAlive => !removed && !dead && Root && alive();
        public bool IsBleeding => bleeding.Active && IsAlive;
        public float Severity01 => bleeding.Severity01;
        public float Stain01 => bleeding.Stain01;
        public double RemainingDamage => bleeding.RemainingDamage;
        public double SecondsLeft => bleeding.SecondsLeft;

        internal WoundTarget(WoundSystem owner, Transform root, WoundKind kind,
            Func<bool> alive, Action<double> applyBleed)
        {
            this.owner = owner;
            Root = root;
            Kind = kind;
            this.alive = alive ?? throw new ArgumentNullException(nameof(alive));
            this.applyBleed = applyBleed ?? throw new ArgumentNullException(nameof(applyBleed));
        }

        // Called after mitigation and HP clamping, including the last hit of a life.
        public void Hit(double lostHp, Vector3 worldPoint, string zone)
        {
            if (applying || dead || removed || !Root || !(lostHp > 0) || double.IsInfinity(lostHp)) return;
            Point = worldPoint;
            Zone = zone;
            LastLoss = lostHp;
            ++HitCount;
            bleeding.Hit(lostHp);
            if (!alive()) bleeding.Clot();
            owner.Notify(this, WoundChange.Hit);
            if (!IsAlive) Die();
        }

        internal void Die()
        {
            if (dead || removed) return;
            dead = true;
            bleeding.Clot();
            owner.Notify(this, WoundChange.Death);
        }

        internal void Tick(double seconds)
        {
            if (removed) return;
            if (!Root) { Dispose(); return; }
            if (dead || !bleeding.Active || !Root.gameObject.activeInHierarchy) return;
            if (!alive()) { Die(); return; }

            // Damage receivers can still be suspended during the first frame after resume.
            if (CanBleed != null && !CanBleed()) return;
            double loss = bleeding.Advance(seconds);
            if (loss <= 0) return;
            int life = generation;
            // Health owners can synchronously raise damage, death, reset or despawn callbacks.
            applying = true;
            try { applyBleed(loss); }
            finally { applying = false; }
            if (removed || life != generation || dead) return;
            owner.Notify(this, WoundChange.Bleed);
            if (!IsAlive) Die();
            else if (life == generation && !bleeding.Active) owner.Notify(this, WoundChange.Clot);
        }

        internal bool Treat()
        {
            if (!IsAlive || !bleeding.Clot()) return false;
            owner.Notify(this, WoundChange.Clot);
            return true;
        }

        public void Reset()
        {
            if (removed) return;
            ++generation;
            dead = false;
            Point = default;
            Zone = null;
            LastLoss = HitCount = 0;
            bleeding.Reset();
            owner.Notify(this, WoundChange.Reset);
        }

        public void Dispose()
        {
            if (removed) return;
            removed = true;
            bleeding.Reset();
            Detach?.Invoke();
            Detach = null;
            SetBloodIntensity = null;
            CanBleed = null;
            owner.Remove(this);
        }
    }
}
