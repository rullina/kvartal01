using System;
using System.Collections.Generic;
using UnityEngine;
using NumVec3 = System.Numerics.Vector3;

namespace Kvartal.Vehicles.Niva.UnityAdapters
{
    /// <summary>Base Niva node wrapper (<see cref="INivaPart"/>) for Unity <see cref="Transform"/>/<see cref="GameObject"/>.</summary>
    public class UnityNivaPart : INivaPart
    {
        public Transform Transform { get; }
        public Renderer Renderer { get; }

        public UnityNivaPart(Transform transform, Renderer renderer = null)
        {
            Transform = transform ?? throw new ArgumentNullException(nameof(transform));
            Renderer = renderer;
        }

        public Xf GlobalTransform => NivaAxes.GlobalXf(Transform);

        public bool Visible
        {
            get => Renderer != null ? Renderer.enabled : Transform.gameObject.activeSelf;
            set
            {
                if (Renderer != null) Renderer.enabled = value;
                else Transform.gameObject.SetActive(value);
            }
        }
    }

    /// <summary>
    /// One wrapper for panels, attachments and doors implements <see cref="IPanelPart"/>, <see cref="IMovablePart"/> and <see cref="IHingePart"/>.
    /// Share the instance across <see cref="NivaRig.Panels"/>, <see cref="NivaRig.Movables"/> and <see cref="NivaRig.Hinges"/>
    /// so a hidden detached bumper stops deforming.
    /// </summary>
    public sealed class UnityNivaPanelPart : UnityNivaPart, IPanelPart, IMovablePart, IHingePart
    {
        // Each mesh owns one upload buffer. Do not allocate a fresh copy of
        // the entire shell for each contact or repair. Unity copies setters.
        sealed class UploadBuffer
        {
            internal Mesh Mesh;
            internal Vector3[] Positions;
            internal Color32[] Colors;

            internal void Fit(int count)
            {
                if (Positions == null || Positions.Length != count) Positions = new Vector3[count];
                if (Colors == null || Colors.Length != count) Colors = new Color32[count];
            }
        }
        readonly Dictionary<int, UploadBuffer> _surfaceMeshes = new Dictionary<int, UploadBuffer>();
        public int UploadCount { get; private set; }

        public UnityNivaPanelPart(Transform transform, Renderer renderer = null)
            : base(transform, renderer)
        {
        }

        public void RegisterSurfaceMesh(int surfaceIndex, Mesh mesh)
        {
            if (mesh != null) _surfaceMeshes[surfaceIndex] = new UploadBuffer { Mesh = mesh };
        }

        internal void RegisterSurfaceMesh(int surfaceIndex, Mesh mesh, Vector3[] positions, Color32[] colors)
        {
            // These arrays are the CPU copies already read during setup.
            var buffer = new UploadBuffer { Mesh = mesh, Positions = positions, Colors = colors };
            buffer.Fit(positions.Length);
            _surfaceMeshes[surfaceIndex] = buffer;
        }

        public Xf LocalTransform
        {
            get => NivaAxes.LocalXf(Transform);
            set => NivaAxes.ApplyLocalXf(Transform, value);
        }

        public Basis LocalBasis
        {
            get => NivaAxes.BasisFromTransform(Transform, local: true);
            set => NivaAxes.ApplyLocalBasis(Transform, value);
        }

        public double RotationX => NivaAxes.RotationXRad(Transform);

