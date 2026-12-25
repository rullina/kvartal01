using System;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons
{
    /// <summary>PKM (scripts/weapons/mg.gd) fires 12.5 rounds/s at 235 m/s and overheats instead of reloading.</summary>
    public sealed class MachineGun : WeaponBase
    {
        public const double Rate = 12.5;
        public const double Speed = 235.0;
        public const double BaseSpread = 0.004;
        public const double MaxSpread = 0.028;
        public const double SpreadPerShot = 0.0016;
        public const double HeatPerShot = 1.0 / 52.0;
        public const double CoolRate = 0.32;
        public const double OverheatTime = 2.2;
        public const double RecoilPitch = 0.0052;
        public const double Damage = 34.0;
        public const double Gravity = 9.8;
        public const double Drag = 0.13;
        public static readonly Vec3 ShellPort = new Vec3(0.05f, 0.035f, -0.28f);

        public double Heat { get; private set; }
        public double Overheat { get; private set; }
        public double Spread { get; private set; }
        public double SinceShot { get; private set; } = 9.0;
        public double Cooldown { get; private set; }
        public int Shots { get; private set; }

        /// <summary>Barrel glow (emission_energy_multiplier) starts at heat 0.45.</summary>
        public double BarrelGlow => Math.Max(0.0, Heat - 0.45) * 5.0;
        /// <summary>Opacity of the warm glow over the weapon body.</summary>
        public double HeatOverlayAlpha => Clamp((Heat - 0.45) * 0.5, 0.0, 0.3);
        /// <summary>Steam rises from the barrel above heat 0.6.</summary>
        public bool Steaming => Heat > 0.6;

        /// <summary>Machine gun overheated (overheated signal).</summary>
        public event Action Overheated;

        public MachineGun(IWeaponUser player, IBulletSink bullets, IRandom random, WeaponOptions options = null)
            : base(player, bullets, random, options)
        {
            Id = "mg";
        }

        public override double ViewAngle(double z) => 62.0 - 14.0 * z;

        public override void Trigger() { }   // Hold() handles bursts.

        public override void Hold()
        {
            if (Overheat > 0.0 || DrawT < 0.75) return;
            while (Cooldown <= 0.0)
            {
                FireOne();
                Cooldown += 1.0 / Rate;
                if (Overheat > 0.0) break;
            }
        }

        public override void PhysicsStep(double dt)
        {
            Cooldown = player.Held ? Math.Max(Cooldown - dt, -1.0 / Rate) : Math.Max(Cooldown - dt, 0.0);
            SinceShot += dt;
            if (!player.Held) Spread = Math.Max(0.0, Spread - dt * 0.08);
            double cool = SinceShot > 0.25 ? CoolRate * (Overheat > 0.0 ? 1.4 : 1.0) : 0.0;
            Heat = Math.Max(0.0, Heat - cool * dt);
            if (Overheat > 0.0)
            {
                Overheat -= dt;
                if (Overheat <= 0.0) Heat = Math.Min(Heat, 0.55);
            }
        }

        void FireOne()
        {
            double cr = player.Crouch;
            double sp = (BaseSpread + Spread) * (1.0 - 0.35 * cr) * (1.0 - 0.4 * player.Zoom);
            Vec3 dir = SpreadDirection(player.CamForward, sp);
            Shots++;
            bullets.Fire(Muzzle(-0.05), dir * (float)Speed, Gravity, Drag, Damage, "mg", Shots % 3 == 0);
            Spread = Math.Min(MaxSpread, Spread + SpreadPerShot);
            PitchKick(RecoilPitch * (1.0 - 0.35 * cr) * random.Range(0.7, 1.3));
            player.Yaw += random.Range(-1.0, 1.0) * 0.0018;
            Kick = Math.Min(1.2, Kick + 0.45);
            RecoilView(0.0012, 0.0016 + 0.0018 * Spread / MaxSpread);
            RaiseFlash();
            RaiseShell(ShellPort, 0.054f, 0.0063f);
            RaiseShot("mg");
            SinceShot = 0.0;
            Heat = Math.Min(1.0, Heat + HeatPerShot);
            if (Heat >= 1.0)
            {
                Overheat = OverheatTime;
                Overheated?.Invoke();
                RaiseSfx("water", -8.0);
            }
        }
    }
}
