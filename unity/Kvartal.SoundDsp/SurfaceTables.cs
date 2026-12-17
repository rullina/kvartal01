using System;
using System.Collections.Generic;

namespace Kvartal.SoundDsp
{
    /// <summary>Узел сцены для определения покрытия (в Unity — адаптер над Transform/Collider, в тестах — заглушка).</summary>
    public interface ISurfaceNode
    {
        string Name { get; }
        /// <summary>Метка `surface` (meta у коллайдера) или null.</summary>
        string SurfaceMeta { get; }
        bool IsInGroup(string group);
        ISurfaceNode Parent { get; }
    }

    /// <summary>Таблицы покрытий из scripts/sound/weather.gd и footsteps.gd.</summary>
    public static class SurfaceTables
    {
        public static readonly IReadOnlyDictionary<string, double> SurfDb = new Dictionary<string, double>
        {
            { "asphalt", -22.0 }, { "metal", -15.0 }, { "leaves", -19.0 }, { "grass", -24.0 }, { "water", -20.0 }, { "roof", -20.0 },
            { "wood", -21.0 }, { "glass", -18.0 }, { "gravel", -23.0 },
        };

        public static readonly IReadOnlyDictionary<string, double> SurfPitch = new Dictionary<string, double>
        {
            { "asphalt", 1.0 }, { "metal", 1.18 }, { "leaves", 0.92 }, { "grass", 0.9 }, { "water", 0.82 }, { "roof", 0.8 },
            { "wood", 0.95 }, { "glass", 1.15 }, { "gravel", 0.96 },
        };

        static readonly string[] GroupNames = { "metal", "asphalt", "leaves", "grass", "water", "roof", "concrete", "wood", "parquet", "glass", "gravel", "dirt" };

        /// <summary>Weather.surface_of: метка, группа surface_*, имя узла (до трёх уровней вверх), иначе асфальт.</summary>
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
                        if (s == "concrete") return "asphalt";
                        if (s == "parquet") return "wood";
                        if (s == "dirt") return "gravel";
                        return s;
                    }
                string nm = (n.Name ?? "").ToLowerInvariant();
                if (nm.Contains("roof") || nm.Contains("крыш") || nm.Contains("garage") || nm.Contains("car") || nm.Contains("uaz") || nm.Contains("metal"))
                    return "metal";
                if (nm.Contains("tree") || nm.Contains("дерев") || nm.Contains("bush") || nm.Contains("leaf"))
                    return "leaves";
                if (nm.Contains("grass") || nm.Contains("field") || nm.Contains("газон") || nm.Contains("поле"))
                    return "grass";
                if (nm.Contains("puddle") || nm.Contains("water") || nm.Contains("луж"))
                    return "water";
                if (nm.Contains("parquet") || nm.Contains("паркет") || nm.Contains("wood") || nm.Contains("plank") || nm.Contains("доск"))
                    return "wood";
                if (nm.Contains("glass") || nm.Contains("стекл") || nm.Contains("оскол"))
                    return "glass";
                if (nm.Contains("gravel") || nm.Contains("грави") || nm.Contains("dirt") || nm.Contains("земл"))
                    return "gravel";
                n = n.Parent;
            }
            return "asphalt";
        }

        /// <summary>Имя шины дождя для покрытия: Rain_Asphalt, Rain_Metal, …</summary>
        public static string RainBus(string surface)
        {
            switch (surface)
            {
                case "metal": return "Rain_Metal";
                case "leaves": return "Rain_Leaves";
                case "grass": return "Rain_Grass";
                case "water": return "Rain_Water";
                case "roof": return "Rain_Roof";
                default: return "Rain_Asphalt";
            }
        }
    }
}
