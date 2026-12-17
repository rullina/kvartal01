using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Vehicles.Niva
{
    /// <summary>
    /// Крепление детали к вмятине панели (DamageMount из niva_visual.gd): фара, фонарь и номер едут вместе с ближайшими вершинами.
    /// Четыре ближайшие вершины панели, веса обратно пропорциональны квадрату расстояния до якоря.
    /// </summary>
    public sealed class DamageMount
    {
        public const int MountNeighbors = 4;

        public string PanelName;
        public int Surface;
        public int[] Indices = new int[0];
        public float[] Weights = new float[0];
        public Vector3[] OriginalVertices = new Vector3[0];
        public IMountPart[] Parts;
        public Vector3[] OriginalPositions;
        public Basis PanelToParent;

        /// <summary>Поверхность исходного меша панели для привязки: индекс, имя материала и вершины.</summary>
        public sealed class BindSurface
        {
            public int Index;
            public string Material;
            public Vector3[] Vertices;
        }

        /// <summary>
        /// _bind_damage_mount: якорь — положение первой детали в осях панели. Для всех панелей, кроме FrontBumper, берутся
        /// только поверхности с «bodyshell» в имени материала. Возвращает null, если подходящих вершин нет.
        /// panelToParent — parent.global_basis.inverse() * panel.global_basis.
        /// </summary>
        public static DamageMount Bind(string panelName, Vector3 anchor, IList<BindSurface> surfaces, IMountPart[] parts, Basis panelToParent)
        {
            var mount = new DamageMount { PanelName = panelName };
            double best = double.PositiveInfinity;
            foreach (BindSurface s in surfaces)
            {
                if (panelName != "FrontBumper" && (string.IsNullOrEmpty(s.Material) || s.Material.ToLowerInvariant().IndexOf("bodyshell", StringComparison.Ordinal) < 0))
                    continue;
                var distances = new float[MountNeighbors];
                var indices = new int[MountNeighbors];
                for (int k = 0; k < MountNeighbors; k++) { distances[k] = float.PositiveInfinity; indices[k] = -1; }
                for (int v = 0; v < s.Vertices.Length; v++)
                {
                    float distance = G.DistanceSquared(anchor, s.Vertices[v]);
                    if (distance >= distances[MountNeighbors - 1]) continue;
                    for (int slot = 0; slot < MountNeighbors; slot++)
                    {
                        if (distance >= distances[slot]) continue;
                        for (int tail = MountNeighbors - 1; tail > slot; tail--)
                        {
                            distances[tail] = distances[tail - 1];
                            indices[tail] = indices[tail - 1];
                        }
                        distances[slot] = distance;
                        indices[slot] = v;
                        break;
                    }
                }
                if (distances[0] >= best) continue;
                best = distances[0];
                mount.Surface = s.Index;
                var idx = new List<int>();
                var weights = new List<float>();
                var orig = new List<Vector3>();
                double sum = 0.0;
                for (int k = 0; k < indices.Length; k++)
                {
                    if (indices[k] < 0) break;
                    double weight = 1.0 / Math.Max(0.0016, distances[k]);
                    sum += weight;
                    idx.Add(indices[k]);
                    weights.Add((float)weight);
                    orig.Add(s.Vertices[indices[k]]);
                }
                for (int k = 0; k < weights.Count; k++) weights[k] = (float)(weights[k] / sum);
                mount.Indices = idx.ToArray();
                mount.Weights = weights.ToArray();
                mount.OriginalVertices = orig.ToArray();
            }
            if (mount.Indices.Length == 0) return null;
            mount.Parts = parts;
            mount.OriginalPositions = new Vector3[parts.Length];
            for (int i = 0; i < parts.Length; i++) mount.OriginalPositions[i] = parts[i].Position;
            mount.PanelToParent = panelToParent;
            return mount;
        }

        /// <summary>update_damage_mounts для одной привязки: сдвиг деталей по смещению четырёх вершин.</summary>
        public void Update(Vector3[] vertices)
        {
            Vector3 offset = Vector3.Zero;
            for (int i = 0; i < Indices.Length; i++)
                offset += G.Mul(vertices[Indices[i]] - OriginalVertices[i], Weights[i]);
            Vector3 local = PanelToParent.Xform(offset);
            for (int i = 0; i < Parts.Length; i++) Parts[i].Position = OriginalPositions[i] + local;
        }

        public void Reset()
        {
            for (int i = 0; i < Parts.Length; i++) Parts[i].Position = OriginalPositions[i];
        }
    }

    /// <summary>Набор креплений: то, что у Godot делает visual_rig.update_damage_mounts и reset_damage_mounts.</summary>
    public sealed class MountSet : IMountSink
    {
        public readonly List<DamageMount> Mounts = new List<DamageMount>();

        public void Add(DamageMount mount) { if (mount != null) Mounts.Add(mount); }

        public void UpdateMounts(string panel, int surface, Vector3[] vertices)
        {
            foreach (DamageMount m in Mounts)
                if (m.PanelName == panel && m.Surface == surface) m.Update(vertices);
        }

        public void ResetMounts()
        {
            foreach (DamageMount m in Mounts) m.Reset();
        }
    }
}
