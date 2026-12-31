using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive
{
    /// <summary>Index into <see cref="DriveSpec.Grip"/> and <see cref="DriveSpec.Rolling"/>.</summary>
    public enum DriveSurface { Dry, Wet, Grass, Dirt }

    public static class DriveSurfaces
    {
        // Only resolved ground triangles. Lane paint, wear decals and unknown keys stay dry.
        public static DriveSurface FromTavda(string key)
        {
            switch (key)
            {
                case "terrain_grass":
                case "stadium_grass":
                case "yard_green":
                case "yard_olive":
                case "yard_edge": return DriveSurface.Grass;
                case "gravel_road":
                case "sand_road":
                case "unpaved_estimate":
                case "road_shoulder":
                case "q04_compacted":
                case "q07_bare":
                case "yard_79_soil":
                case "yard_79_drive":
                case "yard_79_wheel":
                case "stadium_track_clay":
                case "yard_track":
                case "yard_earth":
                case "yard_loam":
                case "yard_pale": return DriveSurface.Dirt;
                case "pond_extent_q21": return DriveSurface.Wet;
                default: return DriveSurface.Dry;
            }
        }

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
