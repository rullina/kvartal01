using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.SoundDsp
{
    /// <summary>Surface-dependent step type, clip name without consecutive repeats, and volume from scripts/sound/footsteps.gd.</summary>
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

        /// <summary>Map the weather surface to grass, metal, water, wood, glass, gravel or tile for footsteps.</summary>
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

        /// <summary>Footstep clip name (step_grass0, boot1, …). Never repeat a clip consecutively for a given type.</summary>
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

        /// <summary>Footstep volume in dB relative to the old −10 dB baseline. Running is louder than walking. Crouching and crawling are quieter.</summary>
        public static double VolumeDb(bool run, double crouch, double prone)
        {
            return -10.0 + (run ? 3.0 : 0.0) - 5.0 * GdMath.Clamp(crouch, 0.0, 1.0) - 6.0 * GdMath.Clamp(prone, 0.0, 1.0);
        }
    }
}
