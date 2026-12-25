using System;
using Kvartal.Contracts;

namespace Kvartal.World.Light
{
    /// <summary>
    /// Port of scripts/light/day_evening_cycle.gd for the transition from day (k = 0) to evening (k = 1).
    /// Original keyframes and formulas, with values checked against Godot in Tests~/Sky.
    /// </summary>
    public sealed class DayEveningProfile
    {
        public sealed class Key
        {
            public double K;
            public Rgba Sun, Ambient, Fog;
            public double SunE, AmbientE, FogD, FogSky, VFog, VFogLift, Exposure, Contrast, Saturation;
            public double SkyDay, SkyMoon, SkyGlow, SkySun, SkyBright, HdriMix, HdriDayW;
        }

        // Cycle timing
        public double StartTime = 0.0;
        public double TransitionMinutes = 6.0;
        // Sun and direction
        public Vec3 SunAzDay = new Vec3(0.72f, 0f, -0.68f);
        public Vec3 SunAzEvening = new Vec3(0.92f, 0f, -0.38f);
        public double SunElevDay = 0.62;
        public double SunElevEvening = -0.03;
        public double MinLightElev = 0.22;
        // Evening lamps
        public double LampOnMin = 0.50;
        public double LampOnMax = 0.72;
        public double FloodDayEnergy = 0.25;
        public double StreetMinEnergy = 0.0;
        public double LampRamp = 0.18;

        /// <summary>0 = day, 0.35 = afternoon, 0.68 = golden hour, 1.0 = evening twilight.</summary>
        public static readonly Key[] Keys =
        {
            new Key { K = 0.0, Sun = Rgba.Html("fff4e4"), SunE = 1.75, Ambient = Rgba.Html("dce6f0"), AmbientE = 0.68,
                Fog = Rgba.Html("aeb7c0"), FogD = 0.0022, FogSky = 0.12, VFog = 0.0014, VFogLift = 0.20,
                Exposure = 1.00, Contrast = 1.20, Saturation = 1.06, SkyDay = 1.00, SkyMoon = 0.00, SkyGlow = 0.05, SkySun = 0.92,
                SkyBright = 0.92, HdriMix = 0.85, HdriDayW = 1.00 },
            new Key { K = 0.35, Sun = Rgba.Html("ffe2bc"), SunE = 1.48, Ambient = Rgba.Html("d2d6dc"), AmbientE = 0.60,
                Fog = Rgba.Html("9fa4ab"), FogD = 0.0036, FogSky = 0.16, VFog = 0.0020, VFogLift = 0.24,
                Exposure = 1.04, Contrast = 1.18, Saturation = 1.04, SkyDay = 0.80, SkyMoon = 0.00, SkyGlow = 0.34, SkySun = 0.78,
                SkyBright = 0.95, HdriMix = 0.82, HdriDayW = 0.55 },
            new Key { K = 0.68, Sun = Rgba.Html("ff9f62"), SunE = 1.02, Ambient = Rgba.Html("b89e94"), AmbientE = 0.50,
                Fog = Rgba.Html("776e78"), FogD = 0.0062, FogSky = 0.24, VFog = 0.0034, VFogLift = 0.30,
                Exposure = 1.12, Contrast = 1.15, Saturation = 1.00, SkyDay = 0.44, SkyMoon = 0.12, SkyGlow = 0.82, SkySun = 0.42,
                SkyBright = 1.02, HdriMix = 0.55, HdriDayW = 0.08 },
            new Key { K = 1.0, Sun = Rgba.Html("7f99c4"), SunE = 0.52, Ambient = Rgba.Html("667c9c"), AmbientE = 0.40,
                Fog = Rgba.Html("3e4e62"), FogD = 0.0088, FogSky = 0.32, VFog = 0.0046, VFogLift = 0.36,
                Exposure = 1.20, Contrast = 1.12, Saturation = 0.92, SkyDay = 0.16, SkyMoon = 0.48, SkyGlow = 0.24, SkySun = 0.08,
                SkyBright = 1.10, HdriMix = 0.12, HdriDayW = 0.00 },
        };

