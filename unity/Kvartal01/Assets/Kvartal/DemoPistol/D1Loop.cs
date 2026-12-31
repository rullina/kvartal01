using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Weapons;

namespace Kvartal.DemoPistol
{
    public enum WeaponSlot { M1911, AKX200, Knife, Bow, Crossbow }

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

    public interface IArcheryRig : IWeaponRig
    {
        void PresentArchery(bool aiming, float draw01, bool loaded, float reload01, bool fired);
        void Dispose();
    }

    // One session per observer. This layer has no scene, model, input-device or sound dependencies.
    public sealed class D1Loop : IBulletSink
    {
        public const int TargetDamage = 25; // game points before any target-specific scaling
        public readonly BulletSimulator Simulation = new BulletSimulator();
        public PmWeapon Weapon { get; private set; }
        public WeaponSlot Selected { get; private set; }
        public MagazineWeapon Gun => Selected == WeaponSlot.M1911 ? Weapon :
            Selected == WeaponSlot.AKX200 ? rifle : null;
        public int Magazine => Selected == WeaponSlot.Bow ? arrows :
            Selected == WeaponSlot.Crossbow ? (seated ? 1 : 0) : Gun?.Ammo.Mag ?? 0;
        public int Reserve => Selected == WeaponSlot.Crossbow ? bolts : Gun?.Ammo.Reserve ?? 0;
        public bool IsReloading => loadTime >= 0 || Gun?.Ammo.Reloading == true;
        public float Draw01 => drawTime < 0 ? 0 : (float)(drawTime / FullDraw);
        public float Reload01 => loadTime >= 0 ? (float)(loadTime / LoadSeconds) :
            Gun?.Ammo.Reloading == true ? (float)(Gun.Ammo.T / Gun.Ammo.Length) : -1f;
        // (bolt, draw01) returns true once the projectile is in flight.
        public Func<bool, float, bool> LaunchArrow { get; set; }
        public bool Held { get; private set; }
        public bool Enabled { get; private set; }
        public bool Aiming { get; private set; }
        public int Shots { get; private set; }
        public event Action<string> Shot;
        public event Action Reload;
        readonly IWeaponUser user;
        readonly IRandom random;
        readonly IWeaponRig rig;
        readonly IArcheryRig archery;
        AkWeapon rifle;
        const int ArrowCapacity = 12, BoltCapacity = 8;
        const double FullDraw = .8, MinimumDraw = .15, LoadSeconds = 1.5;
        const double TimeEpsilon = 1e-7; // Float frame deltas can leave a fraction of a microsecond.
        int arrows, bolts;
        bool seated;
        double drawTime, loadTime, bowDelay, crossbowDelay;
        const float Reach = 1.5f;
        double swingLeft, strikeIn;
        bool leftBlocked, rightBlocked, rBlocked, rearmInput;

        public D1Loop(IWeaponUser user, IRandom random, IWeaponRig rig = null)
        {
            this.rig = rig;
            archery = rig as IArcheryRig;
            this.user = user;
            this.random = random;
            Reset();
        }

        public void Reset()
        {
            Simulation.Clear();
            Selected = WeaponSlot.M1911;
            arrows = ArrowCapacity;
            bolts = BoltCapacity;
            seated = false;
            drawTime = loadTime = -1;
            bowDelay = crossbowDelay = 0;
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
            leftBlocked = rightBlocked = rBlocked = rearmInput = false;
        }

        // A checkpoint stores committed ammunition only. A new loop starts holstered.
        bool fresh = true;

        internal (int selected, int pistol, int pistolReserve, int rifle, int rifleReserve,
            int arrows, int bolts, bool loaded) CaptureMissionWeapons()
        {
            if (archery == null) throw new InvalidOperationException("Mission requires the full weapon rig.");
            return ((int)Selected, Weapon.Ammo.Mag, Weapon.Ammo.Reserve, rifle.Ammo.Mag,
                rifle.Ammo.Reserve, arrows, bolts, seated);
        }

        internal void RestoreMissionWeapons(int selected, int pistol, int pistolReserve, int rifle, int rifleReserve,
            int arrows, int bolts, bool loaded)
        {
            if (!fresh || archery == null || Simulation.Shots.Count != 0)
                throw new InvalidOperationException("Restore mission weapons once before the first input frame.");

            static void Check(int value, int max, string name)
            {
                if (value < 0 || value > max) throw new ArgumentOutOfRangeException(name);
            }

            Check(selected, (int)WeaponSlot.Crossbow, nameof(selected));
            Check(pistol, PmWeapon.MagSize, nameof(pistol));
            Check(pistolReserve, PmWeapon.MagSize * PmWeapon.SpareMags, nameof(pistolReserve));
            Check(rifle, AkWeapon.MagSize, nameof(rifle));
            Check(rifleReserve, AkWeapon.MagSize * AkWeapon.SpareMags, nameof(rifleReserve));
            Check(arrows, ArrowCapacity, nameof(arrows));
            Check(bolts, BoltCapacity - (loaded ? 1 : 0), nameof(bolts));

            fresh = false;
            Weapon.Ammo.Mag = pistol;
            Weapon.Ammo.Reserve = pistolReserve;
            this.rifle.Ammo.Mag = rifle;
            this.rifle.Ammo.Reserve = rifleReserve;
            this.arrows = arrows;
            this.bolts = bolts;
            seated = loaded;
            Selected = (WeaponSlot)selected;
            rig.Select(Selected);
        }

