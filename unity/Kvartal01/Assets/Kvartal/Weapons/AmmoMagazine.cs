using System;

namespace Kvartal.Weapons
{
    /// <summary>Magazine and reserve ammo (scripts/weapons/ammo.gd). The weapon starts reloads. Track counts and timing here.</summary>
    public sealed class AmmoMagazine
    {
        public int MagSize { get; }
        public int Mag { get; set; }
        public int Reserve { get; set; }
        /// <summary>Elapsed reload time or −1 when idle.</summary>
        public double T { get; private set; } = -1.0;
        public double Length { get; private set; }

        public AmmoMagazine(int size = 30, int spareMags = 6)
        {
            MagSize = size; Mag = size; Reserve = size * spareMags;
        }

        public bool Reloading => T >= 0.0;

        public bool CanReload => !Reloading && Mag < MagSize && Reserve > 0;

        public void Start(double seconds)
        {
            T = 0.0; Length = Math.Max(seconds, 0.05);
        }

        public void Cancel() => T = -1.0;

        /// <summary>Advance the reload timer. True only on the step that swaps the magazine.</summary>
        public bool Step(double dt)
        {
            if (T < 0.0) return false;
            T += dt;
            if (T < Length) return false;
            int n = Math.Min(MagSize - Mag, Reserve);
            Mag += n; Reserve -= n;
            T = -1.0;
            return true;
        }

        /// <summary>Use one round. False if empty or reloading.</summary>
        public bool Take()
        {
            if (Mag <= 0 || Reloading) return false;
            Mag -= 1;
            return true;
        }

        /// <summary>Low ammo threshold is a quarter magazine or less, minimum one round.</summary>
        public bool Low => Mag <= Math.Max(1, MagSize / 4);

        /// <summary>HUD shows ammo counts such as "30 / 240" or the reload indicator.</summary>
        public string Text => Reloading ? "ПЕРЕЗАРЯДКА" : $"{Mag} / {Reserve}";
    }
}
