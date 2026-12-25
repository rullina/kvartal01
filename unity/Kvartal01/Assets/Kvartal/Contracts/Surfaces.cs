namespace Kvartal.Contracts
{
    /// <summary>
    /// Surface for audio and effects. Godot uses "surface" metadata on the collider or its parent
    /// (ballistics.gd, weather.gd) and the "vehicle" group. In Unity a BulletSurface component
    /// tags the object and the adapter exposes it as ISurface.
    /// </summary>
    public interface ISurface
    {
        /// <summary>Tag (wood, metal, glass, stone, etc.) or null for an unspecified surface.</summary>
        string SurfaceMeta { get; }

        /// <summary>Collider or parent belongs to the vehicle group. Use metal audio.</summary>
        bool IsVehicle { get; }
    }

    /// <summary>Surface names recognized by Sfx.impact (scripts/sound/sound.gd) and weather (weather.gd).</summary>
    public static class SurfaceKinds
    {
        public const string Stone = "stone", Concrete = "concrete", Brick = "brick", Wall = "wall";
        public const string Wood = "wood", Fence = "fence", Metal = "metal", Car = "car";
        public const string Glass = "glass", Flesh = "flesh", Water = "water";
        public const string Asphalt = "asphalt", Grass = "grass", Leaves = "leaves", Roof = "roof", Gravel = "gravel";

        /// <summary>Impact sound uses the tag first, then metal for vehicles, otherwise stone (ballistics.gd._impact).</summary>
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
