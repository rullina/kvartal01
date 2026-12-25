using System;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons
{
    /// <summary>AK-74M (scripts/weapons/ak.gd) fires 10 rounds/s at 240 m/s. Spread grows during bursts and recoil raises the barrel.</summary>
    public sealed class AkWeapon : MagazineWeapon
    {
        public const double Rate = 10.0;
        public const double Speed = 240.0;
        public const double BaseSpread = 0.006;
        public const double MaxSpread = 0.03;
        public const double SpreadPerShot = 0.0022;
        public const double RecoilPitch = 0.0042;
        public const int MagSize = 30;
        public const int SpareMags = 8;
        public const double Damage = 45.0;
        public const double Gravity = 9.8;
        public const double Drag = 0.1;
        public static readonly Vec3 ShellPort = new Vec3(0.04f, 0.0f, -0.2f);

        public double Cooldown { get; private set; }
        public double Spread { get; private set; }
        public int Shots { get; private set; }

        public AkWeapon(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options = null)
            : base(player, bullets, random, options)
        {
            Id = "ak";
            Ammo = new AmmoMagazine(MagSize, SpareMags);
        }

        protected override double ReadyThreshold => 0.75;
        protected override double FallbackReloadSeconds => 2.3;
        public override double ViewAngle(double z) => 62.0 - 14.0 * z;
        public string AmmoName => "АК-74М";

        public override void Trigger() => TryFire();
        public override void Hold() => TryFire();

        public override void PhysicsStep(double dt)
        {
            Cooldown = Math.Max(0.0, Cooldown - dt);
            if (!player.Held) Spread = Math.Max(0.0, Spread - dt * 0.1);
        }

        /// <summary>Ready to fire. An empty magazine triggers automatic reload or a click if reserves are empty.</summary>
        bool HasRound()
        {
            if (Ammo.Reloading) return false;
            if (Ammo.Mag > 0) return true;
            if (Ammo.Reserve > 0) Reload();
            else if (Cooldown <= 0.0)
            {
                Cooldown = 0.4;
                RaiseSfx("metal", -24.0);
            }
            return false;
        }

        void TryFire()
        {
            if (DrawT < 0.75) return;
            while (Cooldown <= 0.0)
            {
                if (!HasRound()) break;
                Ammo.Take();
                FireOne();
                Cooldown += 1.0 / Rate;
                if (!player.Held) break;
            }
        }

        void FireOne()
        {
            double cr = player.Crouch;
            double sp = (BaseSpread + Spread) * (1.0 - 0.35 * cr) * (1.0 - 0.45 * player.Zoom);
            Vec3 dir = SpreadDirection(player.CamForward, sp);
            Shots++;
            // Use source "rifle" so player bullets damage people, structures and vehicles.
            bullets.Fire(Muzzle(-0.05), dir * (float)Speed, Gravity, Drag, Damage, "rifle", Shots % 4 == 0);
            Spread = Math.Min(MaxSpread, Spread + SpreadPerShot);
            PitchKick(RecoilPitch * (1.0 - 0.35 * cr) * random.Range(0.7, 1.3));
            player.Yaw += random.Range(-1.0, 1.0) * 0.0014;
            Kick = Math.Min(1.0, Kick + 0.4);
            RecoilView(0.0010, 0.0014 + 0.0016 * Spread / MaxSpread);
            RaiseFlash();
            RaiseShell(ShellPort, 0.039f, 0.0055f);
            RaiseShot("mg");
        }
    }

    /// <summary>PM (scripts/weapons/pm.gd) fires once per press with a 0.17 s delay at 330 m/s.</summary>
    public sealed class PmWeapon : MagazineWeapon
    {
        public const double Speed = 330.0;
        public const double DelaySeconds = 0.17;
        public const double SpreadRadius = 0.008;
        public const int MagSize = 8;
        public const int SpareMags = 5;
        public const double Damage = 30.0;
        public const double Gravity = 9.8;
        public const double Drag = 0.12;
        public static readonly Vec3 ShellPort = new Vec3(0.02f, 0.03f, -0.05f);

        public double Delay { get; private set; }

        public PmWeapon(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options = null)
            : base(player, bullets, random, options)
        {
            Id = "pm";
            Ammo = new AmmoMagazine(MagSize, SpareMags);
        }

        protected override double ReadyThreshold => 0.6;
        public bool Drawn => DrawT >= ReadyThreshold;
        protected override double FallbackReloadSeconds => 1.6;
        public override double ViewAngle(double z) => 62.0 - 10.0 * z;
        public string AmmoName => "ПМ";

        public override void Trigger() => TryFire();

        public override void PhysicsStep(double dt) => Delay -= dt;

        bool HasRound()
        {
            if (Ammo.Reloading) return false;
            if (Ammo.Mag > 0) return true;
            if (Ammo.Reserve > 0) Reload();
            else
            {
                Delay = 0.4;
                RaiseSfx("metal", -24.0);
            }
            return false;
        }

        void TryFire()
        {
            if (Delay > 0.0 || !Drawn) return;
            if (!HasRound()) return;
            Ammo.Take();
            Delay = DelaySeconds;
            double sp = SpreadRadius * (1.0 - 0.4 * player.Zoom);
            Vec3 dir = SpreadDirection(player.CamForward, sp);
            bullets.Fire(Muzzle(-0.04), dir * (float)Speed, Gravity, Drag, Damage, "rifle", false);
            Kick = 1.0;
            PitchKick(0.006);
            RecoilView(0.004, 0.008);
            RaiseFlash();
            RaiseShell(ShellPort, 0.025f, 0.0045f);
            RaiseShot("pistol");
        }
    }

    /// <summary>Sniper rifle (scripts/weapons/rifle.gd) has no magazine, a 0.225 s delay and up to ~7.3× zoom.</summary>
    public sealed class RifleWeapon : WeaponBase
    {
        public const double Speed = 245.0;
        public const double DelaySeconds = 0.225;
        public const double Damage = 100.0;
        public const double Gravity = 3.8;
        public const double Drag = 0.04;
        public static readonly Vec3 ShellPort = new Vec3(0.03f, 0.0f, -0.18f);
        public static readonly Vec3 ViewModelShellPort = new Vec3(0.04f, 0.07f, -0.06f);

        public double Delay { get; private set; }

        public RifleWeapon(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options = null)
            : base(player, bullets, random, options)
        {
            Id = "rifle";
        }

        /// <summary>Magnification (lensZoom from kvartal-12) is 1× at the hip, ~1.3× at the shoulder and up to ~8× scoped.</summary>
        public static double LensZoom(double a)
        {
            double t = Clamp((a - 0.36) / 0.64, 0.0, 1.0);
            double blend = t * t * (3.0 - 2.0 * t);
            return 1.0 + 0.32 * Math.Min(1.0, a / 0.48) + 6.68 * blend;
        }

        public override double ViewAngle(double z) =>
            360.0 / Math.PI * Math.Atan(Math.Tan(DegToRad(31.0)) / LensZoom(z));

        public override double ViewScale(double z) => 1.0 / LensZoom(z);

        /// <summary>Hide the model while looking through the scope.</summary>
        public override bool Scoped => player != null && player.Zoom > 0.48;

        public override void Trigger() => TryFire();
        public override void Hold() => TryFire();

        public override void PhysicsStep(double dt) => Delay -= dt;

        void TryFire()
        {
            if (Delay > 0.0 || DrawT < 0.6) return;
            Delay = DelaySeconds;
            bullets.Fire(player.CamPosition, player.CamForward * (float)Speed, Gravity, Drag, Damage, "rifle", false);
            Kick = 1.48;
            ViewPitchKick = 0.018 * (1.0 - 0.5 * player.Crouch);
            PitchKick(0.012);
            RecoilView(0.006, 0.012);
            RaiseFlash();
            // Cycle the bolt and eject the casing halfway through. Animated hands come later.
            RaiseShell(options.HasViewModel ? ViewModelShellPort : ShellPort, 0.054f, 0.0063f, options.HasViewModel ? 0.3 : DelaySeconds * 0.4);
            RaiseShot("rifle");
        }
    }
}
