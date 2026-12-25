using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.SoundDsp
{
    /// <summary>
    /// Scene node for surface detection. Unity wraps a Transform/Collider, and tests use a stub.
    /// Inherits the shared <see cref="ISurface"/> contract from Kvartal.Contracts.
    /// </summary>
    public interface ISurfaceNode : ISurface
    {
        string Name { get; }
        bool IsInGroup(string group);
        ISurfaceNode Parent { get; }
    }

    /// <summary>Surface tables from scripts/sound/weather.gd and footsteps.gd.</summary>
    public static class SurfaceTables
    {
        public static readonly IReadOnlyDictionary<string, double> SurfDb = new Dictionary<string, double>
        {
            { SurfaceKinds.Asphalt, -22.0 },
            { SurfaceKinds.Metal, -15.0 },
            { SurfaceKinds.Leaves, -19.0 },
            { SurfaceKinds.Grass, -24.0 },
            { SurfaceKinds.Water, -20.0 },
            { SurfaceKinds.Roof, -20.0 },
            { SurfaceKinds.Wood, -21.0 },
            { SurfaceKinds.Glass, -18.0 },
            { SurfaceKinds.Gravel, -23.0 },
        };

        public static readonly IReadOnlyDictionary<string, double> SurfPitch = new Dictionary<string, double>
        {
            { SurfaceKinds.Asphalt, 1.0 },
            { SurfaceKinds.Metal, 1.18 },
            { SurfaceKinds.Leaves, 0.92 },
            { SurfaceKinds.Grass, 0.9 },
            { SurfaceKinds.Water, 0.82 },
            { SurfaceKinds.Roof, 0.8 },
            { SurfaceKinds.Wood, 0.95 },
            { SurfaceKinds.Glass, 1.15 },
            { SurfaceKinds.Gravel, 0.96 },
        };

        static readonly string[] GroupNames =
        {
            SurfaceKinds.Metal,
            SurfaceKinds.Asphalt,
            SurfaceKinds.Leaves,
            SurfaceKinds.Grass,
            SurfaceKinds.Water,
            SurfaceKinds.Roof,
            SurfaceKinds.Concrete,
            SurfaceKinds.Wood,
            "parquet",
            SurfaceKinds.Glass,
            SurfaceKinds.Gravel,
            "dirt",
        };

        /// <summary>Weather.surface_of checks metadata, surface_* groups and node names across up to three levels, then defaults to asphalt.</summary>
        public static string SurfaceOf(ISurfaceNode node)
        {
            ISurfaceNode n = node;
            for (int level = 0; level < 3; level++)
            {
                if (n == null)
                    break;
                if (n.SurfaceMeta != null)
                    return n.SurfaceMeta;
                foreach (string s in GroupNames)
                    if (n.IsInGroup("surface_" + s))
                    {
                        if (s == SurfaceKinds.Concrete) return SurfaceKinds.Asphalt;
                        if (s == "parquet") return SurfaceKinds.Wood;
                        if (s == "dirt") return SurfaceKinds.Gravel;
                        return s;
                    }
                string nm = (n.Name ?? "").ToLowerInvariant();
                if (nm.Contains("roof") || nm.Contains("крыш") || nm.Contains("garage") || nm.Contains("car") || nm.Contains("uaz") || nm.Contains("metal"))
                    return SurfaceKinds.Metal;
                if (nm.Contains("tree") || nm.Contains("дерев") || nm.Contains("bush") || nm.Contains("leaf"))
                    return SurfaceKinds.Leaves;
                if (nm.Contains("grass") || nm.Contains("field") || nm.Contains("газон") || nm.Contains("поле"))
                    return SurfaceKinds.Grass;
                if (nm.Contains("puddle") || nm.Contains("water") || nm.Contains("луж"))
                    return SurfaceKinds.Water;
                if (nm.Contains("parquet") || nm.Contains("паркет") || nm.Contains("wood") || nm.Contains("plank") || nm.Contains("доск"))
                    return SurfaceKinds.Wood;
                if (nm.Contains("glass") || nm.Contains("стекл") || nm.Contains("оскол"))
                    return SurfaceKinds.Glass;
                if (nm.Contains("gravel") || nm.Contains("грави") || nm.Contains("dirt") || nm.Contains("земл"))
                    return SurfaceKinds.Gravel;
                n = n.Parent;
            }
            return SurfaceKinds.Asphalt;
        }

        /// <summary>Rain bus for the surface (Rain_Asphalt, Rain_Metal, …).</summary>
        public static string RainBus(string surface)
        {
            switch (surface)
            {
                case SurfaceKinds.Metal: return "Rain_Metal";
                case SurfaceKinds.Leaves: return "Rain_Leaves";
                case SurfaceKinds.Grass: return "Rain_Grass";
                case SurfaceKinds.Water: return "Rain_Water";
                case SurfaceKinds.Roof: return "Rain_Roof";
                default: return "Rain_Asphalt";
            }
        }
    }
}
