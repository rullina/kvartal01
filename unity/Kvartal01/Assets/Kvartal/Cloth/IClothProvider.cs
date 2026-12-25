using System;
using Kvartal.Contracts;

namespace Kvartal.Cloth
{
    public enum ClothBackend { Cloth, Obi, Magica }

    public interface IClothProvider
    {
        ClothBackend Backend { get; }

        /// <summary>
        /// Try to create a simulation from the profile. On success the caller disposes of instance.
        /// False and null mean the provider is unavailable or does not support the profile.
        /// </summary>
        bool TryCreate(CurtainProfile profile, out IDisposable instance);
    }

    /// <summary>
    /// Curtain presets from reference scripts/school/furnish.gd and scripts/school/school.gd (CURTAIN_TINT).
    /// </summary>
    public readonly struct CurtainStylePreset
    {
        public readonly string Style;
        public readonly Vec3 TintRgb;
        public readonly float PleatFrequencyRadians;
        public readonly float PleatDepthMeters;
        public readonly float Sheerness;
        public readonly float WindStrength;
        public readonly bool CastShadows;

        public CurtainStylePreset(
            string style, Vec3 tintRgb, float pleatFrequencyRadians, float pleatDepthMeters,
            float sheerness, float windStrength, bool castShadows)
        {
            Style = style;
            TintRgb = tintRgb;
            PleatFrequencyRadians = pleatFrequencyRadians;
            PleatDepthMeters = pleatDepthMeters;
            Sheerness = sheerness;
            WindStrength = windStrength;
            CastShadows = castShadows;
        }

        public static readonly CurtainStylePreset Heavy = new CurtainStylePreset(
            "heavy", new Vec3(0.55f, 0.16f, 0.12f), 30.0f, 0.04f, 0.0f, 0.4f, true);

        public static readonly CurtainStylePreset Tulle = new CurtainStylePreset(
            "tulle", new Vec3(0.93f, 0.92f, 0.86f), 60.0f, 0.015f, 0.6f, 0.7f, false);

        public static readonly CurtainStylePreset Drape = new CurtainStylePreset(
            "drape", new Vec3(0.75f, 0.55f, 0.25f), 30.0f, 0.04f, 0.0f, 0.7f, true);

        public static bool TryGet(string style, out CurtainStylePreset preset)
        {
            switch (style)
            {
                case "heavy": preset = Heavy; return true;
                case "tulle": preset = Tulle; return true;
                case "drape": preset = Drape; return true;
                default: preset = default; return false;
            }
        }
    }

    /// <summary>
    /// Curtain tear settings for broken windows (scripts/school/school.gd tear_curtains) in Kvartal.Contracts.Vec3 coordinates.
    /// </summary>
    public static class CurtainTearSpec
    {
        public const float TearTweenSeconds = 0.45f;
        public const int ScrapAmount = 22;
        public const float ScrapLifetimeSeconds = 2.6f;
        public const float CleanupSeconds = 3.2f;
        public const float Explosiveness = 0.9f;
        public const float SpreadDegrees = 50.0f;
        public const float VelocityMin = 1.0f;
        public const float VelocityMax = 4.5f;
        public const float GravityY = -1.6f;
        public const float QuadWidth = 0.11f;
        public const float QuadHeight = 0.17f;
        public const float InwardOffsetMeters = 0.4f;

        /// <summary>Scrap emission point (win.pos - win.out * 0.4).</summary>
        public static Vec3 EmitOrigin(Vec3 windowPos, Vec3 windowOut) => windowPos - windowOut * InwardOffsetMeters;

        /// <summary>Draft direction into the classroom (win.out * -1.0).</summary>
        public static Vec3 TearDirection(Vec3 windowOut) => -windowOut;

        /// <summary>Scrap emission half-extents (win.size.x * 0.4, win.size.y * 0.45, 0.1).</summary>
        public static Vec3 EmissionExtents(float windowWidth, float windowHeight)
            => new Vec3(windowWidth * 0.4f, windowHeight * 0.45f, 0.1f);
    }
}
