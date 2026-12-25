using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Vehicles.Niva
{
    public enum GlassState { Good = 0, Cracked = 1, HeavilyCracked = 2, Broken = 3 }

    /// <summary>Glass material variant (original, spiderweb cracks or laminated windshield).</summary>
    public enum GlassLook { Original = 0, Cracked = 1, Laminated = 2 }

    /// <summary>Model node read and modified by damage logic. The Unity host provides the actual Transform and Renderer.</summary>
    public interface INivaPart
    {
        /// <summary>World-space node transform (global_transform).</summary>
        Xf GlobalTransform { get; }
        bool Visible { get; set; }
    }

    /// <summary>Body panel with a dynamic mesh. The host uploads changed vertices to the mesh.</summary>
    public interface IPanelPart : INivaPart
    {
        void Upload(PanelSurface surface);
    }

    public interface IGlassPart : INivaPart
    {
        /// <summary>World-space center of the glass mesh bounds (global_transform * aabb.get_center()).</summary>
        Vector3 GlobalCenter { get; }
        void SetLook(GlassLook look);
    }

    /// <summary>Mirror or bumper. LocalTransform is relative to the parent.</summary>
    public interface IMovablePart : INivaPart
    {
        Xf LocalTransform { get; set; }
    }

    /// <summary>Hinged door or tailgate.</summary>
    public interface IHingePart : INivaPart
    {
        /// <summary>Local node basis (node.basis).</summary>
        Basis LocalBasis { get; set; }
        /// <summary>Node rotation around X (node.rotation.x). Leave the open tailgate alone.</summary>
        double RotationX { get; }
    }

    /// <summary>A headlight, taillight or license plate that follows a panel dent.</summary>
    public interface IMountPart
    {
        string Name { get; }
        /// <summary>Position relative to the parent.</summary>
        Vector3 Position { get; set; }
    }

    /// <summary>Host supplies mass and body transform and ejects debris and glass shards.</summary>
    public interface INivaHost
    {
        /// <summary>Chassis mass in kg.</summary>
        double Mass { get; }
        /// <summary>Shell node's global_transform.</summary>
        Xf ShellGlobal { get; }
        /// <summary>Spawns a detached part as a rigid body with a mesh copy. Plates follow bumpers. Returns a release handle or null.</summary>
        object SpawnDebris(string part, Xf world, Vector3 normal, double severity, double mass);
        void FreeDebris(object handle);
        /// <summary>Shards from shattered glass.</summary>
        void SpawnGlassShards(Vector3 world);
    }

    /// <summary>Receives mount bindings for dents (visual_rig in Godot).</summary>
    public interface IMountSink
    {
        void UpdateMounts(string panel, int surface, Vector3[] vertices);
        void ResetMounts();
    }

    /// <summary>
    /// One metal panel surface. Rest holds original vertices and Vertices holds working copies.
    /// Attributes stores Stride bytes per vertex, with RGBA8 color at ColorOffset followed by UV.
    /// The model changes only RGB to simulate paint wear.
    /// </summary>
    public sealed class PanelSurface
    {
        public string Panel;
        public int Index;
        public Vector3[] Rest;
        public Vector3[] Vertices;
        /// <summary>Nose weighting for the grille and front chassis. Null gives every vertex weight 1.</summary>
        public float[] FrontWeights;
        public byte[] Attributes;
        public byte[] OriginalAttributes;
        public int Stride;
        public int ColorOffset;

        /// <summary>
        /// Builds the surface or returns null for non-deformable materials (glass, interior, tires).
        /// toShell = Shell.global.affine_inverse() * panel.global. If mesh colors are absent, the host fills them with white (255) before calling.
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

    /// <summary>Body panel node, mesh bounds and metal surfaces.</summary>
    public sealed class PanelSetup
    {
        public string Name;
        public IPanelPart Part;
        public Aabb Bounds;
        public List<PanelSurface> Surfaces = new List<PanelSurface>();
    }

    /// <summary>Parts the host found by name on the model. Missing parts are omitted.</summary>
    public sealed class NivaRig
    {
        public List<PanelSetup> Panels = new List<PanelSetup>();
        public Dictionary<string, IGlassPart> Glass = new Dictionary<string, IGlassPart>();
        public Dictionary<string, IMovablePart> Movables = new Dictionary<string, IMovablePart>();
        public Dictionary<string, IHingePart> Hinges = new Dictionary<string, IHingePart>();
        public Dictionary<string, INivaPart> Lenses = new Dictionary<string, INivaPart>();
    }

    /// <summary>Result of one impact, as returned by apply_impact.</summary>
    public sealed class ImpactResult
    {
        public int DeformedMeshes;
        public double MaxDent;
        public int GlassChanges;
        public List<string> Detached = new List<string>();
        public double TotalDamage;
    }
}
