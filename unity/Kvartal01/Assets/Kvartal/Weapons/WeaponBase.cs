using System;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons
{
    /// <summary>Unity settings determined by animation files independently of weapon logic.</summary>
    public sealed class WeaponOptions
    {
        /// <summary>Animated hands (Godot vm) affect RPG delay and how reload duration is determined.</summary>
        public bool HasViewModel = true;
        /// <summary>Reload clip length in seconds (vm.play_once("reload")). At 0, the clip is missing. Use fallback duration.</summary>
        public double ReloadClipSeconds;
        /// <summary>Full reload clip length for an empty magazine. A missing clip returns 0.</summary>
        public double ReloadFullClipSeconds;
    }

    /// <summary>
    /// Player weapon logic from scripts/weapons/weapon.gd without model, bob, particles or audio.
    /// Match engine order. Process input (Trigger, Reload), player Hold, PhysicsStep, then Process.
    /// Emit events for muzzle flash, casings and sounds. The Unity adapter renders and plays them.
    /// </summary>
    public abstract class WeaponBase
    {
        public const double Tau = Math.PI * 2.0;
        public const double ReloadFraction = 0.92;   // Magazine seats at 92% of the clip.

        protected readonly IWeaponUser player;
        protected readonly IBulletSink bullets;
        protected readonly IRandom random;
        protected readonly WeaponOptions options;

        public string Id { get; protected set; } = "";

        /// <summary>0 just drawn, 1 ready. Rises over 1/2.6 s.</summary>
        public double DrawT { get; set; }
        /// <summary>Model recoil for the adapter (0..1.5).</summary>
        public double Kick { get; protected set; }
        /// <summary>Player adds upward kick and sideways jerk to the view.</summary>
        public double ViewPitchKick { get; protected set; }
        public double ViewRollKick { get; protected set; }

        /// <summary>Muzzle flash.</summary>
        public event Action Flashed;
        /// <summary>Casing ejection port in model coordinates, length, radius and ejection delay (s).</summary>
        public event Action<Vec3, float, float, double> ShellEjected;
        /// <summary>Nonspatial sound (Sfx.play) by name and volume in dB.</summary>
        public event Action<string, double> SfxPlayed;
        /// <summary>Gunshot (Sfx.shot) uses "mg", "pistol" or "rifle".</summary>
        public event Action<string> ShotSound;
        /// <summary>Reload started. Report whether full (empty magazine) and the clip duration.</summary>
        public event Action<bool, double> ReloadStarted;

        protected WeaponBase(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options)
        {
            this.player = player; this.bullets = bullets; this.random = random; this.options = options ?? new WeaponOptions();
        }

        // --- Overrides ---
        public virtual void Trigger() { }
        public virtual void Hold() { }
        public virtual double ViewAngle(double z) => 62.0 - 14.0 * z;

        /// <summary>
        /// Scoped mouse sensitivity uses the ratio of half-FOV tangents to keep
        /// mouse travel per screen degree constant at any zoom (rules 4.6).
        /// </summary>
        public virtual double ViewScale(double z) =>
            Math.Tan(DegToRad(ViewAngle(z) * 0.5)) / Math.Tan(DegToRad(ViewAngle(0.0) * 0.5));

        public virtual bool Scoped => false;
        public virtual bool HasAmmo => false;

        /// <summary>Player equipped the weapon.</summary>
        public virtual void OnDraw() => DrawT = 0.0;

        public virtual void OnHolster() { }

        public virtual void PhysicsStep(double dt) { }

        /// <summary>Process frame. Draw the weapon and decay recoil. dt in real seconds.</summary>
        public virtual void Process(double dt)
        {
            DrawT = Math.Min(1.0, DrawT + dt * 2.6);
            Kick = Lerp(Kick, 0.0, 1.0 - Math.Exp(-dt * 14.0));
            ViewPitchKick = Lerp(ViewPitchKick, 0.0, 1.0 - Math.Exp(-dt * 10.0));
            ViewRollKick = Lerp(ViewRollKick, 0.0, 1.0 - Math.Exp(-dt * 9.0));
        }

        /// <summary>Aiming view scale (player.view_scale) uses the tangent relative to 31° (62° vertical).</summary>
        public static double PlayerViewScale(WeaponBase current, double zoom) =>
            current == null ? 1.0 : Math.Tan(DegToRad(current.ViewAngle(zoom) * 0.5)) / Math.Tan(DegToRad(31.0));

        // --- Helpers ---
        public static double DegToRad(double d) => d * Math.PI / 180.0;

        protected static double Lerp(double a, double b, double t) => a + (b - a) * t;

        protected static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>Camera recoil adds upward kick and random sideways roll.</summary>
        protected void RecoilView(double pitch, double roll = 0.0)
        {
            ViewPitchKick += pitch;
            double sign = random.Next() < 0.5 ? 1.0 : -1.0;
            ViewRollKick += roll * sign * random.Range(0.5, 1.0);
        }

        /// <summary>Circular spread adds a random camera-plane offset of radius up to sp to the aim direction.</summary>
        protected Vec3 SpreadDirection(Vec3 aim, double sp)
        {
            double a = random.Next() * Tau;
            double r = Math.Sqrt(random.Next()) * sp;
            Vec3 right = player.CamRight, up = player.CamUp;
            return (aim + right * (float)Math.Cos(a) * (float)r + up * (float)Math.Sin(a) * (float)r).Normalized();
        }

        protected void RaiseFlash() => Flashed?.Invoke();
        protected void RaiseShell(Vec3 port, float length, float radius, double delay = 0.0) => ShellEjected?.Invoke(port, length, radius, delay);
        protected void RaiseSfx(string name, double db) => SfxPlayed?.Invoke(name, db);
        protected void RaiseShot(string kind) => ShotSound?.Invoke(kind);
        protected void RaiseReload(bool full, double clip) => ReloadStarted?.Invoke(full, clip);

        protected Vec3 Muzzle(double upOffset) => player.CamPosition + player.CamUp * (float)upOffset;

        protected void PitchKick(double amount) => player.Pitch = Clamp(player.Pitch + amount, -1.46, 1.43);
    }

    /// <summary>Shared magazine and reload logic for the AK and PM.</summary>
    public abstract class MagazineWeapon : WeaponBase
    {
        public AmmoMagazine Ammo { get; protected set; }
        public override bool HasAmmo => true;

        protected MagazineWeapon(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options)
            : base(player, bullets, random, options) { }

        protected abstract double ReadyThreshold { get; }
        protected abstract double FallbackReloadSeconds { get; }

        public string AmmoText => Ammo.Text;
        public bool AmmoLow => Ammo.Low || Ammo.Reloading;

        /// <summary>R swaps magazines. Use the long clip with bolt action when empty, otherwise the short clip.</summary>
        public void Reload()
        {
            if (!Ammo.CanReload || DrawT < ReadyThreshold) return;
            bool full = Ammo.Mag <= 0 && options.HasViewModel && options.ReloadFullClipSeconds > 0.0;
            double clip = options.HasViewModel ? (full ? options.ReloadFullClipSeconds : options.ReloadClipSeconds) : 0.0;
            if (clip <= 0.0) clip = FallbackReloadSeconds;
            Ammo.Start(clip * ReloadFraction);
            RaiseReload(full, clip);
            RaiseSfx("metal", -18.0);
        }

        public override void OnHolster()
        {
            base.OnHolster();
            Ammo.Cancel();
        }

        public override void Process(double dt)
        {
            base.Process(dt);
            if (Ammo.Step(dt)) RaiseSfx("metal", -14.0);   // Magazine seated.
        }
    }
}
