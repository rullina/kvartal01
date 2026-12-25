using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.World.District
{
    /// <summary>District cover layers and radius per scripts/district/district.gd and police_ai.gd.</summary>
    public static class DistrictCollision
    {
        public const int WorldLayer = CollisionLayers.World;
        public static readonly int WorldMask = LayerMasks.WorldOnly;
        public const float DefaultCoverRadius = 0.9f;

        public static string SurfaceForSolidKind(string kind)
        {
            switch (kind)
            {
                case "post":
                case "bars": return SurfaceKinds.Metal;
                case "tree": return SurfaceKinds.Wood;
                case "fence": return SurfaceKinds.Fence;
                case "planter":
                case "house": return SurfaceKinds.Concrete;
                default: return null;
            }
        }
    }

    /// <summary>Shared mesh for an instance (Godot district <c>*_mesh</c> fields).</summary>
    public enum MeshKind { Box, Cyl, Orb, Ball, Card }

    /// <summary>Material (Godot district <c>mat_*</c> fields). Foliage uses <c>Leaf</c> spheres or <c>LeafBroad</c>/<c>LeafBirch</c> cards.</summary>
    public enum MatKind { City, Metal, Leaf, LeafBroad, LeafBirch, Bark }

    /// <summary>District builder output. The Unity adapter implements this with MultiMesh, colliders and prefabs.</summary>
    public interface IDistrictSink
    {
        /// <summary>Starts a stage named in <see cref="DistrictStages.Order"/>.</summary>
        void BeginStage(string stage);

        /// <summary>Adds one instance to a batch (<c>Batcher.add</c>) with unit mesh, material, transform, color, shadow and custom shader data.</summary>
        void Instance(MeshKind mesh, MatKind mat, Xf xf, Rgba color, bool shadow, Rgba custom);

        /// <summary>Ground plane (<c>PlaneMesh</c> in meters). <paramref name="kind"/> selects the ground shader surface type, −1 for the stadium track.</summary>
        void GroundPlane(string name, double sizeX, double sizeZ, Xf xf, Rgba tint, int kind);

        /// <summary>Collision box (<c>solid</c>) centered at height y0 + h/2 and rotated −a around Y.</summary>
        void Solid(string kind, double x, double z, double w, double d, double a, double h, double y0);

        /// <summary>Cover (<c>cover_body</c>) with width w, height h, depth d, ground position and rotation −a.</summary>
        void Cover(string name, double x, double z, double w, double h, double d, double a);

        /// <summary>Cover shifted along Z after creation (<c>cb.position.z = …</c>).</summary>
        void CoverMovedZ(string name, double z);

        /// <summary>Model inside cover, a Poly Haven bench or dumpster scaled to fit by the adapter.</summary>
        void CoverModel(string cover, ModelKind model, V3 localPos, double yaw);

        /// <summary>Label (<c>Label3D</c>) with font size 64 and pixel size h/110.</summary>
        void Sign(string text, V3 pos, Rgba color, double pixelSize);

        /// <summary>Fixture with lights and bulbs.</summary>
        void Lamp(LampSpec lamp);
    }

    public enum ModelKind { Bench, Container }

    /// <summary>Fixture light source in fixture-local coordinates.</summary>
    public sealed class LampLight
    {
        public bool Spot;
        public Xf Local;
        public double Energy, Range, Angle, Attenuation, FogEnergy;
        public Rgba Color;
        public bool Shadow;
    }

    /// <summary>Emissive bulb box (<c>_bulb</c>).</summary>
    public sealed class LampBulb
    {
        public V3 Size;
        public Xf Local;
        public Rgba Color;
        public double Energy;
    }

    /// <summary>Street lamp, wall lamp or floodlight. Child order matches Godot (lights, bulbs, collision).</summary>
    public sealed class LampSpec
    {
        public string Name, Kind;
        public Xf Local;
        public bool Flood;
        public List<LampLight> Lights = new List<LampLight>();
        public List<LampBulb> Bulbs = new List<LampBulb>();
        public V3 ColliderSize;
    }

    /// <summary>Records all district output for tests and adapters that iterate over completed lists.</summary>
    public sealed class RecordingSink : IDistrictSink
    {
        public sealed class Item
        {
            public string Stage;
            public MeshKind Mesh;
            public MatKind Mat;
            public Xf Xf;
            public Rgba Color, Custom;
            public bool Shadow;
        }

        public sealed class Plane { public string Stage, Name; public double SizeX, SizeZ; public Xf Xf; public Rgba Tint; public int Kind; }
        public sealed class SolidItem : ISurface
        {
            public string Stage, Kind; public double X, Z, W, D, A, H, Y0;
            public string SurfaceMeta => DistrictCollision.SurfaceForSolidKind(Kind);
            public bool IsVehicle => false;
        }
        public sealed class CoverItem : ICover
        {
            public string Stage, Name; public double X, Z, W, H, D, A;
            public Vec3 Position => new Vec3((float)X, 0f, (float)Z);
            public float Radius => DistrictCollision.DefaultCoverRadius;
            public bool IsValid => true;
        }
        public sealed class ModelItem { public string Cover; public ModelKind Model; public V3 Pos; public double Yaw; }
        public sealed class SignItem { public string Text; public V3 Pos; public Rgba Color; public double PixelSize; }

        public string Stage = "";
        public readonly List<Item> Items = new List<Item>();
        public readonly List<Plane> Planes = new List<Plane>();
        public readonly List<SolidItem> Solids = new List<SolidItem>();
        public readonly List<CoverItem> Covers = new List<CoverItem>();
        /// <summary>Post-creation Z shifts in call order. <see cref="Covers"/> retains original arguments.</summary>
        public readonly List<KeyValuePair<string, double>> Moves = new List<KeyValuePair<string, double>>();
        public readonly List<ModelItem> Models = new List<ModelItem>();
        public readonly List<SignItem> Signs = new List<SignItem>();
        public readonly List<LampSpec> Lamps = new List<LampSpec>();

        public void BeginStage(string stage) { Stage = stage; }
        public void Instance(MeshKind mesh, MatKind mat, Xf xf, Rgba color, bool shadow, Rgba custom) =>
            Items.Add(new Item { Stage = Stage, Mesh = mesh, Mat = mat, Xf = xf, Color = color, Shadow = shadow, Custom = custom });
        public void GroundPlane(string name, double sizeX, double sizeZ, Xf xf, Rgba tint, int kind) =>
            Planes.Add(new Plane { Stage = Stage, Name = name, SizeX = sizeX, SizeZ = sizeZ, Xf = xf, Tint = tint, Kind = kind });
        public void Solid(string kind, double x, double z, double w, double d, double a, double h, double y0) =>
            Solids.Add(new SolidItem { Stage = Stage, Kind = kind, X = x, Z = z, W = w, D = d, A = a, H = h, Y0 = y0 });
        public void Cover(string name, double x, double z, double w, double h, double d, double a) =>
            Covers.Add(new CoverItem { Stage = Stage, Name = name, X = x, Z = z, W = w, H = h, D = d, A = a });
        public void CoverMovedZ(string name, double z) => Moves.Add(new KeyValuePair<string, double>(name, z));
        public void CoverModel(string cover, ModelKind model, V3 localPos, double yaw) =>
            Models.Add(new ModelItem { Cover = cover, Model = model, Pos = localPos, Yaw = yaw });
        public void Sign(string text, V3 pos, Rgba color, double pixelSize) =>
            Signs.Add(new SignItem { Text = text, Pos = pos, Color = color, PixelSize = pixelSize });
        public void Lamp(LampSpec lamp) => Lamps.Add(lamp);

        /// <summary>Cover position after the latest CoverMovedZ shifts (e.g. Stand).</summary>
        public Vec3 EffectiveCoverPosition(CoverItem cover)
        {
            double z = cover.Z;
            for (int i = 0; i < Moves.Count; i++)
                if (Moves[i].Key == cover.Name) z = Moves[i].Value;
            return new Vec3((float)cover.X, 0f, (float)z);
        }
    }
}