        public void Upload(PanelSurface surface)
        {
            if (surface == null) return;
            UploadCount++;
            if (!_surfaceMeshes.TryGetValue(surface.Index, out var buffer) || buffer.Mesh == null) return;
            Mesh mesh = buffer.Mesh;

            int count = surface.Vertices.Length;
            buffer.Fit(count);
            var verts = buffer.Positions;
            var colors = buffer.Colors;
            int stride = surface.Stride;
            int offset = surface.ColorOffset;
            byte[] attrs = surface.Attributes;

            for (int i = 0; i < count; i++)
            {
                verts[i] = NivaAxes.ToUnity(surface.Vertices[i]);
                if (attrs != null && stride >= 4 && i * stride + offset + 3 < attrs.Length)
                {
                    int c = i * stride + offset;
                    colors[i] = new Color32(attrs[c], attrs[c + 1], attrs[c + 2], attrs[c + 3]);
                }
                else
                {
                    colors[i] = new Color32(255, 255, 255, 255);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }

    /// <summary>Niva glass wrapper (<see cref="IGlassPart"/>) switches between Original, Cracked and Laminated materials.</summary>
    public sealed class UnityNivaGlassPart : UnityNivaPart, IGlassPart
    {
        public Material OriginalMaterial { get; }
        public Material CrackedMaterial { get; }
        public Material LaminatedMaterial { get; }
        public GlassLook CurrentLook { get; private set; } = GlassLook.Original;

        public UnityNivaGlassPart(Transform transform, Renderer renderer, Material original, Material cracked, Material laminated)
            : base(transform, renderer)
        {
            OriginalMaterial = original;
            CrackedMaterial = cracked;
            LaminatedMaterial = laminated;
        }

        public NumVec3 GlobalCenter => Renderer != null
            ? NivaAxes.ToGodot(Renderer.bounds.center)
            : NivaAxes.ToGodot(Transform.position);

        public void SetLook(GlassLook look)
        {
            CurrentLook = look;
            if (Renderer == null) return;
            switch (look)
            {
                case GlassLook.Cracked:
                    if (CrackedMaterial != null) Renderer.sharedMaterial = CrackedMaterial;
                    break;
                case GlassLook.Laminated:
                    if (LaminatedMaterial != null) Renderer.sharedMaterial = LaminatedMaterial;
                    break;
                default:
                    if (OriginalMaterial != null) Renderer.sharedMaterial = OriginalMaterial;
                    break;
            }
        }
    }

    /// <summary>Wraps a part that follows a panel dent (headlight, taillight or license plate).</summary>
    public sealed class UnityNivaMountPart : IMountPart
    {
        public string Name { get; }
        public Transform Transform { get; }

        public UnityNivaMountPart(string name, Transform transform)
        {
            Name = name ?? "";
            Transform = transform ?? throw new ArgumentNullException(nameof(transform));
        }

        public NumVec3 Position
        {
            get => NivaAxes.ToGodot(Transform.localPosition);
            set => Transform.localPosition = NivaAxes.ToUnity(value);
        }
    }

    /// <summary>Builds <see cref="PanelSetup"/> and <see cref="NivaRig"/> from a Unity node hierarchy.</summary>
    public static class UnityNivaRigHelper
    {
        public static PanelSetup BuildPanelSetup(string name, UnityNivaPanelPart part, Xf shellGlobal, params (int Index, string MaterialName, Mesh Mesh)[] surfaces)
        {
            var setup = new PanelSetup { Name = name, Part = part };
            Xf panelGlobal = part.GlobalTransform;
            Xf toShell = shellGlobal.AffineInverse() * panelGlobal;

            bool hasBounds = false;
            NumVec3 lo = NumVec3.Zero, hi = NumVec3.Zero;

            for (int s = 0; s < surfaces.Length; s++)
            {
                var (index, matName, mesh) = surfaces[s];
                if (mesh == null) continue;
                Vector3[] uVerts = mesh.vertices;
                if (uVerts == null || uVerts.Length == 0) continue;

                var rest = new NumVec3[uVerts.Length];
                Color32[] uColors = mesh.colors32;
                var attrs = new byte[uVerts.Length * 4];

                for (int i = 0; i < uVerts.Length; i++)
                {
                    NumVec3 g = NivaAxes.ToGodot(uVerts[i]);
                    rest[i] = g;
                    if (!hasBounds) { lo = hi = g; hasBounds = true; }
                    else
                    {
                        lo = new NumVec3(Math.Min(lo.X, g.X), Math.Min(lo.Y, g.Y), Math.Min(lo.Z, g.Z));
                        hi = new NumVec3(Math.Max(hi.X, g.X), Math.Max(hi.Y, g.Y), Math.Max(hi.Z, g.Z));
                    }

                    int c = i * 4;
                    if (uColors != null && i < uColors.Length)
                    {
                        attrs[c] = uColors[i].r;
                        attrs[c + 1] = uColors[i].g;
                        attrs[c + 2] = uColors[i].b;
                        attrs[c + 3] = uColors[i].a;
                    }
                    else
                    {
                        attrs[c] = attrs[c + 1] = attrs[c + 2] = attrs[c + 3] = 255;
                    }
                }

                PanelSurface built = PanelSurface.Build(name, index, matName ?? "", rest, attrs, stride: 4, colorOffset: 0, toShell);
                if (built != null)
                {
                    setup.Surfaces.Add(built);
                    part.RegisterSurfaceMesh(index, mesh, uVerts, uColors);
                }
            }

            setup.Bounds = hasBounds ? new Aabb(lo, hi - lo) : new Aabb(NumVec3.Zero, NumVec3.Zero);
            return setup;
        }

        /// <summary>
        /// Builds <see cref="NivaRig"/> from nodes indexed by name (e.g. the niva_v2.glb hierarchy).
        /// Includes deformable panels, detachable parts and hinges sharing <see cref="UnityNivaPanelPart"/>, glass and headlight lenses.
        /// </summary>
        public static NivaRig AutoBindFromMap(
            IDictionary<string, Transform> nodesByName,
            Xf shellGlobal,
            Func<string, Transform, (int Index, string MaterialName, Mesh Mesh)[]> surfaceProvider = null,
            Func<Transform, Renderer> rendererProvider = null,
            Material glassOriginal = null,
            Material glassCracked = null,
            Material glassLaminated = null)
        {
            if (nodesByName == null) throw new ArgumentNullException(nameof(nodesByName));
            var rig = new NivaRig();
            var sharedPanels = new Dictionary<string, UnityNivaPanelPart>();

            UnityNivaPanelPart GetOrCreatePanel(string name, Transform tr)
            {
                if (!sharedPanels.TryGetValue(name, out UnityNivaPanelPart part))
                {
                    Renderer ren = rendererProvider != null ? rendererProvider(tr) : tr.gameObject.GetComponent<Renderer>();
                    part = new UnityNivaPanelPart(tr, ren);
                    sharedPanels[name] = part;
                }
                return part;
            }

            foreach (string name in NivaDamage.DeformableNames)
            {
                if (!nodesByName.TryGetValue(name, out Transform tr) || tr == null) continue;
                UnityNivaPanelPart part = GetOrCreatePanel(name, tr);
                var surfaces = surfaceProvider != null ? surfaceProvider(name, tr) : null;
                if (surfaces != null && surfaces.Length > 0)
                    rig.Panels.Add(BuildPanelSetup(name, part, shellGlobal, surfaces));
            }

            foreach (string name in NivaDamage.DetachableNames)
            {
                if (!nodesByName.TryGetValue(name, out Transform tr) || tr == null) continue;
                rig.Movables[name] = GetOrCreatePanel(name, tr);
            }

            foreach (string name in NivaDamage.HingeNames)
            {
                if (!nodesByName.TryGetValue(name, out Transform tr) || tr == null) continue;
                rig.Hinges[name] = GetOrCreatePanel(name, tr);
            }

            foreach (string name in NivaDamage.GlassNames)
            {
                if (!nodesByName.TryGetValue(name, out Transform tr) || tr == null) continue;
                Renderer ren = rendererProvider != null ? rendererProvider(tr) : tr.gameObject.GetComponent<Renderer>();
                rig.Glass[name] = new UnityNivaGlassPart(tr, ren, glassOriginal, glassCracked, glassLaminated);
            }

            foreach (string name in NivaDamage.LensNames)
            {
                if (!nodesByName.TryGetValue(name, out Transform tr) || tr == null) continue;
                Renderer ren = rendererProvider != null ? rendererProvider(tr) : tr.gameObject.GetComponent<Renderer>();
                rig.Lenses[name] = new UnityNivaPart(tr, ren);
            }

            return rig;
        }
    }
}
