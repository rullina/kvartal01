using System;
using Kvartal.Contracts;

namespace Kvartal.Fx
{
    /// <summary>
    /// Тряска активной камеры (<c>scripts/fx/cam_shake.gd</c>): накопленный уровень (не больше 1,2)
    /// даёт смещения h_offset и v_offset двух гармоник и затухает e^(−3,2·t). Выключенная настройка
    /// «тряска» и уровень ниже 0,002 обнуляют смещения и уровень. Если камеры нет, время идёт,
    /// а смещения и уровень не меняются. При смене камеры адаптер сбрасывает смещения прежней.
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

        /// <summary>Шаг с чтением настройки тряски из ISettingsService (по умолчанию Services.Settings).</summary>
        public bool Step(double dt, ISettingsService settings, bool hasCamera) =>
            Step(dt, settings == null || settings.Shake, hasCamera);

        public bool Step(double dt, bool hasCamera) => Step(dt, Services.Settings, hasCamera);

        /// <summary>Возвращает false, если камеры нет и смещения не менялись.</summary>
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
