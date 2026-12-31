using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoReactions;
using UnityEngine;

namespace Kvartal.Game.Injuries
{
    /// <summary>Scene-owned. Advance once per active frame with scaled gameplay time.</summary>
    public sealed class WoundSystem : IDisposable
    {
        readonly List<WoundTarget> targets = new List<WoundTarget>();
        readonly List<WoundTarget> frame = new List<WoundTarget>();
        bool ticking, disposed;

        public WoundTarget Player { get; }
        public event Action<WoundTarget, WoundChange> Changed;

        // Keep the original contact effects in sync with the game's stain setting.
        float legacyBloodIntensity = 1f;
        public float LegacyBloodIntensity
        {
            get => legacyBloodIntensity;
            set
            {
                if (!(value >= 0f && value <= 1f) || value == legacyBloodIntensity) return;
                legacyBloodIntensity = value;
                foreach (var target in targets)
                    target.SetBloodIntensity?.Invoke(value);
            }
        }

        public bool LegacyBloodVisible
        {
            get => legacyBloodIntensity > 0f;
            set => LegacyBloodIntensity = value ? 1f : 0f;
        }

        public WoundSystem(PlayerHealth health, Transform feet)
        {
            if (health == null) throw new ArgumentNullException(nameof(health));
            Player = Add(feet, WoundKind.Player, () => !health.IsDowned && health.Hp > 0,
                loss => health.Damage(loss, Vec3.PositiveInfinity));

            Player.CanBleed = () => !health.Invulnerable;
            void Damaged(double loss) => Player.Hit(loss, feet.position + Vector3.up, null);
            health.Damaged += Damaged;
            health.Downed += Player.Die;
            health.Revived += Player.Reset;
            Player.Detach = () =>
            {
                health.Damaged -= Damaged;
                health.Downed -= Player.Die;
                health.Revived -= Player.Reset;
            };
        }

        public void BindAdults(Transform yard)
        {
            if (!yard) throw new ArgumentNullException(nameof(yard));
            // Both the inactive squad and school adults have this rig. The companion does not.
            foreach (var actor in yard.GetComponentsInChildren<SwatActor>(true))
                BindAdult(actor);
        }

        public void BindAdult(SwatActor actor, bool neutral = false)
        {
            if (!actor) throw new ArgumentNullException(nameof(actor));
            if (actor.Kind == "yarik" || Find(actor.transform) != null) return;
            var target = Add(actor.transform, WoundKind.Adult, () => actor && actor.IsAlive,
                loss => actor.TakeDamage(new DamageInfo(loss, source: "bleeding")));
            target.Neutral = neutral;
            target.SetBloodIntensity = intensity =>
            {
                if (actor) actor.Body.BloodIntensity = neutral ? 0 : intensity;
            };
            target.SetBloodIntensity(legacyBloodIntensity);
            actor.Wounded += target.Hit;
            actor.WoundsReset += target.Reset;
            target.Detach = () =>
            {
                actor.Wounded -= target.Hit;
                actor.WoundsReset -= target.Reset;
            };
        }

        public WoundTarget RegisterAnimal(Transform root, Func<bool> alive, Action<double> applyBleed,
            Func<bool> canBleed = null)
        {
            if (Find(root) != null) throw new InvalidOperationException("Health owner already registered.");
            var target = Add(root, WoundKind.Animal, alive, applyBleed);
            target.CanBleed = canBleed;
            return target;
        }

        internal WoundTarget Carrier(Transform hit)
        {
            foreach (var target in targets)
                if (target != Player && target.Root && hit.IsChildOf(target.Root)) return target;
            return null;
        }

        WoundTarget Find(Transform root)
        {
            foreach (var target in targets)
                if (target.Root == root) return target;
            return null;
        }

        WoundTarget Add(Transform root, WoundKind kind, Func<bool> alive, Action<double> applyBleed)
        {
            if (disposed) throw new ObjectDisposedException(nameof(WoundSystem));
            if (!root) throw new ArgumentNullException(nameof(root));
            var target = new WoundTarget(this, root, kind, alive, applyBleed);
            targets.Add(target);
            return target;
        }

        public bool TreatPlayer() => Player.Treat();

        public void Tick(double seconds)
        {
            if (disposed || ticking || !(seconds > 0) || double.IsInfinity(seconds) || !Player.IsAlive) return;
            ticking = true;
            try
            {
                // Damage callbacks may reset, despawn or register actors during this frame.
                frame.AddRange(targets);
                for (int i = 0; i < frame.Count && Player.IsAlive; ++i)
                    frame[i].Tick(seconds);
            }
            finally
            {
                frame.Clear();
                ticking = false;
            }
        }

        public void ResetAll()
        {
            frame.Clear();
            foreach (var target in targets.ToArray()) target.Reset();
        }

        internal void Notify(WoundTarget target, WoundChange change) => Changed?.Invoke(target, change);

        internal void Remove(WoundTarget target)
        {
            targets.Remove(target);
            Notify(target, WoundChange.Removed);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            frame.Clear();
            foreach (var target in targets.ToArray()) target.Dispose();
            Changed = null;
        }
    }
}
