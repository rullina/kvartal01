using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Weapons;

namespace Kvartal.DemoPistol
{
    // One session per observer. This layer has no scene, model, input-device or sound dependencies.
    public sealed class D1Loop : IBulletSink
    {
        public const int TargetDamage = 25; // game points before any target-specific scaling
        public readonly BulletSimulator Simulation = new BulletSimulator();
        public PmWeapon Weapon { get; private set; }
        public bool Enabled { get; private set; }
        public bool Aiming { get; private set; }
        public int Shots { get; private set; }
        public event Action<string> Shot;
        public event Action Reload;
        readonly IWeaponUser user;
        readonly IRandom random;
        bool leftBlocked, rightBlocked, rBlocked;

        public D1Loop(IWeaponUser user, IRandom random)
        {
            this.user = user;
            this.random = random;
            Reset();
        }

        public void Reset()
        {
            Simulation.Clear();
            Weapon = new PmWeapon(user, this, random, new WeaponOptions {
                HasViewModel = true, ReloadClipSeconds = 1.4, ReloadFullClipSeconds = 1.6
            });
            Weapon.ShotSound += kind => { Shots++; Shot?.Invoke(kind); };
            Weapon.ReloadStarted += (_, __) => Reload?.Invoke();
            Enabled = Aiming = false;
            Shots = 0;
            leftBlocked = rightBlocked = rBlocked = false;
        }

        public void Frame(bool usable, bool left, bool right, bool r, bool leftEdge, bool rEdge,
                          bool originClear, double dt)
        {
            if (usable != Enabled)
            {
                Enabled = usable;
                if (usable) Weapon.OnDraw(); else Weapon.OnHolster();
                leftBlocked = left; rightBlocked = right; rBlocked = r;
            }
            if (!left) leftBlocked = false;
            if (!right) rightBlocked = false;
            if (!r) rBlocked = false;
            Aiming = usable && right && !rightBlocked;
            if (!usable) return;

            if (rEdge && !rBlocked) Weapon.Reload();
            // The empty trigger is inert on the range: only a fresh R can start a reload.
            if (leftEdge && !leftBlocked && originClear && Weapon.Ammo.Mag > 0) Weapon.Trigger();
            Weapon.Process(dt);
        }

        public void Step(double dt, IBulletWorld world)
        {
            if (Enabled) Weapon.PhysicsStep(dt);
            Simulation.Step(dt, world);
        }

        // D1 uses an abstract graphical token and game balance points, not weapon parameters.
        void IBulletSink.Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage,
                              string source, bool tracer) =>
            LaunchToken(velocity, TargetDamage, source);

        internal void QueueFixtureVisualToken() => LaunchToken(user.CamForward, 0, "rifle");

        void LaunchToken(Vec3 direction, int hitPoints, string source) =>
            Simulation.Fire(user.CamPosition, direction.Normalized() * 32f, 1.4, 0.1, hitPoints, source);
    }
}
