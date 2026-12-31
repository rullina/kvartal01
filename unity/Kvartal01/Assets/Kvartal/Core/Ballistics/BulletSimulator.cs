using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>
    /// Projectile simulation from scripts/ballistics.gd. Each physics frame, update velocity with gravity and drag
    /// and raycast from the old position to the new one. Call BulletHit on the target. For unhandled hits,
    /// request a hole, sparks and surface audio via SurfaceImpact. Fx and Sound handle the effects.
    /// Use Godot coordinates (right-handed, -Z forward). The Unity adapter converts at the boundary.
    /// </summary>
    public sealed class BulletSimulator
    {
        /// <summary>Maximum bullet lifetime is 4 s.</summary>
        public const double MaxAge = 4.0;
        /// <summary>Remove bullets below this height.</summary>
        public const float MinY = -50f;
        /// <summary>A bullet passing within 3 m of the head (1.6 m above the feet) whistles.</summary>
        public const float WhizDistance = 3.0f;
        public const float PlayerHeadHeight = 1.6f;
        /// <summary>Bullets from these sources neither hit the player nor whistle.</summary>
        public static readonly string[] PlayerSources = { "rifle", "mg", "yarik" };

        readonly List<Bullet> shots = new List<Bullet>();

        public IReadOnlyList<Bullet> Shots => shots;
        // Stable across Clear. Direct contact impacts have no projectile.
        public long FiredCount { get; private set; }
        public event Action<long, BulletHitInfo> ProjectileHit;

        /// <summary>Shot origin and source (discharged signal).</summary>
        public event Action<Vec3, string> Discharged;
        /// <summary>Processed hit for HUD and hit marker sound (hit_landed signal).</summary>
        public event Action<BulletHitInfo> HitLanded;
        /// <summary>Unhandled hit. Add a hole, sparks and dust, then play the sound for surface.</summary>
        public event Action<BulletHitInfo, string> SurfaceImpact;
        /// <summary>Closest point of a near miss by the player's head.</summary>
        public event Action<Vec3> Whiz;

        public void Clear() => shots.Clear();

        public Bullet Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer = false)
        {
            var b = new Bullet
            {
                Sequence = ++FiredCount, Pos = origin, Vel = velocity, Gravity = gravity, Drag = drag, Damage = damage, Source = source,
                Tracer = tracer, FromPlayer = Array.IndexOf(PlayerSources, source) >= 0,
            };
            shots.Add(b);
            Discharged?.Invoke(origin, source);
            return b;
        }

        /// <summary>One physics frame. Iterate bullets in reverse to preserve the original event order.</summary>
        public void Step(double dt, IBulletWorld world)
        {
            bool hasPlayer = world.TryGetPlayerPosition(out Vec3 playerPos);
            float fdt = (float)dt;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Bullet s = shots[i];
                s.Age += dt;
                // Match GDScript cast order for double scalars and float32 Vector3 components.
                s.Vel = new Vec3(s.Vel.X, (float)(s.Vel.Y - s.Gravity * dt), s.Vel.Z);
                s.Vel = s.Vel * (float)(1.0 - s.Drag * dt);
                Vec3 next = s.Pos + s.Vel * fdt;
                RayHit r;
                bool hit = s.Shooter != null && world is IActorBulletWorld actors
                    ? actors.RaycastExcept(s.Shooter, s.Pos, next, s.FromPlayer, out r)
                    : world.Raycast(s.Pos, next, s.FromPlayer, out r);
                if (!s.FromPlayer && !s.Whizzed && hasPlayer) CheckWhiz(s, next, playerPos);
                if (hit)
                {
                    var info = ResolveImpact(r, s.Vel, s.Damage, s.Source);
                    ProjectileHit?.Invoke(s.Sequence, info);
                    shots.RemoveAt(i);
                    continue;
                }
                s.Pos = next;
                if (s.Age > MaxAge || s.Pos.Y < MinY) shots.RemoveAt(i);
            }
        }

        void CheckWhiz(Bullet s, Vec3 next, Vec3 playerPos)
        {
            Vec3 head = playerPos + new Vec3(0f, PlayerHeadHeight, 0f);
            Vec3 seg = next - s.Pos;
            // Compute t as a double like all GDScript scalars.
            double t = Math.Clamp((double)(head - s.Pos).Dot(seg) / Math.Max((double)seg.LengthSquared, 1e-6), 0.0, 1.0);
            Vec3 p = s.Pos + seg * (float)t;
            if (p.DistanceTo(head) < WhizDistance && t < 1.0)
            {
                s.Whizzed = true;
                Whiz?.Invoke(p);
            }
        }

        // Contact weapons share target dispatch and feedback without firing a projectile.
        public void Impact(RayHit r, Vec3 velocity, double damage, string source) =>
            ResolveImpact(r, velocity, damage, source);

        BulletHitInfo ResolveImpact(RayHit r, Vec3 velocity, double damage, string source)
        {
            var info = new BulletHitInfo
            {
                Position = r.Position, Normal = r.Normal, Velocity = velocity, Damage = damage,
                Source = source, Collider = r.Collider, ShapeIndex = r.ShapeIndex,
            };
            bool handled = r.Collider?.Target != null && r.Collider.Target.BulletHit(info);
            if (!handled) SurfaceImpact?.Invoke(info, SurfaceOf(r.Collider));
            HitLanded?.Invoke(info);
            return info;
        }

        /// <summary>Choose audio by surface metadata, falling back to metal for vehicles or stone otherwise.</summary>
        public static string SurfaceOf(IBulletCollider c)
        {
            return SurfaceKinds.ForImpact(c);
        }
    }
}
