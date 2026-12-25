using System;
using System.Numerics;

namespace Kvartal.Fx
{
    /// <summary>Burner settings (<c>VehBurner</c>) control smoke density, flame intensity, smoke darkness and size.</summary>
    public sealed class BurnerSettings
    {
        public double Smoke = 0.5;          // density 0..1
        public double Fire = 0.0;           // flame intensity 0..1
        public double Dark = 0.5;           // light → black
        public double Size = 1.0;
        public double Duration = 0.0;       // If > 0, fade over the last FadeS seconds and remove.
        public double FadeS = 12.0;
        public bool WithLight;
        public double SpreadRadius = 0.3;
    }

    /// <summary>
    /// Continuous smoke and fire source without rendering. Build* supplies fixed settings for two emitters and a light.
    /// Step computes values that vary with intensity and time, matching GDScript
    /// <c>_apply</c> and <c>_process</c> (recalculate four times per second while fading).
    /// </summary>
    public sealed class BurnerModel
    {
        public const double ReplayStep = 0.25;
        public const double LightThreshold = 0.02;     // Disable smoke, fire and light below this threshold.

        public readonly BurnerSettings S;
        public double T;

        // Current emitter and light state written by _apply and _process.
        public bool SmokeEmitting, FireEmitting, LightVisible;
        public double SmokeScaleMin, SmokeScaleMax, FireScaleMin, FireScaleMax;
        public ColorRamp SmokeRamp;
        public double LightEnergy = 1.0;               // New OmniLight3D starts at energy 1.
        public bool Freed;

        public BurnerModel(BurnerSettings settings)
        {
            S = settings;
            Apply(1.0);                                 // _ready
        }

        public double Fade()
        {
            if (S.Duration <= 0.0) return 1.0;
            double k = (S.Duration - T) / S.FadeS;
            return k < 0.0 ? 0.0 : (k > 1.0 ? 1.0 : k);
        }

        public void SetLevels(double smoke, double fire, double dark = -1.0)
        {
            S.Smoke = smoke; S.Fire = fire;
            if (dark >= 0.0) S.Dark = dark;
            Apply(Fade());
        }

        public void Apply(double k)
        {
            double sk = S.Smoke * k;
            SmokeEmitting = sk > LightThreshold;
            SmokeScaleMin = 0.5 + 0.3 * sk;
            SmokeScaleMax = 0.6 + 0.4 * sk;
            var c0 = Rgba.Lerp(new Rgba(0.4f, 0.4f, 0.42f), new Rgba(0.11f, 0.11f, 0.12f), S.Dark);
            var c1 = Rgba.Lerp(new Rgba(0.34f, 0.34f, 0.36f), new Rgba(0.15f, 0.15f, 0.16f), S.Dark);
            SmokeRamp = ColorRamp.Of((0f, c0.WithAlpha(0f)), (0.08f, c0.WithAlpha((float)(0.55 + 0.3 * sk))), (1f, c1.WithAlpha(0f)));
            double fk = S.Fire * k;
            FireEmitting = fk > LightThreshold;
            FireScaleMin = 0.4 + 0.5 * fk;
            FireScaleMax = 0.6 + 0.6 * fk;
            if (S.WithLight) LightVisible = fk > LightThreshold;
        }

        public void Step(double dt)
        {
            T += dt;
            double k = Fade();
            if (S.Duration > 0.0 && (int)(T * 4.0) != (int)((T - dt) * 4.0)) Apply(k);
            if (S.WithLight)
                LightEnergy = (3.2 + 1.4 * Math.Sin(T * 17.0) + 1.0 * Math.Sin(T * 7.3)) * S.Fire * k;
            if (S.Duration > 0.0 && T > S.Duration + 6.0) Freed = true;
        }

        // ---- Fixed settings ----

        public EmitterSpec BuildSmoke()
        {
            return new EmitterSpec
            {
                Amount = 40, Lifetime = 4.5, Rand = 0.4, QuadSize = 3.2 * S.Size, Mat = FxMat.Smoke,
                Shape = EmissionShape.Sphere, SphereRadius = S.SpreadRadius, Spread = 18, VelMin = 1.4, VelMax = 2.6,
                Gravity = new Vector3(1.0f, 0.35f, 0.4f), DampMin = 0.2, DampMax = 0.5,
                ScaleCurve = new FxCurve((0.0, 0.18), (0.4, 0.6), (1.0, 1.0)),
                SpinMin = -20, SpinMax = 20,
            };
        }

        public EmitterSpec BuildFire()
        {
            return new EmitterSpec
            {
                Amount = 36, Lifetime = 0.8, Rand = 0.4, QuadSize = 1.6 * S.Size, Mat = FxMat.Fire,
                Shape = EmissionShape.Sphere, SphereRadius = S.SpreadRadius * 1.4, Spread = 15, VelMin = 1.2, VelMax = 2.6,
                Gravity = new Vector3(0, 2.2f, 0), DampMin = 0.8, DampMax = 1.4,
                ScaleCurve = new FxCurve((0.0, 0.45), (0.3, 1.0), (1.0, 0.35)),
                SpinMin = -90, SpinMax = 90,
                Ramp = ColorRamp.Of((0f, new Rgba(1, 0.9f, 0.6f, 0.95f)), (0.25f, new Rgba(1, 0.55f, 0.15f, 0.85f)),
                                    (0.7f, new Rgba(0.8f, 0.22f, 0.05f, 0.45f)), (1f, new Rgba(0.3f, 0.08f, 0.02f, 0f))),
            };
        }

        public LightSpec BuildLight()
        {
            return new LightSpec
            {
                Color = new Rgba(1.0f, 0.5f, 0.18f), Range = 16.0 * S.Size, Attenuation = 1.0,
                Offset = new Vector3(0, 1.5f, 0), Shadow = false,
            };
        }
    }
}