        /// <summary>Direction from azimuth and elevation. Normalize the horizontal vector, then use (h.x·cos, sin, h.z·cos).</summary>
        public static Vec3 DirAt(Vec3 az, double elev)
        {
            Vec3 h = new Vec3(az.X, 0f, az.Z).Normalized();
            float c = (float)Math.Cos(elev);
            return new Vec3(h.X * c, (float)Math.Sin(elev), h.Z * c).Normalized();
        }

        /// <summary>Lighting, sky, fog and lamp state for k in [0, 1].</summary>
        public sealed class State
        {
            public double K, Evening, FloodGain;
            public Vec3 SunDir, LightDir;
            public Rgba SunColor, AmbientColor, FogColor;
            public double SunEnergy, AmbientEnergy, FogDensity, FogSky, VfogDensity, VfogLift, Exposure, Contrast, Saturation;
            public double SkyDay, SkyMoon, SkyGlow, SkySun, SkyBright, HdriMix, HdriDayW;
        }

        public State Sample(double kk)
        {
            double k = Mathd.Clamp(kk, 0.0, 1.0);
            // Compute segment index and smoothed weight once for all fields. As in _sample_field, neither depends on the field.
            int i = 0;
            while (i < Keys.Length - 2 && k > Keys[i + 1].K) i++;
            Key a = Keys[i], b = Keys[i + 1];
            double t = Mathd.Smooth(a.K, b.K, k);
            Vec3 sunAz = Vec3.Lerp(SunAzDay, SunAzEvening, (float)Mathd.Smooth(0.0, 1.0, k));
            double sunElev = Mathd.Lerp(SunElevDay, SunElevEvening, Mathd.Smooth(0.0, 0.92, k));
            double evening = Mathd.Smooth(0.35, 1.0, k);
            Func<double, double, double> L = (x, y) => Mathd.Lerp(x, y, t);
            return new State
            {
                K = k,
                Evening = evening,
                SunDir = DirAt(sunAz, sunElev),
                LightDir = DirAt(sunAz, Math.Max(sunElev, MinLightElev)),
                SunColor = Rgba.Lerp(a.Sun, b.Sun, t),
                SunEnergy = L(a.SunE, b.SunE),
                AmbientColor = Rgba.Lerp(a.Ambient, b.Ambient, t),
                AmbientEnergy = L(a.AmbientE, b.AmbientE),
                FogColor = Rgba.Lerp(a.Fog, b.Fog, t),
                FogDensity = L(a.FogD, b.FogD),
                FogSky = L(a.FogSky, b.FogSky),
                VfogDensity = L(a.VFog, b.VFog),
                VfogLift = L(a.VFogLift, b.VFogLift),
                Exposure = L(a.Exposure, b.Exposure),
                Contrast = L(a.Contrast, b.Contrast),
                Saturation = L(a.Saturation, b.Saturation),
                SkyDay = L(a.SkyDay, b.SkyDay),
                SkyMoon = L(a.SkyMoon, b.SkyMoon),
                SkyGlow = L(a.SkyGlow, b.SkyGlow),
                SkySun = L(a.SkySun, b.SkySun),
                SkyBright = L(a.SkyBright, b.SkyBright),
                HdriMix = L(a.HdriMix, b.HdriMix),
                HdriDayW = L(a.HdriDayW, b.HdriDayW),
                FloodGain = Mathd.Lerp(FloodDayEnergy, 1.0, evening),
            };
        }

        /// <summary>Streetlight intensity [0..1] (0 off). Ramps up over LampRamp starting at threshold.</summary>
        public double StreetLampGain(double kk, double threshold)
        {
            if (kk < threshold) return 0.0;
            double ramp = Mathd.Smooth(threshold, Math.Min(threshold + LampRamp, 1.0), kk);
            return Math.Max(Mathd.Lerp(StreetMinEnergy, 1.0, ramp), 0.001);
        }
    }
}
