// World export v2 model (docs/unity/export-format.md). Pure C# without UnityEngine.
// Stores all data in Godot coordinates. Conv converts to Unity.
using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.World
{
    /// <summary>Godot pose with origin O and basis columns X, Y, Z (12 values as stored).</summary>
    public struct Pose
    {
        public double Ox, Oy, Oz, Xx, Xy, Xz, Yx, Yy, Yz, Zx, Zy, Zz;

        public static readonly Pose Identity = new Pose { Xx = 1, Yy = 1, Zz = 1 };

        /// <summary>Pose origin in core (Godot) axes as Kvartal.Contracts.Vec3.</summary>
        public Vec3 OriginContract => new Vec3((float)Ox, (float)Oy, (float)Oz);

        public static Pose From(double[] a)
        {
            if (a == null || a.Length < 12) return Identity;
            return new Pose
            {
                Ox = a[0], Oy = a[1], Oz = a[2],
                Xx = a[3], Xy = a[4], Xz = a[5],
                Yx = a[6], Yy = a[7], Yz = a[8],
                Zx = a[9], Zy = a[10], Zz = a[11]
            };
        }

        /// <summary>this * b applies b first, then this.</summary>
        public Pose Mul(Pose b)
        {
            // Multiply the basis of this by the columns of b. Rows of this are (Xx,Yx,Zx), (Xy,Yy,Zy), (Xz,Yz,Zz).
            Pose r;
            r.Xx = Xx * b.Xx + Yx * b.Xy + Zx * b.Xz; r.Xy = Xy * b.Xx + Yy * b.Xy + Zy * b.Xz; r.Xz = Xz * b.Xx + Yz * b.Xy + Zz * b.Xz;
            r.Yx = Xx * b.Yx + Yx * b.Yy + Zx * b.Yz; r.Yy = Xy * b.Yx + Yy * b.Yy + Zy * b.Yz; r.Yz = Xz * b.Yx + Yz * b.Yy + Zz * b.Yz;
            r.Zx = Xx * b.Zx + Yx * b.Zy + Zx * b.Zz; r.Zy = Xy * b.Zx + Yy * b.Zy + Zy * b.Zz; r.Zz = Xz * b.Zx + Yz * b.Zy + Zz * b.Zz;
            r.Ox = Ox + Xx * b.Ox + Yx * b.Oy + Zx * b.Oz;
            r.Oy = Oy + Xy * b.Ox + Yy * b.Oy + Zy * b.Oz;
            r.Oz = Oz + Xz * b.Ox + Yz * b.Oy + Zz * b.Oz;
            return r;
        }
    }

    public sealed class PartInfo
    {
        public string File;
        public long Bytes;
        public string Sha256;
    }

    public sealed class SurfaceInfo
    {
        public int Vertices, Indices;
        public long Offset;
    }

    public sealed class MeshRec
    {
        public int Id, Part;
        public SurfaceInfo[] Surfaces;
        public int[] Mats;
        public double[] Aabb;
    }

    public sealed class MaterialRec
    {
        public int Id;
        public string Type;                 // standard | shader | unknown:...
        // standard
        public float[] Albedo = { 1, 1, 1, 1 };
        public string AlbedoTex = "", NormalTex = "", RoughTex = "", MetalTex = "", EmissionTex = "";
        public float Rough = 1, Metal, Specular = 0.5f;
        public bool EmissionOn, Unshaded, VertexColorAlbedo;
        public float[] Emission = { 0, 0, 0, 1 };
        public float EmissionEnergy = 1;
        public int Transparency, Cull, Shading;
        public float[] UvScale = { 1, 1, 1 };
        public float[] UvOffset = { 0, 0, 0 };
        // shader
        public string Shader = "";
        public Dictionary<string, object> Params = new Dictionary<string, object>();
        public string[] InstanceUniforms = new string[0];
        public int RenderPriority;
    }

    public sealed class NodeRec
    {
        public string Kind;                 // mesh | multimesh
        public string Scope, Path;
        public int Mesh;
        public int[] Mats;
        public Pose Pose;
        public bool Shadow, Visible;
        public double VisBegin, VisEnd;
        public int Layers;
        public string[] Groups;
        public Dictionary<string, object> Meta, InstParams;
        // multimesh
        public int Count, InstPart;
        public long InstOffset;
        public bool UseColor, UseCustom;
    }

    public sealed class ShapeRec
    {
        public string Type;                 // box sphere capsule cylinder convex trimesh plane
        public Pose Pose, Local;
        public bool Disabled;
        public float[] Size;                // box
        public float Radius, Height;        // sphere capsule cylinder
        public float[] Points;              // consecutive x,y,z for convex shapes
        public int Mesh = -1;               // trimesh
        public float[] Normal;              // plane
        public float D;
    }

    public sealed class BodyRec : ISurface
    {
        public string Scope, Path, Type;    // static rigid character animatable area bone
        public Pose Pose;
        public int Layer, Mask;
        public bool Enabled, Visible, Frozen;
        public float Mass;
        public string[] Groups;
        public Dictionary<string, object> Meta;
        public ShapeRec[] Shapes;

        public int UnityLayer => Conv.UnityLayer(Layer);
        public int UnityMask => Conv.UnityLayerMask(Mask);

        string ISurface.SurfaceMeta => Meta != null && Meta.TryGetValue("surface", out object v) && v is string s && s.Length > 0 ? s : null;
        bool ISurface.IsVehicle => Groups != null && Array.IndexOf(Groups, "vehicle") >= 0;
    }

    public sealed class LightRec
    {
        public string Scope, Path, Type;    // omni spot directional
        public Pose Pose;
        public float[] Color;
        public float Energy, Indirect, Range, Attenuation, Angle, AngleAttenuation, VolFog;
        public bool Shadow, Visible;
        public int CullMask, Bake;
        public string[] Groups;
        public Dictionary<string, object> Meta;
    }

    public sealed class MarkerRec : IPositionSource
    {
        public string Scope, Name, Path;
        public Pose Pose;
        public string[] Groups;
        public Dictionary<string, object> Meta;

        Vec3 IPositionSource.Position => Pose.OriginContract;
        bool IPositionSource.IsValid => true;
    }

    public sealed class LabelRec
    {
        public string Scope, Path, Text;
        public Pose Pose;
        public int Font, Outline;
        public float Pixel;
        public float[] Color;
        public bool Shaded, Visible;
    }

    public sealed class GradientRec
    {
        public int Width, Height, Fill, Repeat, Interpolation;
        public float[] From, To, Offsets;
        public float[][] Colors;
    }

    public sealed class AssetRec
    {
        public string Path, Sha256;
        public long Bytes;
    }

    public sealed class WorldDoc
    {
        public int Version, VertexStride, InstFloats;
        public string Scope, Source;
        public double SkyK;
        public PartInfo[] PartsMesh, PartsInst;
        public MaterialRec[] Materials;
        public MeshRec[] Meshes;
        public NodeRec[] Nodes;
        public BodyRec[] Bodies;
        public LightRec[] Lights;
        public MarkerRec[] Markers;
        public LabelRec[] Labels;
        public AssetRec[] Assets;
        public string[] Embedded;
        public GradientRec[] Gradients;
        public int FogVolumes, ParticleEffects, Environments;
        public Dictionary<string, object> Unsupported;
    }
}
