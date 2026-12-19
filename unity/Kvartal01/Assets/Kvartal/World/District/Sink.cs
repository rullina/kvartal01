using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.World.District
{
    /// <summary>Слои и радиус укрытий района по scripts/district/district.gd и police_ai.gd.</summary>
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

    /// <summary>Какой общий меш использует экземпляр (в Godot — поля <c>*_mesh</c> района).</summary>
    public enum MeshKind { Box, Cyl, Orb, Ball, Card }

    /// <summary>Какой материал (в Godot — поля <c>mat_*</c> района). Листва: <c>Leaf</c> шарики, <c>LeafBroad</c>/<c>LeafBirch</c> листовые карты.</summary>
    public enum MatKind { City, Metal, Leaf, LeafBroad, LeafBirch, Bark }

    /// <summary>Что кладёт в Unity-мир построитель района. В Unity его реализует адаптер (MultiMesh, коллайдеры, префабы).</summary>
    public interface IDistrictSink
    {
        /// <summary>Начало этапа: имя из <see cref="DistrictStages.Order"/>.</summary>
        void BeginStage(string stage);

        /// <summary>Один экземпляр в пакет (<c>Batcher.add</c>): единичный меш, материал, трансформ, цвет, тень, custom data шейдера.</summary>
        void Instance(MeshKind mesh, MatKind mat, Xf xf, Rgba color, bool shadow, Rgba custom);

        /// <summary>Плоскость земли (<c>PlaneMesh</c> размером в метрах). <paramref name="kind"/>: тип покрытия в шейдере земли; −1 для дорожки стадиона.</summary>
        void GroundPlane(string name, double sizeX, double sizeZ, Xf xf, Rgba tint, int kind);

        /// <summary>Коробка коллизии (<c>solid</c>): центр по высоте y0 + h/2, поворот −a вокруг Y.</summary>
        void Solid(string kind, double x, double z, double w, double d, double a, double h, double y0);

        /// <summary>Укрытие (<c>cover_body</c>): ширина w, высота h, глубина d; позиция по земле, поворот −a.</summary>
        void Cover(string name, double x, double z, double w, double h, double d, double a);

        /// <summary>Укрытие сдвинули по Z после создания (<c>cb.position.z = …</c>).</summary>
        void CoverMovedZ(string name, double z);

        /// <summary>Готовая модель внутри укрытия: скамейка Poly Haven или контейнер, который адаптер масштабирует под габарит.</summary>
        void CoverModel(string cover, ModelKind model, V3 localPos, double yaw);

        /// <summary>Надпись (<c>Label3D</c>): шрифт 64, размер пикселя h/110.</summary>
        void Sign(string text, V3 pos, Rgba color, double pixelSize);

        /// <summary>Фонарь с огнями и лампочками.</summary>
        void Lamp(LampSpec lamp);
    }

    public enum ModelKind { Bench, Container }

    /// <summary>Источник света фонаря. Координаты локальные, относительно фонаря.</summary>
    public sealed class LampLight
    {
        public bool Spot;
        public Xf Local;
        public double Energy, Range, Angle, Attenuation, FogEnergy;
        public Rgba Color;
        public bool Shadow;
    }

    /// <summary>Светящийся ящик фонаря (<c>_bulb</c>).</summary>
    public sealed class LampBulb
    {
        public V3 Size;
        public Xf Local;
        public Rgba Color;
        public double Energy;
    }

    /// <summary>Фонарь: уличный, настенный или прожектор. Порядок детей как в Godot: огни, лампочки, коллизия.</summary>
    public sealed class LampSpec
    {
        public string Name, Kind;
        public Xf Local;
        public bool Flood;
        public List<LampLight> Lights = new List<LampLight>();
        public List<LampBulb> Bulbs = new List<LampBulb>();
        public V3 ColliderSize;
    }

    /// <summary>Запоминает всё, что построил район: для тестов и для адаптера, которому проще перебрать готовые списки.</summary>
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
        /// <summary>Сдвиги укрытий по Z после создания, в порядке вызова (<see cref="Covers"/> хранит исходные аргументы).</summary>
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

        /// <summary>Эффективная позиция укрытия с учётом последних сдвигов CoverMovedZ (например, Stand).</summary>
        public Vec3 EffectiveCoverPosition(CoverItem cover)
        {
            double z = cover.Z;
            for (int i = 0; i < Moves.Count; i++)
                if (Moves[i].Key == cover.Name) z = Moves[i].Value;
            return new Vec3((float)cover.X, 0f, (float)z);
        }
    }
}
