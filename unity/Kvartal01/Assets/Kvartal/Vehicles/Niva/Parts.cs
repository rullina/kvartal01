using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Vehicles.Niva
{
    public enum GlassState { Good = 0, Cracked = 1, HeavilyCracked = 2, Broken = 3 }

    /// <summary>Какой материал стоит на стекле: исходный, паутина трещин или триплекс лобового.</summary>
    public enum GlassLook { Original = 0, Cracked = 1, Laminated = 2 }

    /// <summary>Узел модели, который читает и меняет повреждение. Хост (Unity) отдаёт настоящие Transform и Renderer.</summary>
    public interface INivaPart
    {
        /// <summary>Положение узла в мире (global_transform).</summary>
        Xf GlobalTransform { get; }
        bool Visible { get; set; }
    }

    /// <summary>Панель кузова с динамическим мешем. После изменения вершин хост заливает их в меш.</summary>
    public interface IPanelPart : INivaPart
    {
        void Upload(PanelSurface surface);
    }

    public interface IGlassPart : INivaPart
    {
        /// <summary>Центр бокса меша стекла в мире (global_transform * aabb.get_center()).</summary>
        Vector3 GlobalCenter { get; }
        void SetLook(GlassLook look);
    }

    /// <summary>Навесная деталь: зеркало или бампер. LocalTransform — transform узла относительно родителя.</summary>
    public interface IMovablePart : INivaPart
    {
        Xf LocalTransform { get; set; }
    }

    /// <summary>Дверь или крышка багажника на петлях.</summary>
    public interface IHingePart : INivaPart
    {
        /// <summary>Локальный базис узла (node.basis).</summary>
        Basis LocalBasis { get; set; }
        /// <summary>Поворот узла вокруг X (node.rotation.x): открытый багажник не трогаем.</summary>
        double RotationX { get; }
    }

    /// <summary>Деталь, которая едет вместе с вмятиной панели: фара, фонарь, номер.</summary>
    public interface IMountPart
    {
        string Name { get; }
        /// <summary>Положение относительно родителя.</summary>
        Vector3 Position { get; set; }
    }

    /// <summary>Что модели нужно от хоста: масса, положение кузова, выброс обломков и осколков.</summary>
    public interface INivaHost
    {
        /// <summary>Масса шасси в кг.</summary>
        double Mass { get; }
        /// <summary>global_transform узла Shell.</summary>
        Xf ShellGlobal { get; }
        /// <summary>Создать обломок отлетевшей детали (RigidBody с копией меша, номер переезжает вместе с бампером). Возвращает ручку для освобождения или null.</summary>
        object SpawnDebris(string part, Xf world, Vector3 normal, double severity, double mass);
        void FreeDebris(object handle);
        /// <summary>Осколки выбитого стекла.</summary>
        void SpawnGlassShards(Vector3 world);
    }

    /// <summary>Приёмник для привязок креплений к вмятинам (у Godot это visual_rig).</summary>
    public interface IMountSink
    {
        void UpdateMounts(string panel, int surface, Vector3[] vertices);
        void ResetMounts();
    }

    /// <summary>
    /// Одна металлическая поверхность панели. Rest — исходные вершины, Vertices — рабочие.
    /// Attributes — буфер атрибутов меша: в нём подряд (Stride байт на вершину) идут цвет RGBA8 (со смещения ColorOffset) и UV.
    /// Модель меняет только RGB цвета: потёртость краски.
    /// </summary>
    public sealed class PanelSurface
    {
        public string Panel;
        public int Index;
        public Vector3[] Rest;
        public Vector3[] Vertices;
        /// <summary>Вес по носу для решётки и передней части шасси; null — все вершины с весом 1.</summary>
        public float[] FrontWeights;
        public byte[] Attributes;
        public byte[] OriginalAttributes;
        public int Stride;
        public int ColorOffset;

        /// <summary>
        /// Собирает поверхность или возвращает null, если металл не деформируется (стекло, салон, шины).
        /// toShell — Shell.global.affine_inverse() * panel.global. Если у меша не было цветов, хост сам заполняет их белым (255) до вызова.
        /// </summary>
        public static PanelSurface Build(string panel, int index, string material, Vector3[] rest, byte[] attributes, int stride, int colorOffset, Xf toShell)
        {
            bool frontSupport = panel == "ShellFrame" && (material == "niva_accessories" || material == "niva_chassis");
            bool metal = panel.EndsWith("Bumper", StringComparison.Ordinal) || material == "niva_bodyshell" || frontSupport;
            if (!metal) return null;
            float[] weights = null;
            if (frontSupport)
            {
                weights = new float[rest.Length];
                for (int i = 0; i < rest.Length; i++)
                {
                    double z = toShell.Xform(rest[i]).Z;
                    weights[i] = (float)(1.0 - G.Smoothstep(NivaDamage.FrontDentFullZ, NivaDamage.FrontDentEndZ, z));
                }
            }
            return new PanelSurface
            {
                Panel = panel,
                Index = index,
                Rest = rest,
                Vertices = (Vector3[])rest.Clone(),
                FrontWeights = weights,
                Attributes = attributes,
                OriginalAttributes = (byte[])attributes.Clone(),
                Stride = stride,
                ColorOffset = colorOffset,
            };
        }
    }

    /// <summary>Панель кузова: узел, бокс меша и металлические поверхности.</summary>
    public sealed class PanelSetup
    {
        public string Name;
        public IPanelPart Part;
        public Aabb Bounds;
        public List<PanelSurface> Surfaces = new List<PanelSurface>();
    }

    /// <summary>Всё, что хост нашёл на модели по именам. Отсутствующие детали просто не добавляются.</summary>
    public sealed class NivaRig
    {
        public List<PanelSetup> Panels = new List<PanelSetup>();
        public Dictionary<string, IGlassPart> Glass = new Dictionary<string, IGlassPart>();
        public Dictionary<string, IMovablePart> Movables = new Dictionary<string, IMovablePart>();
        public Dictionary<string, IHingePart> Hinges = new Dictionary<string, IHingePart>();
        public Dictionary<string, INivaPart> Lenses = new Dictionary<string, INivaPart>();
    }

    /// <summary>Итог одного удара (то, что возвращает apply_impact).</summary>
    public sealed class ImpactResult
    {
        public int DeformedMeshes;
        public double MaxDent;
        public int GlassChanges;
        public List<string> Detached = new List<string>();
        public double TotalDamage;
    }
}
