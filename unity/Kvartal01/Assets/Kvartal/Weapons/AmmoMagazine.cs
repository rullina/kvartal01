using System;

namespace Kvartal.Weapons
{
    /// <summary>Магазин и запас патронов (scripts/weapons/ammo.gd). Перезарядку запускает оружие, здесь счёт и таймер.</summary>
    public sealed class AmmoMagazine
    {
        public int MagSize { get; }
        public int Mag { get; set; }
        public int Reserve { get; set; }
        /// <summary>Сколько идёт перезарядка; −1, если не идёт.</summary>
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

        /// <summary>Идёт время перезарядки; true — магазин сменён именно на этом шаге.</summary>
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

        /// <summary>Забрать один патрон; false — магазин пуст или идёт перезарядка.</summary>
        public bool Take()
        {
            if (Mag <= 0 || Reloading) return false;
            Mag -= 1;
            return true;
        }

        /// <summary>Мало патронов: не больше четверти магазина (но минимум один).</summary>
        public bool Low => Mag <= Math.Max(1, MagSize / 4);

        /// <summary>Надпись для HUD: «30 / 240» или «ПЕРЕЗАРЯДКА».</summary>
        public string Text => Reloading ? "ПЕРЕЗАРЯДКА" : $"{Mag} / {Reserve}";
    }
}
