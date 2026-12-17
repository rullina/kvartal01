using System;

namespace Kvartal.Sound
{
    /// <summary>План выстрела (sound.gd: shot). Время в секундах, громкость в дБ.</summary>
    public struct ShotPlan
    {
        public bool Far;           // дальше 180 м: только глухой хлопок "far"
        public string Clip;        // "far" или "report"
        public double DelaySeconds;
        public double VolumeDb;
        public double Pitch;
        public bool HasTail;       // эхо-хвост на дворе (_shot_space)
        public double TailVolumeDb;
        public double TailPitch;
    }

    /// <summary>План попадания в поверхность (sound.gd: impact).</summary>
    public struct ImpactPlan
    {
        public string Clip;
        public double VolumeDb;
        public bool Ricochet;
        public string RicochetClip;
        public double RicochetVolumeDb;
        public double RicochetMaxDb;
    }

    /// <summary>
    /// Чистые правила выбора звука из scripts/sound/sound.gd без движка. Числа берутся из SfxTable.
    /// </summary>
    public sealed class SfxRouting
    {
        public const double FarShotDistance = 180.0;
        public const double RicochetDistance = 65.0;
        public const double WhizDistance = 6.0;
        public const double HitConfirmMinMs = 40.0;
        public const double FarShotBoostDb = 4.0;
        public const double FarShotPitchScale = 0.8;

        readonly SfxTable table;

        public SfxRouting(SfxTable table)
        {
            if (table == null) throw new ArgumentNullException("table");
            this.table = table;
        }

        public SfxTable Table { get { return table; } }

        /// <summary>Профиль: точное имя, имя без цифр в конце, первое слово до «_», иначе профиль по умолчанию.</summary>
        public SfxProfile Profile(string name)
        {
            name = name ?? "";
            var p = table.Find(name);
            if (p != null) return p;
            p = table.Find(name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'));
            if (p != null) return p;
            int us = name.IndexOf('_');
            p = table.Find(us < 0 ? name : name.Substring(0, us));
            return p ?? table.@default;
        }

        public bool IsUi(string name) { return table.ui_sounds.Contains(name); }

        public bool IsLoop(string name) { return table.loops.Contains(name); }

        /// <summary>Шина для Play: UI для звуков интерфейса, World → Near, иначе шина профиля.</summary>
        public string PlayBus(string name)
        {
            if (IsUi(name)) return "UI";
            string bus = Profile(name).bus;
            return bus == "World" ? "Near" : bus;
        }

        /// <summary>Ключ клипа для подтверждения попадания: head → hit_head, kill → hit_kill, иначе hit_tick.</summary>
        public static string HitConfirmClip(string kind)
        {
            if (kind == "head") return "hit_head";
            if (kind == "kill") return "hit_kill";
            return "hit_tick";
        }

        public const double HitConfirmVolumeDb = -4.0;

        /// <summary>Не слабее 40 мс друг от друга. Возвращает true, если звук можно играть, и запоминает время.</summary>
        public bool HitConfirmGate(double nowMs, ref double lastMs)
        {
            if (nowMs - lastMs < HitConfirmMinMs) return false;
            lastMs = nowMs;
            return true;
        }

        public static double HurtVolumeDb(double amount)
        {
            return Clamp(-8.0 + amount * 0.25, -8.0, 0.0);
        }

        public ShotPlan Shot(V3 pos, V3 listener, string kind, double volumeDb)
        {
            var k = table.FindShot(kind ?? "") ?? table.FindShot("rifle");
            double d = pos.DistanceTo(listener);
            double delay = d / table.constants.SPEED_OF_SOUND;
            var plan = new ShotPlan { DelaySeconds = delay };
            if (d > FarShotDistance)
            {
                plan.Far = true;
                plan.Clip = "far";
                plan.VolumeDb = k.db + volumeDb + FarShotBoostDb;
                plan.Pitch = k.pitch * FarShotPitchScale;
                return plan;
            }
            plan.Clip = "report";
            plan.VolumeDb = k.db + volumeDb;
            plan.Pitch = k.pitch;
            plan.HasTail = true;
            plan.TailVolumeDb = k.db + k.tail_db + volumeDb;
            plan.TailPitch = k.pitch;
            return plan;
        }

        public ImpactPlan Impact(V3 pos, V3 listener, string surface, double volumeDb)
        {
            surface = surface ?? "stone";
            string nm = ImpactClip(surface);
            double db = volumeDb + (nm == "stone" ? -4.0 : -2.0);
            if (nm == "water") db -= 8.0;
            var plan = new ImpactPlan { Clip = nm, VolumeDb = db };
            if (pos.DistanceTo(listener) < RicochetDistance && IsRicochetSurface(surface))
            {
                plan.Ricochet = true;
                plan.RicochetClip = nm == "metal" ? "ricochet_metal" : "ricochet_wall";
                plan.RicochetVolumeDb = db - 6.0;
                plan.RicochetMaxDb = -4.0;
            }
            return plan;
        }

        public static string ImpactClip(string surface)
        {
            switch (surface)
            {
                case "metal": return "metal";
                case "glass": return "glass";
                case "stone": return "stone";
                case "concrete": return "stone";
                case "brick": return "stone";
                case "wood": return "fence";
                case "fence": return "fence";
                case "flesh": return "hit";
                case "water": return "water";
                case "car": return "metal";
                default: return "stone";
            }
        }

        static bool IsRicochetSurface(string s)
        {
            return s == "metal" || s == "car" || s == "stone" || s == "concrete" || s == "brick" || s == "wall";
        }

        /// <summary>Пуля пролетела у уха: свист и щелчок только ближе 6 м.</summary>
        public static bool WhizAudible(V3 pos, V3 listener) { return pos.DistanceTo(listener) < WhizDistance; }

        static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
