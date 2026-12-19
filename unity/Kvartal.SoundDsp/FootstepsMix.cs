using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.SoundDsp
{
    /// <summary>scripts/sound/footsteps.gd: тип шага по покрытию, имя записи без повторов подряд, громкость.</summary>
    public sealed class FootstepsMix
    {
        static readonly Dictionary<string, int> Variants = new Dictionary<string, int>
        {
            { SurfaceKinds.Grass, 4 },
            { SurfaceKinds.Metal, 4 },
            { SurfaceKinds.Water, 3 },
            { SurfaceKinds.Wood, 4 },
            { SurfaceKinds.Glass, 4 },
            { SurfaceKinds.Gravel, 4 },
        };
        const string Fallback = "boot";

        readonly Dictionary<string, int> _last = new Dictionary<string, int>();

        /// <summary>Соответствие покрытия погоды звуку шага: grass, metal, water, wood, glass, gravel или tile.</summary>
        public static string KindOf(string surface)
        {
            switch (surface)
            {
                case SurfaceKinds.Grass:
                case SurfaceKinds.Leaves: return SurfaceKinds.Grass;
                case SurfaceKinds.Metal:
                case SurfaceKinds.Roof: return SurfaceKinds.Metal;
                case SurfaceKinds.Water: return SurfaceKinds.Water;
                case SurfaceKinds.Wood:
                case "parquet": return SurfaceKinds.Wood;
                case SurfaceKinds.Glass:
                case "shards": return SurfaceKinds.Glass;
                case SurfaceKinds.Gravel:
                case "dirt":
                case "soil": return SurfaceKinds.Gravel;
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
