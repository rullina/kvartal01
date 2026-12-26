using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive
{
    /// <summary>Index into <see cref="DriveSpec.Grip"/> and <see cref="DriveSpec.Rolling"/>.</summary>
    public enum DriveSurface { Dry, Wet, Grass, Dirt }

    public static class DriveSurfaces
    {
        /// <summary>Maps a <see cref="SurfaceKinds"/> tag. Untagged and hard surfaces count as dry road.</summary>
        public static DriveSurface From(string kind)
        {
            switch (kind)
            {
                case SurfaceKinds.Water: return DriveSurface.Wet;
                case SurfaceKinds.Grass:
                case SurfaceKinds.Leaves: return DriveSurface.Grass;
                case SurfaceKinds.Gravel: return DriveSurface.Dirt;
                default: return DriveSurface.Dry;
            }
        }
    }
}
