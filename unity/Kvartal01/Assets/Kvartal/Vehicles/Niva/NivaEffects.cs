using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Niva
{
    /// <summary>Хост искр: Unity-частицы. Модель только решает, когда и с какой силой.</summary>
    public interface ISparkSink
    {
        void SpawnSparks(Vector3 world, Vector3 normal, double intensity);
    }

    /// <summary>
    /// Пар, дым и искры при повреждениях Нивы: порт scripts/vehicles/niva/effects.gd.
    /// Модель хранит числа (износ мотора, счётчик искр, вид дыма из-под капота), частицы рисует хост.
    /// </summary>
    public sealed class NivaEffects
    {
        readonly INivaHost _host;
        readonly ISparkSink _sparks;

        public bool Enabled { get; private set; }
        public double EngineDamage { get; private set; }
        public int SparkBursts { get; private set; }

        /// <summary>Дым из-под капота: включён ли, число частиц, цвет RGBA, направление струи.</summary>
        public bool SmokeEmitting { get; private set; }
        public int SmokeAmount { get; private set; } = 22;
        public float[] SmokeColor { get; private set; } = { 0.86f, 0.88f, 0.90f, 0.32f };
        public Vector3 SmokeDirection { get; private set; } = G.Normalized(new Vector3(0f, 1f, 0.25f));
        public Vec3 SmokeDirectionContract => G.ToContract(SmokeDirection);

        public NivaEffects(INivaHost host, ISparkSink sparks = null)
        {
            _host = host;
            _sparks = sparks;
        }

        /// <summary>Включает эффекты. Как и повреждения, только для настоящей модели.</summary>
        public void Setup() { Enabled = true; }

        public sealed class ImpactInfo
        {
            public double EngineDamage;
            public bool Sparks;
        }

        /// <summary>Контрактная перегрузка OnImpact поверх Kvartal.Contracts.Vec3.</summary>
        public ImpactInfo OnImpact(Vec3 worldPoint, Vec3 worldNormal, double impulse, double sliding = 0.0) =>
            OnImpact(G.FromContract(worldPoint), G.FromContract(worldNormal), impulse, sliding);

        public ImpactInfo OnImpact(Vector3 worldPoint, Vector3 worldNormal, double impulse, double sliding = 0.0)
        {
            var info = new ImpactInfo { EngineDamage = EngineDamage };
            if (!Enabled) return info;

            double mass = Math.Max(300.0, _host.Mass);
            double dv = impulse / mass;
            if (dv < 1.15 && sliding < 1.5) return info;

            double severity = G.Clamp((dv - 1.15) / 13.5, 0.0, 1.0);
            Vector3 localPt = _host.ShellGlobal.AffineInverse().Xform(worldPoint);

            // 1. Фронтальный удар (моторный отсек Z < -0.85) наращивает перегрев и дым из-под капота.
            if (localPt.Z < -0.85 && dv >= 1.8)
            {
                double frontK = G.Clamp((-(double)localPt.Z - 0.85) / 0.95, 0.25, 1.0);
                EngineDamage = G.Clamp(EngineDamage + severity * 0.42 * frontK, 0.0, 1.0);
                RefreshHoodSmoke();
            }

            // 2. Искры при сильном ударе или скольжении металла.
            if (dv >= 2.0 || sliding >= 1.5)
            {
                _sparks?.SpawnSparks(worldPoint, worldNormal, G.Clamp(severity + sliding * 0.15, 0.2, 1.0));
                SparkBursts++;
                info.Sparks = true;
            }

            info.EngineDamage = EngineDamage;
            return info;
        }

        /// <summary>Сигнал шасси bottomed: пробой подвески искрит от 1,2 м/с.</summary>
        /// <summary>Контрактная перегрузка OnBottomed поверх Kvartal.Contracts.Vec3.</summary>
        public void OnBottomed(Vec3 point, double speed) => OnBottomed(G.FromContract(point), speed);

        public void OnBottomed(Vector3 point, double speed)
        {
            if (!Enabled || speed < 1.2) return;
            _sparks?.SpawnSparks(point, Vector3.UnitY, G.Clamp(speed * 0.25, 0.25, 0.85));
            SparkBursts++;
        }

        void RefreshHoodSmoke()
        {
            if (EngineDamage < 0.28)
            {
                SmokeEmitting = false;
                return;
            }
            SmokeEmitting = true;
            if (EngineDamage < 0.62)
            {
                // Светлый пар из радиатора.
                SmokeColor = new[] { 0.86f, 0.88f, 0.90f, (float)G.Lerp(0.20, 0.36, (EngineDamage - 0.28) / 0.34) };
                SmokeAmount = 18;
            }
            else
            {
                // Густой тёмный дым потрёпанного двигателя.
                SmokeColor = new[] { 0.24f, 0.24f, 0.25f, (float)G.Lerp(0.36, 0.52, (EngineDamage - 0.62) / 0.38) };
                SmokeAmount = 28;
            }
        }

        /// <summary>Снос струи пара назад встречным потоком при езде.</summary>
        public void Update(double dt, double speed)
        {
            if (!Enabled) return;
            double wind = G.Clamp(speed / 16.0, 0.0, 1.0);
            SmokeDirection = G.Normalized(new Vector3(0f, 1f, (float)(0.25 + wind * 1.4)));
        }

        public void Reset()
        {
            EngineDamage = 0.0;
            SparkBursts = 0;
            RefreshHoodSmoke();
        }
    }
}
