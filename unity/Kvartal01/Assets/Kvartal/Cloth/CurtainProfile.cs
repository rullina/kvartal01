using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Cloth
{
    [Serializable]
    public sealed class CurtainProfile : IPositionSource
    {
        public int version;
        public string id;
        public float[] windowCenterGodotMeters;
        public float windowWidthMeters;
        public float windowHeightMeters;
        public float[] panelCenterGodotMeters;
        public float widthMeters;
        public float heightMeters;
        public int verticesAcross;
        public int verticesDown;
        public bool pinTopEdge;
        public bool doubleSided;
        public bool castShadows;
        public float[] tintRgb;
        public float pleatFrequencyRadians;
        public float pleatDepthMeters;
        public float sheerness;
        public float phase01;
        public float windStrength;

        /// <summary>Window center in core coordinates (Godot, m).</summary>
        public Vec3 WindowCenterContract => ToVec3(windowCenterGodotMeters);

        /// <summary>Curtain panel center in core coordinates (Godot, m).</summary>
        public Vec3 PanelCenterContract => ToVec3(panelCenterGodotMeters);

        /// <summary>Fabric RGB color as a Vec3 (0..1).</summary>
        public Vec3 TintContract => ToVec3(tintRgb);

        /// <summary>Window center in Unity coordinates (negate Z as in Kvartal.Contracts.UnityAxes).</summary>
        public Vec3 WindowCenterUnityAxes => FlipZ(WindowCenterContract);

        /// <summary>Curtain panel center in Unity coordinates (negate Z as in Kvartal.Contracts.UnityAxes).</summary>
        public Vec3 PanelCenterUnityAxes => FlipZ(PanelCenterContract);

        Vec3 IPositionSource.Position => PanelCenterContract;
        bool IPositionSource.IsValid => panelCenterGodotMeters != null && panelCenterGodotMeters.Length == 3;

        /// <summary>Validate the profile. An empty list means valid data.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (version <= 0) errors.Add("version must be positive");
            if (string.IsNullOrEmpty(id)) errors.Add("id missing");
            if (windowCenterGodotMeters == null || windowCenterGodotMeters.Length != 3) errors.Add("windowCenterGodotMeters must have 3 components");
            if (panelCenterGodotMeters == null || panelCenterGodotMeters.Length != 3) errors.Add("panelCenterGodotMeters must have 3 components");
            if (tintRgb == null || tintRgb.Length != 3)
            {
                errors.Add("tintRgb must have 3 components");
            }
            else
            {
                for (int i = 0; i < 3; i++)
                    if (float.IsNaN(tintRgb[i]) || tintRgb[i] < 0f || tintRgb[i] > 1f)
                        errors.Add("tintRgb[" + i + "] out of [0, 1]");
            }
            if (windowWidthMeters <= 0f || windowHeightMeters <= 0f) errors.Add("window size must be positive");
            if (widthMeters <= 0f || heightMeters <= 0f) errors.Add("panel size must be positive");
            if (verticesAcross < 2 || verticesDown < 2) errors.Add("mesh grid must be at least 2x2");
            if (pleatFrequencyRadians < 0f || pleatDepthMeters < 0f) errors.Add("pleat parameters must be non-negative");
            if (sheerness < 0f || sheerness > 1f) errors.Add("sheerness out of [0, 1]");
            if (phase01 < 0f || phase01 > 1f) errors.Add("phase01 out of [0, 1]");
            if (windStrength < 0f) errors.Add("windStrength must be non-negative");
            return errors;
        }

        private static Vec3 ToVec3(float[] a)
        {
            if (a == null || a.Length < 3) return Vec3.Zero;
            return new Vec3(a[0], a[1], a[2]);
        }

        private static Vec3 FlipZ(Vec3 v) => new Vec3(v.X, v.Y, -v.Z);
    }
}
