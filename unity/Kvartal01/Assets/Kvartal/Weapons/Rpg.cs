using System;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons
{
    /// <summary>Rocket outcome for this frame.</summary>
    public enum RocketOutcome { Flying, Detonated }

    /// <summary>Rocket ray hit point and any object that could itself explode (vehicle).</summary>
    public readonly struct RocketHit
    {
        public readonly Vec3 Position;
        public readonly object Collider;
        public RocketHit(Vec3 position, object collider) { Position = position; Collider = collider; }
    }

    /// <summary>Raycast against bodies on all layers. Ignore areas as in Godot and exclude the player.</summary>
    public interface IRocketWorld
    {
        bool Raycast(Vec3 from, Vec3 to, out RocketHit hit);
    }

    /// <summary>RPG rocket (class Rocket in rpg.gd) travels at 70 m/s with downward acceleration 1.5 and up to 6 s lifetime.</summary>
    public sealed class Rocket
    {
        public const double Gravity = 1.5;
        public const double Life = 6.0;
        public const double Speed = 70.0;

        public Vec3 Position;
        public Vec3 Velocity;
        public double LifeLeft = Life;

        /// <summary>Blast point 0.3 m back along the trajectory, power 1 and hit object if any.</summary>
        public event Action<Vec3, double, object> Detonated;

        public Rocket(Vec3 position, Vec3 velocity) { Position = position; Velocity = velocity; }

        public RocketOutcome Step(double dt, IRocketWorld world)
        {
            LifeLeft -= dt;
            Velocity = new Vec3(Velocity.X, (float)(Velocity.Y - Gravity * dt), Velocity.Z);
            Vec3 a = Position;
            Vec3 b = a + Velocity * (float)dt;
            bool hit = world.Raycast(a, b, out RocketHit h);
            if (hit || LifeLeft <= 0.0)
            {
                Vec3 p = hit ? h.Position : b;
                Detonated?.Invoke(p - Velocity.Normalized() * 0.3f, 1.0, hit ? h.Collider : null);
                return RocketOutcome.Detonated;
            }
            Position = b;
            return RocketOutcome.Flying;
        }
    }

    /// <summary>RPG-7 (scripts/weapons/rpg.gd) fires one shot with a 1.1 s delay (2.6 s with grenade reload animation).</summary>
    public sealed class RpgWeapon : WeaponBase
    {
        public const double DelaySeconds = 1.1;
        public const double ViewModelDelaySeconds = 2.6;

        public double Cooldown { get; private set; }

        /// <summary>Launch origin and source (launched signal).</summary>
        public event Action<Vec3, string> Launched;
        /// <summary>Spawn a rocket with position and velocity. The adapter advances it via Rocket.Step.</summary>
        public event Action<Vec3, Vec3> RocketSpawned;
        /// <summary>Positional launch blast sound (Sfx.play_at) by name, position and dB.</summary>
        public event Action<string, Vec3, double> SfxAt;
        /// <summary>Delay in seconds before playing the next grenade loading clip.</summary>
        public event Action<double> ReloadClipDue;

        public RpgWeapon(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options = null)
            : base(player, bullets, random, options)
        {
            Id = "rpg";
        }

        public override void Trigger()
        {
            if (Cooldown > 0.0 || DrawT < 0.75) return;
            Cooldown = options.HasViewModel ? ViewModelDelaySeconds : DelaySeconds;
            Launched?.Invoke(player.CamPosition, Id);
            Vec3 aim = player.CamForward;
            Vec3 origin = player.CamPosition + aim * 0.8f;
            RocketSpawned?.Invoke(origin, aim * (float)Rocket.Speed);
            Kick = 1.5;
            RecoilView(0.04, 0.02);
            RaiseFlash();
            SfxAt?.Invoke("boom", origin, -14.0);
            if (options.HasViewModel) ReloadClipDue?.Invoke(0.6);
        }

        public override void PhysicsStep(double dt) => Cooldown = Math.Max(0.0, Cooldown - dt);
    }
}
