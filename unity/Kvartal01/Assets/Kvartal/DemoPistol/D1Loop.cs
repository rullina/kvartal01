using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Weapons;

namespace Kvartal.DemoPistol
{
    public enum WeaponSlot { M1911, AKX200, Knife }

    public interface IWeaponRig
    {
        WeaponOptions Timings(WeaponSlot slot);
        void Select(WeaponSlot slot);
        void Fire();
        void Reload(bool empty);
        float Swing();
        void Show(bool visible);
        void SetBaseFieldOfView(float verticalDegrees);
    }

    // One session per observer. This layer has no scene, model, input-device or sound dependencies.
    public sealed partial class D1Loop : IBulletSink
    {
        public const int TargetDamage = 25; // game points before any target-specific scaling
        public readonly BulletSimulator Simulation = new BulletSimulator();
        public PmWeapon Weapon { get; private set; }
        public WeaponSlot Selected { get; private set; }
        public MagazineWeapon Gun => Selected == WeaponSlot.M1911 ? Weapon :
            Selected == WeaponSlot.AKX200 ? rifle : null;
        public bool Held { get; private set; }
        public bool Enabled { get; private set; }
        public bool Aiming { get; private set; }
        public int Shots { get; private set; }
        public event Action<string> Shot;
        public event Action Reload;
        readonly IWeaponUser user;
        readonly IRandom random;
        readonly IWeaponRig rig;
        AkWeapon rifle;
        const float Reach = 1.5f;
        double swingLeft, strikeIn;
        bool leftBlocked, rightBlocked, rBlocked;

        public D1Loop(IWeaponUser user, IRandom random, IWeaponRig rig = null)
        {
            this.rig = rig;
            this.user = user;
            this.random = random;
            Reset();
        }

        public void Reset()
        {
            Simulation.Clear();
            Selected = WeaponSlot.M1911;
            swingLeft = 0;
            strikeIn = -1;
            Weapon = new PmWeapon(user, this, random, rig?.Timings(Selected) ?? new WeaponOptions {
                HasViewModel = true, ReloadClipSeconds = 1.4, ReloadFullClipSeconds = 1.6
            });
            Wire(Weapon);
            if (rig != null)
            {
                rifle = new AkWeapon(user, this, random, rig.Timings(WeaponSlot.AKX200));
                Wire(rifle);
                rig.Select(Selected);
                rig.Show(false);
            }
            Enabled = Aiming = Held = false;
            Shots = 0;
            leftBlocked = rightBlocked = rBlocked = false;
        }

        void Wire(MagazineWeapon gun)
        {
            gun.ShotSound += kind => { Shots++; rig?.Fire(); Shot?.Invoke(kind); };
            gun.ReloadStarted += (empty, _) => { rig?.Reload(empty); Reload?.Invoke(); };
        }

        public void Frame(bool usable, bool left, bool right, bool r, bool leftEdge, bool rEdge,
                          bool originClear, double dt, WeaponSlot? slot = null)
        {
            bool change = usable && rig != null && slot.HasValue && slot.Value != Selected;
            if (usable != Enabled || change)
            {
                Gun?.OnHolster();
                swingLeft = 0;
                strikeIn = -1;
                if (change)
                {
                    Selected = slot.Value;
                    rig.Select(Selected);
                }
                if (Enabled != usable) rig?.Show(usable);
                Enabled = usable;
                if (usable) Gun?.OnDraw();
                leftBlocked = left; rightBlocked = right; rBlocked = r;
            }
            if (!left) leftBlocked = false;
            if (!right) rightBlocked = false;
            if (!r) rBlocked = false;
            Held = usable && left && !leftBlocked;
            Aiming = usable && Gun != null && right && !rightBlocked;
            if (!usable) return;

            if (Selected == WeaponSlot.Knife)
            {
                if (leftEdge && !leftBlocked && !change && originClear && swingLeft <= 0)
                {
                    swingLeft = rig.Swing();
                    strikeIn = .35 * swingLeft;
                }
                return;
            }

            var gun = Gun;
            if (rEdge && !rBlocked) gun.Reload();
            // Only a fresh R reloads. An empty trigger is inert.
            if (originClear && gun.Ammo.Mag > 0)
            {
                if (leftEdge && !leftBlocked) gun.Trigger();
                else if (Held && gun == rifle) gun.Hold();
            }
            gun.Process(dt);
        }

        public void Step(double dt, IBulletWorld world)
        {
            if (Enabled) Gun?.PhysicsStep(dt);
            if (swingLeft > 0)
            {
                swingLeft -= dt;
                if (strikeIn >= 0 && (strikeIn -= dt) <= 0)
                {
                    strikeIn = -1;
                    var from = user.CamPosition;
                    var direction = user.CamForward;
                    if (world.Raycast(from, from + direction * Reach, true, out var hit))
                        Simulation.Impact(hit, direction, TargetDamage, "knife");
                }
            }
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
