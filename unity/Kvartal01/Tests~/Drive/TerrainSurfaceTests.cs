using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive.Tests
{
    public static class TerrainSurfaceTests
    {
        public static void Run(TestContext t)
        {
            void Map(DriveSurface expected, params string[] keys)
            {
                foreach (var key in keys)
                    t.Check(DriveSurfaces.FromTavda(key) == expected, "Tavda: " + (key ?? "<null>") + " -> " + expected);
            }

            Map(DriveSurface.Grass, "terrain_grass", "stadium_grass", "yard_green", "yard_olive", "yard_edge");
            Map(DriveSurface.Dirt, "gravel_road", "sand_road", "road_shoulder", "unpaved_estimate",
                "q04_compacted", "q07_bare", "yard_79_soil", "yard_79_drive", "yard_79_wheel",
                "stadium_track_clay", "yard_track", "yard_earth", "yard_loam", "yard_pale");
            Map(DriveSurface.Wet, "pond_extent_q21");
            Map(DriveSurface.Dry, "paving_asphalt", "sidewalk_grey", "q6_slab", "road_worn", "paint_crossing",
                "other_grass", "terrain_grass ", "Gravel_road", "", null);

            foreach (var hard in new[] { SurfaceKinds.Asphalt, SurfaceKinds.Concrete, SurfaceKinds.Stone,
                SurfaceKinds.Metal, SurfaceKinds.Wood, SurfaceKinds.Brick })
                t.Check(DriveSurfaces.From(hard) == DriveSurface.Dry, "Hard tag: " + hard);

            t.Check(DriveSurfaces.From(SurfaceKinds.Water) == DriveSurface.Wet, "Water tag");
            t.Check(DriveSurfaces.From(SurfaceKinds.Gravel) == DriveSurface.Dirt, "Gravel tag");
            t.Check(DriveSurfaces.From(SurfaceKinds.Grass) == DriveSurface.Grass, "Grass tag");
            t.Check(DriveSurfaces.From(SurfaceKinds.Leaves) == DriveSurface.Grass, "Leaves tag");
        }
    }
}
