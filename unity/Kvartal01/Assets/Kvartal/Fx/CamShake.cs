using System;
using Kvartal.Contracts;

namespace Kvartal.Fx
{
    /// <summary>
    /// Active camera shake (<c>scripts/fx/cam_shake.gd</c>) accumulates up to 1.2,
    /// drives h_offset and v_offset with two harmonics and decays as e^(−3.2·t). Disabling shake
    /// or dropping below 0.002 clears offsets and intensity. Without a camera, time advances
    /// but offsets and intensity stay fixed. On camera change, the adapter clears the previous camera's offsets.
    /// </summary>
    public sealed class CamShake
    {
        public const double MaxLevel = 1.2;
        public const double Cutoff = 0.002;
        public const double Amplitude = 0.12;
        public const double Decay = 3.2;

        public double Level, T;
        public double HOffset, VOffset;

        public void Add(double a) { Level = Math.Min(MaxLevel, Level + a); }

        /// <summary>Step using the shake setting from ISettingsService (default Services.Settings).</summary>
        public bool Step(double dt, ISettingsService settings, bool hasCamera) =>
            Step(dt, settings == null || settings.Shake, hasCamera);

        public bool Step(double dt, bool hasCamera) => Step(dt, Services.Settings, hasCamera);

        /// <summary>Return false if no camera exists and offsets stayed unchanged.</summary>
        public bool Step(double dt, bool shakeEnabled, bool hasCamera)
        {
            T += dt;
            if (!hasCamera) return false;
            if (!shakeEnabled || Level < Cutoff)
            {
                HOffset = 0.0; VOffset = 0.0; Level = 0.0;
                return true;
            }
            double k = Level * Amplitude;
            HOffset = (Math.Sin(T * 47.0) * 0.6 + Math.Sin(T * 31.3) * 0.4) * k;
            VOffset = (Math.Sin(T * 39.0 + 1.0) * 0.6 + Math.Sin(T * 23.7) * 0.4) * k;
            Level *= Math.Exp(-dt * Decay);
            return true;
        }

        public void ResetOffsets() { HOffset = 0.0; VOffset = 0.0; }
    }
}