        void Wire(MagazineWeapon gun)
        {
            gun.ShotSound += kind => { Shots++; rig?.Fire(); Shot?.Invoke(kind); };
            gun.ReloadStarted += (empty, _) => { rig?.Reload(empty); Reload?.Invoke(); };
        }

        // The menu omits input samples. Cancel uncommitted attacks, but keep a gun's
        // draw and reload clocks intact. The next sample establishes which buttons need release.
        internal void InterruptInput()
        {
            if (!Enabled) return;
            if (Gun == null)
            {
                Frame(false, false, false, false, false, false, true, 0);
                return;
            }
            Held = Aiming = false;
            rearmInput = true;
        }

        public void Frame(bool usable, bool left, bool right, bool r, bool leftEdge, bool rEdge,
                          bool originClear, double dt, WeaponSlot? slot = null)
        {
            fresh = false;
            bool change = usable && rig != null && slot.HasValue && slot.Value != Selected &&
                (uint)slot.Value <= (uint)(archery != null ? WeaponSlot.Crossbow : WeaponSlot.Knife);
            bool transition = usable != Enabled || change;
            if (transition)
            {
                Gun?.OnHolster();
                swingLeft = 0;
                strikeIn = -1;
                drawTime = loadTime = -1;
                if (change)
                {
                    Selected = slot.Value;
                    rig.Select(Selected);
                }
                if (Enabled != usable) rig?.Show(usable);
                Enabled = usable;
                if (usable) Gun?.OnDraw();
            }
            if (transition || rearmInput)
            {
                rearmInput = false;
                leftBlocked = left; rightBlocked = right; rBlocked = r;
                // A tap can report an edge without a held button on the transition frame.
                leftEdge = rEdge = false;
            }
            if (!left) leftBlocked = false;
            if (!right) rightBlocked = false;
            if (!r) rBlocked = false;
            Held = usable && left && !leftBlocked;
            Aiming = usable && Selected != WeaponSlot.Knife && right && !rightBlocked;
            if (!usable) return;

            bowDelay = Math.Max(0, bowDelay - dt);
            crossbowDelay = Math.Max(0, crossbowDelay - dt);
            if (Selected == WeaponSlot.Bow || Selected == WeaponSlot.Crossbow)
            {
                bool fired = Selected == WeaponSlot.Bow
                    ? DrawBow(leftEdge && Held, originClear, dt)
                    : UseCrossbow(leftEdge && !leftBlocked, rEdge && !rBlocked, originClear, dt);
                if (fired) Shots++;
                archery.PresentArchery(Aiming, Draw01, Magazine > 0, Reload01, fired);
                return;
            }

            if (Selected == WeaponSlot.Knife)
            {
                if (leftEdge && !leftBlocked && originClear && swingLeft <= 0)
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

        bool DrawBow(bool press, bool clear, double dt)
        {
            if (press && arrows > 0 && bowDelay <= TimeEpsilon && drawTime < 0) drawTime = 0;
            if (drawTime < 0) return false;
            if (Held)
            {
                drawTime += dt;
                if (drawTime >= FullDraw - TimeEpsilon) drawTime = FullDraw;
                return false;
            }

            bool launch = clear && drawTime >= MinimumDraw - TimeEpsilon;
            float strength = Draw01;
            drawTime = -1;
            if (!launch || LaunchArrow?.Invoke(false, strength) != true) return false;
            arrows--;
            bowDelay = .35;
            return true;
        }

        bool UseCrossbow(bool press, bool reload, bool clear, double dt)
        {
            if (crossbowDelay > TimeEpsilon) return false;
            if (!seated)
            {
                if (reload && bolts > 0 && loadTime < 0) loadTime = 0;
                if (loadTime >= 0 && (loadTime += dt) >= LoadSeconds - TimeEpsilon)
                {
                    loadTime = -1;
                    bolts--;
                    seated = true;
                }
                return false;
            }
            if (!press || !clear || LaunchArrow?.Invoke(true, 1f) != true) return false;
            seated = false;
            crossbowDelay = .45;
            return true;
        }

        public bool Recover(bool bolt)
        {
            if (archery == null) return false;
            if (bolt)
            {
                if (bolts + (seated ? 1 : 0) >= BoltCapacity) return false;
                bolts++;
            }
            else
            {
                if (arrows >= ArrowCapacity) return false;
                arrows++;
            }
            return true;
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

        void IBulletSink.Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage,
                              string source, bool tracer)
        {
            if (rig == null)
            {
                LaunchToken(velocity, TargetDamage, source);
                return;
            }

            // OriginClear checks the camera. The offset muzzle can start inside nearby cover.
            // Keep the courtyard pistol's four-hit plate balance. The AK uses its own damage.
            double points = Selected == WeaponSlot.M1911 ? TargetDamage : damage;
            Simulation.Fire(user.CamPosition, velocity, gravity, drag, points, source, tracer);
        }

        internal void QueueFixtureVisualToken() => LaunchToken(user.CamForward, 0, "rifle");

        void LaunchToken(Vec3 direction, int hitPoints, string source) =>
            Simulation.Fire(user.CamPosition, direction.Normalized() * 32f, 1.4, 0.1, hitPoints, source);
    }
}
