namespace Kvartal.Contracts
{
    /// <summary>
    /// Поверхность для звука и эффектов. В Godot: meta "surface" у коллайдера или его родителя
    /// (ballistics.gd, weather.gd) и группа "vehicle". В Unity метку ставит компонент на объекте
    /// (BulletSurface), адаптер отдаёт её как ISurface.
    /// </summary>
    public interface ISurface
    {
        /// <summary>Метка (wood, metal, glass, stone...) или null: поверхность не задана.</summary>
        string SurfaceMeta { get; }

        /// <summary>Сам коллайдер или его родитель входит в группу vehicle: звук металла.</summary>
        bool IsVehicle { get; }
    }

    /// <summary>Имена поверхностей, которые знает Sfx.impact (scripts/sound/sound.gd) и погода (weather.gd).</summary>
    public static class SurfaceKinds
    {
        public const string Stone = "stone", Concrete = "concrete", Brick = "brick", Wall = "wall";
        public const string Wood = "wood", Fence = "fence", Metal = "metal", Car = "car";
        public const string Glass = "glass", Flesh = "flesh", Water = "water";
        public const string Asphalt = "asphalt", Grass = "grass", Leaves = "leaves", Roof = "roof", Gravel = "gravel";

        /// <summary>Поверхность для звука попадания: метка, иначе металл у техники, иначе камень (ballistics.gd._impact).</summary>
        public static string ForImpact(ISurface s)
        {
            if (s != null)
            {
                if (s.SurfaceMeta != null) return s.SurfaceMeta;
                if (s.IsVehicle) return Metal;
            }
            return Stone;
        }
    }
}
