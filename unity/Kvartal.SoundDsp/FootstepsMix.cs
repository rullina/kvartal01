using System;
using System.Collections.Generic;

namespace Kvartal.SoundDsp
{
    /// <summary>scripts/sound/footsteps.gd: тип шага по покрытию, имя записи без повторов подряд, громкость.</summary>
    public sealed class FootstepsMix
    {
        static readonly Dictionary<string, int> Variants = new Dictionary<string, int>
        {
            { "grass", 4 }, { "metal", 4 }, { "water", 3 }, { "wood", 4 }, { "glass", 4 }, { "gravel", 4 }
        };
        const string Fallback = "boot";

        readonly Dictionary<string, int> _last = new Dictionary<string, int>();

        /// <summary>Соответствие покрытия погоды звуку шага: grass, metal, water, wood, glass, gravel или tile.</summary>
        public static string KindOf(string surface)
        {
            switch (surface)
            {
                case "grass":
                case "leaves": return "grass";
                case "metal":
                case "roof": return "metal";
                case "water": return "water";
                case "wood":
                case "parquet": return "wood";
                case "glass":
                case "shards": return "glass";
                case "gravel":
                case "dirt":
                case "soil": return "gravel";
            }
            return "tile";
        }

        /// <summary>Имя записи шага (step_grass0, boot1, …); два одинаковых подряд для типа не выдаём.</summary>
        public string Clip(string kind, GodotRandom random)
        {
            int n;
            if (!Variants.TryGetValue(kind, out n))
                n = 2;
            string baseName = Variants.ContainsKey(kind) ? "step_" + kind : Fallback;
            int i = (int)(random.Randi() % (uint)n);
            int last;
            if (!_last.TryGetValue(kind, out last))
                last = -1;
            if (i == last)
                i = (i + 1 + (int)(random.Randi() % (uint)Math.Max(1, n - 1))) % n;
            _last[kind] = i;
            return baseName + i;
        }

        /// <summary>Громкость шага, дБ: бег громче ходьбы, присед и лёжа тише; ориентир — прежние -10 дБ.</summary>
        public static double VolumeDb(bool run, double crouch, double prone)
        {
            return -10.0 + (run ? 3.0 : 0.0) - 5.0 * GdMath.Clamp(crouch, 0.0, 1.0) - 6.0 * GdMath.Clamp(prone, 0.0, 1.0);
        }
    }
}
