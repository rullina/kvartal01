using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.World.Light
{
    /// <summary>Параметры вида из sky_cycle.gd (look): значения при k = 0, к вечеру смешиваются с ключевыми кадрами.</summary>
    public sealed class LookParams
    {
        public double FogMul = 1.0, Vfog = 0.0014, VfogAlbedoLift = 0.2, FogSky = 0.12, Contrast = 1.20, Saturation = 1.06;
        public double AmbientMul = 1.0, SunMul = 1.0, ExposureDay = 1.0, White = 4.0, SunShadow = 1.0;
        /// <summary>0 лин., 1 Reinhard, 2 Filmic, 3 ACES, 4 AgX (в Unity — своё соответствие в адаптере).</summary>
        public int Tonemap = 2;
    }

    /// <summary>Что sky_cycle.gd::_apply выставляет окружению, свету и шейдеру неба. Адаптер Unity переносит это в Volume, Light и материал неба.</summary>
    public sealed class SkyFrame
    {
        public double K, Evening;
        // Directional light (солнце/луна): направление ИЗ которого светит; Unity-вращение = LookRotation(-LightDir)
        public Vec3 LightDir; public Rgba LightColor; public double LightEnergy;
        /// <summary>Направление, которое реально выставлено свету: меняется только если сдвиг больше 0,005 (как в Godot, чтобы не дёргать тени).</summary>
        public Vec3 AppliedLightDir;
        public Rgba AmbientColor; public double AmbientEnergy;
        public Rgba FogColor; public double FogDensity, FogSkyAffect;
        public double VfogDensity; public Rgba VfogAlbedo;
        public int TonemapMode; public double TonemapWhite, TonemapExposure, Contrast, Saturation;
        // Параметры шейдера неба
        public double SkyDay, SkyMoon, SkyGlow, SkySun; // dawn_s
        public Vec3 SunDir, MoonDir; public Rgba FogTint;
        public double SkyBrightness, HdriMix, HdriDayW;
        // Дождь, мокрость, ночь
        public double Rain, Wet, Night, LitWindows;
    }

    /// <summary>
    /// Порт математики scripts/district/sky_cycle.gd: время суток, k, расчёт кадра окружения, пороги и яркость фонарей.
    /// Окружение, частицы дождя, шейдеры и HDRI остаются за адаптером Unity.
    /// </summary>
    public sealed class SkyCycleModel
    {
        public const double DawnMinutes = 6.0;
        public const double DawnRainEnd = 0.35;   // сила дождя днём (к вечеру до 0,75)
        public static readonly Vec3 MoonAz = new Vec3(-0.43f, 0f, -1.0f);

        public DayEveningProfile Cycle = new DayEveningProfile();
        public LookParams Look = new LookParams();
        public double Brightness = 1.0;
        public double Minutes = DawnMinutes;
        public double Time;
        public double K;
        public bool Freeze;
        /// <summary>Загружены ли HDRI неба: иначе hdri_mix принудительно 0.</summary>
        public bool HdriOk;
        public SkyFrame Frame { get; private set; }
        Vec3 lastDir = new Vec3(0f, 0f, 0f);

        readonly List<bool> flood = new List<bool>();
        readonly List<double> threshold = new List<double>();
        public IReadOnlyList<double> LampThresholds => threshold;
        public double[] LampGain = new double[0];
        public bool[] LampPowered = new bool[0];

        /// <summary>Аналог _ready: минуты и стартовое время берутся из профиля.</summary>
        public void Start()
        {
            Minutes = Math.Max(Cycle.TransitionMinutes, 0.1);
            SetTime(Cycle.StartTime);
        }

        /// <summary>HDRI-энергия: яркость приводится к процедурному небу (среднее верхней полусферы ≈ 0,55).</summary>
        public static double HdriEnergy(double meanLuminance) => 0.55 / Math.Max(meanLuminance, 0.01);

        /// <summary>
        /// Пороги включения уличных фонарей: линейный конгруэнтный генератор с seed 7, прожекторы (flood) не гаснут (-1).
        /// Порядок фонарей и сами числа совпадают с Godot, поэтому каскад включения идёт в том же порядке.
        /// </summary>
        public void RegisterLamps(IList<bool> isFlood)
        {
            flood.Clear(); threshold.Clear();
            uint s = 7;
            foreach (bool f in isFlood)
            {
                s = unchecked(s * 1664525u + 1013904223u);
                double r = s / 4294967296.0;
                flood.Add(f);
                threshold.Add(f ? -1.0 : Mathd.Lerp(Cycle.LampOnMin, Cycle.LampOnMax, r));
            }
            LampGain = new double[flood.Count];
            LampPowered = new bool[flood.Count];
            Apply();
        }

        public void SetTime(double kk)
        {
            Time = Mathd.Clamp(kk, 0.0, 1.0) * Minutes * 60.0;
            Apply();
        }

        /// <summary>Шаг игрового времени (dt в секундах, с учётом time scale). С Freeze время стоит.</summary>
        public void Tick(double dt)
        {
            if (Freeze) return;
            Time = Math.Min(Time + dt, Math.Max(Minutes * 60.0, 0.1));
            Apply();
        }

        static Vec3 DirAtMoon(Vec3 az, double elev)
        {
            Vec3 h = az.Normalized();
            float c = (float)Math.Cos(elev);
            return new Vec3(h.X * c, (float)Math.Sin(elev), h.Z * c).Normalized();
        }

        void Apply()
        {
            K = Mathd.Clamp(Time / Math.Max(Minutes * 60.0, 0.1), 0.0, 1.0);
            var st = Cycle.Sample(K);
            double evening = st.Evening;
            Rgba fog = st.FogColor;
            double night = Mathd.Smooth(0.45, 0.95, K);
            var look = Look;
            Vec3 lv = st.LightDir;
            float dx = lv.X - lastDir.X, dy = lv.Y - lastDir.Y, dz = lv.Z - lastDir.Z;
            if (Math.Sqrt(dx * dx + dy * dy + dz * dz) > 0.005) lastDir = lv;
            Frame = new SkyFrame
            {
                K = K,
                Evening = evening,
                LightDir = st.LightDir,
                AppliedLightDir = lastDir,
                LightColor = st.SunColor,
                LightEnergy = st.SunEnergy * look.SunMul * Brightness,
                AmbientColor = st.AmbientColor,
                AmbientEnergy = st.AmbientEnergy * look.AmbientMul * Brightness,
                FogColor = fog,
                FogDensity = st.FogDensity * look.FogMul,
                FogSkyAffect = Mathd.Lerp(look.FogSky, st.FogSky, evening),
                VfogDensity = Mathd.Lerp(look.Vfog, st.VfogDensity, evening),
                VfogAlbedo = fog.Lightened(Mathd.Lerp(look.VfogAlbedoLift, st.VfogLift, evening)),
                TonemapMode = look.Tonemap,
                TonemapWhite = look.White,
                TonemapExposure = st.Exposure * look.ExposureDay * Brightness,
                Contrast = Mathd.Lerp(look.Contrast, st.Contrast, evening),
                Saturation = Mathd.Lerp(look.Saturation, st.Saturation, evening),
                SkyDay = st.SkyDay, SkyMoon = st.SkyMoon, SkyGlow = st.SkyGlow, SkySun = st.SkySun,
                SunDir = st.SunDir,
                MoonDir = DirAtMoon(MoonAz, Mathd.Lerp(-0.08, 0.34, Mathd.Smooth(0.55, 1.0, K))),
                FogTint = fog,
                SkyBrightness = st.SkyBright,
                HdriMix = HdriOk ? st.HdriMix : 0.0,
                HdriDayW = st.HdriDayW,
                Rain = Mathd.Lerp(DawnRainEnd, 0.75, evening),
                Wet = Mathd.Lerp(0.70, 0.95, evening),
                Night = night,
                LitWindows = 0.34 * night,
            };
            for (int i = 0; i < flood.Count; i++)
            {
                double gain = flood[i] ? st.FloodGain : Cycle.StreetLampGain(K, threshold[i]);
                LampGain[i] = gain;
                LampPowered[i] = gain > 0.0;
            }
        }
    }
}
