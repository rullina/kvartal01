using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Fx
{
    public enum BlastLayerKind { Flare, Sphere, Ring }

    /// <summary>Слой вспышки: билборд свечения, сфера или ударное кольцо по земле. Растёт от R0 до R1 за Life.</summary>
    public sealed class BlastLayer
    {
        public BlastLayerKind Kind;
        public Rgba Color;
        public double R0, R1, Life, A0;
        public double Y;                  // над центром взрыва; у кольца не используется
        public bool OnGround;             // кольцо: земля + 0,15

        public double WorldY(double centerY, double groundY) { return OnGround ? groundY + 0.15 : centerY + Y; }
    }

    public sealed class LightSpec
    {
        public Rgba Color;
        public double Range, Attenuation;
        public Vector3 Offset;
        public bool Shadow;
        public double FogEnergy;
    }

    /// <summary>Один обломок взрыва: размер, смещение, скорости, время жизни, горит ли, угли или железо.</summary>
    public sealed class DebrisSpawn
    {
        public Vector3 Size, Offset, Velocity, AngularVelocity, Rotation;
        public double Life, Burn;
        public bool Ember;
    }

    /// <summary>
    /// Взрыв (<c>scripts/fx/explosion.gd</c>) как данные: огни, слои вспышки, пять выбросов частиц,
    /// число обломков и их разброс, пятно гари, тряска, радиусы ударной волны. Рендера нет.
    /// power 1 ≈ УАЗ; УАЗ 1,35, вертолёт 2,6.
    /// </summary>
    public sealed class ExplosionSpec
    {
        public const double BlastRadiusBase = 14.5;     // радиус ударной волны при power 1
        public const double LampRadiusBase = 21.5;
        public const double Lifetime = 12.0;            // после этого узел удаляется

        public double Power;
        public LightSpec Flash, Core;
        public List<BlastLayer> Layers = new List<BlastLayer>();
        public List<PlacedBurst> Bursts = new List<PlacedBurst>();
        public int DebrisCount;
        public double ScorchSize;

        /// <summary>Радиус, в котором вызывается apply_blast у актёров и игрока.</summary>
        public double BlastRadius { get { return BlastRadiusBase * Power + 2.0; } }
        /// <summary>Радиус разбития ламп (breakable_lamp).</summary>
        public double LampRadius { get { return LampRadiusBase * Power; } }

        public double ShakeAmount(double cameraDistance) { return FxLib.ExplosionShake(Power, cameraDistance); }

        public bool InBlastRadius(Vec3 center, Vec3 targetPosition) => (targetPosition - center).Length <= BlastRadius;
        public bool InLampRadius(Vec3 center, Vec3 lampPosition) => (lampPosition - center).Length <= LampRadius;

        /// <summary>Ударная волна по контракту IBlastable (scripts/fx/explosion.gd._shockwave).</summary>
        public bool ApplyBlastIfInRange(Vec3 center, Vec3 targetPosition, IBlastable target)
        {
            if (target == null || !InBlastRadius(center, targetPosition)) return false;
            target.ApplyBlast(center, Power);
            return true;
        }

        /// <summary>Звук взрыва через ISfxService (scripts/fx/explosion.gd: Sfx.explosion(pos, power)).</summary>
        public void PlaySound(Vec3 center, ISfxService sfx = null) => (sfx ?? Services.Sfx).Explosion(center, (float)Power);

        /// <summary>Звук разбитых фонарей от ударной волны (scripts/fx/explosion.gd: Sfx.play_at("glass", pos, -4.0)).</summary>
        public void PlayBrokenLampSound(Vec3 center, ISfxService sfx = null) => (sfx ?? Services.Sfx).PlayAt(SurfaceKinds.Glass, center, -4f);

        private static Rgba C(float r, float g, float b, float a = 1f) { return new Rgba(r, g, b, a); }

        public static ExplosionSpec Build(double power)
        {
            double P = power;
            var s = new ExplosionSpec { Power = P };
            s.Flash = new LightSpec
            {
                Color = C(1.0f, 0.78f, 0.5f), Range = 38.0 * Math.Sqrt(P), Attenuation = 1.2,
                Offset = new Vector3(0, 2.5f, 0), Shadow = true, FogEnergy = 0.15,
            };
            s.Core = new LightSpec
            {
                Color = C(1.0f, 0.5f, 0.2f), Range = 18.0 * Math.Sqrt(P), Attenuation = 1.0,
                Offset = new Vector3(0, 1.2f, 0), Shadow = false, FogEnergy = 0.3,
            };
            double sq = Math.Sqrt(P);
            s.Layers.Add(new BlastLayer { Kind = BlastLayerKind.Flare, Color = C(1, 1, 1), R0 = 5.5 * sq, R1 = 30 * sq, Life = 0.38, Y = 1.2, A0 = 0.55 });
            s.Layers.Add(new BlastLayer { Kind = BlastLayerKind.Flare, Color = C(1.0f, 0.7f, 0.3f), R0 = 9 * sq, R1 = 40 * sq, Life = 0.7, Y = 1.8, A0 = 0.45 });
            s.Layers.Add(new BlastLayer { Kind = BlastLayerKind.Sphere, Color = C(1, 0.95f, 0.85f), R0 = 0.8 * P, R1 = 3.4 * P, Life = 0.14, Y = 0.35, A0 = 0.6 });
            s.Layers.Add(new BlastLayer { Kind = BlastLayerKind.Sphere, Color = C(1, 0.8f, 0.5f), R0 = 1.0 * P, R1 = 4.6 * P, Life = 0.24, Y = 0.35, A0 = 0.35 });
            s.Layers.Add(new BlastLayer { Kind = BlastLayerKind.Ring, Color = C(1, 0.96f, 0.82f), R0 = 1.4 * P, R1 = 21 * P, Life = 0.3, A0 = 0.42, OnGround = true });
            s.Layers.Add(new BlastLayer { Kind = BlastLayerKind.Ring, Color = C(1, 0.6f, 0.2f), R0 = 1.0 * P, R1 = 26 * P, Life = 0.46, A0 = 0.26, OnGround = true });

            var fire = ColorRamp.Of((0f, C(1, 0.9f, 0.65f, 0.8f)), (0.12f, C(1, 0.55f, 0.16f, 0.7f)), (0.45f, C(0.75f, 0.2f, 0.04f, 0.4f)), (1f, C(0.2f, 0.05f, 0.02f, 0f)));
            s.Bursts.Add(new PlacedBurst
            {
                Spec = new BurstSpec
                {
                    AmountF = 34 * P, Life = 1.5, Rand = 0.45, Mat = FxMat.Fire, Size = 1.0,
                    GrowA = 1.1 * P, GrowB = 5.2 * P, VelMin = 4.5 * P, VelMax = 11.5 * P, Spread = 180, Dir = Vector3.UnitY,
                    Gravity = new Vector3(0, 3.6f, 0), DampMin = 6.0, DampMax = 12.0, Ramp = fire, Box = 0.4 * P, Spin = 90,
                },
            });
            s.Bursts.Add(new PlacedBurst
            {
                Spec = new BurstSpec
                {
                    AmountF = 10 * P, Life = 1.6, Rand = 0.4, Mat = FxMat.Fire, Size = 1.0,
                    GrowA = 1.4 * P, GrowB = 4.4 * P, VelMin = 9 * P, VelMax = 15 * P, Spread = 12, Dir = Vector3.UnitY,
                    Gravity = new Vector3(0, 1.5f, 0), DampMin = 8.0, DampMax = 12.0, Ramp = fire, Box = 0.6, Spin = 60,
                },
            });
            var smoke = ColorRamp.Of((0f, C(0.35f, 0.3f, 0.27f, 0f)), (0.06f, C(0.32f, 0.28f, 0.25f, 0.88f)), (0.35f, C(0.17f, 0.17f, 0.18f, 0.75f)), (1f, C(0.2f, 0.2f, 0.21f, 0f)));
            s.Bursts.Add(new PlacedBurst
            {
                Offset = new Vector3(0, 0.6f, 0),
                Spec = new BurstSpec
                {
                    AmountF = 28 * P, Life = 8.0, Rand = 0.4, Mat = FxMat.Smoke, Size = 1.0,
                    GrowA = 2.2 * P, GrowB = 11.0 * P, VelMin = 3.0 * P, VelMax = 7.0 * P, Spread = 55, Dir = Vector3.UnitY,
                    Gravity = new Vector3(1.1f, 0.9f, 0.4f), DampMin = 1.2, DampMax = 2.0, Ramp = smoke, Box = 1.6 * P,
                    Delay = 0.1, Explode = 0.8, Spin = 15,
                },
            });
            var dust = ColorRamp.Of((0f, C(0.42f, 0.4f, 0.37f, 0f)), (0.1f, C(0.42f, 0.4f, 0.37f, 0.42f)), (1f, C(0.4f, 0.38f, 0.36f, 0f)));
            s.Bursts.Add(new PlacedBurst
            {
                OnGround = true, GroundLift = 0.5,
                Spec = new BurstSpec
                {
                    AmountF = 20 * P, Life = 2.6, Rand = 0.4, Mat = FxMat.Dust, Size = 1.0,
                    GrowA = 1.4 * P, GrowB = 6.0 * P, VelMin = 9 * P, VelMax = 15 * P, Spread = 90, Dir = Vector3.UnitY,
                    Flatness = 0.95, Gravity = new Vector3(0, 0.35f, 0), DampMin = 5.0, DampMax = 8.0, Ramp = dust, Ring = 1.2 * P, Spin = 20,
                },
            });
            var spark = ColorRamp.Of((0f, C(1, 0.9f, 0.6f, 1)), (0.6f, C(1, 0.5f, 0.15f, 1)), (1f, C(0.8f, 0.2f, 0.05f, 0f)));
            s.Bursts.Add(new PlacedBurst
            {
                Spec = new BurstSpec
                {
                    AmountF = 75, Life = 1.1, Rand = 0.6, Mat = FxMat.Spark, Size = 0.12,
                    GrowA = 1.0, GrowB = 0.6, VelMin = 6, VelMax = 22, Spread = 75, Dir = Vector3.UnitY,
                    Gravity = new Vector3(0, -9.8f, 0), DampMin = 0.5, DampMax = 1.5, Ramp = spark, Box = 0.6, ScaleMin = 0.4,
                },
            });
            // GDScript round(): половинки от нуля
            s.DebrisCount = (int)Math.Round(14 + 8 * P, MidpointRounding.AwayFromZero);
            s.ScorchSize = 9.5 * sq;
            return s;
        }

        /// <summary>
        /// Раскладка обломков. Порядок вызовов rng как в GDScript: размер (3), смещение (3), скорость
        /// по направлению, подброс, вращение (3), время жизни, затем случайный поворот (3, доли от TAU).
        /// Каждый четвёртый обломок — угли (светятся), каждый пятый горит 1,6 с.
        /// </summary>
        public List<DebrisSpawn> PlanDebris(IFxRandom rng)
        {
            var list = new List<DebrisSpawn>(DebrisCount);
            for (int i = 0; i < DebrisCount; i++)
            {
                var sz = new Vector3((float)rng.Range(0.12, 0.44), (float)rng.Range(0.05, 0.19), (float)rng.Range(0.14, 0.52));
                var off = new Vector3((float)rng.Range(-0.9, 0.9), (float)rng.Range(0.2, 1.2), (float)rng.Range(-0.9, 0.9));
                var outDir = Vector3.Normalize(off);
                float speed = (float)rng.Range(7, 20);
                var v = outDir * speed + new Vector3(0, (float)rng.Range(6, 17), 0);
                var av = new Vector3((float)rng.Range(-16, 16), (float)rng.Range(-16, 16), (float)rng.Range(-16, 16));
                double life = rng.Range(4.5, 8.0);
                var rot = new Vector3((float)(rng.Next() * 2 * Math.PI), (float)(rng.Next() * 2 * Math.PI), (float)(rng.Next() * 2 * Math.PI));
                list.Add(new DebrisSpawn
                {
                    Size = sz, Offset = off, Velocity = v, AngularVelocity = av, Life = life,
                    Burn = i % 5 == 0 ? 1.6 : 0.0, Ember = i % 4 == 0, Rotation = rot,
                });
            }
            return list;
        }

        /// <summary>Поворот пятна гари вокруг вертикали, рад.</summary>
        public static double ScorchYaw(IFxRandom rng) { return rng.Next() * 2 * Math.PI; }
    }

    /// <summary>Состояние слоя вспышки по времени.</summary>
    public struct LayerState
    {
        public bool Visible;
        public double Scale;
        public double Alpha;
    }

    /// <summary>
    /// Ход взрыва во времени (<c>Explosion._process</c>): свет гаснет экспонентой, слои растут по
    /// кривой 1-(1-u)², прозрачность падает как (1-u)². Через 12 с узел удаляется.
    /// До первого Step значения как у свежесозданных узлов движка (энергия света 1, масштаб 1).
    /// </summary>
    public sealed class ExplosionPlayback
    {
        public readonly ExplosionSpec Spec;
        public double T;
        public double FlashEnergy = 1.0, CoreEnergy = 1.0;
        public bool FlashVisible = true, CoreVisible = true;
        public readonly LayerState[] Layers;

        public ExplosionPlayback(ExplosionSpec spec)
        {
            Spec = spec;
            Layers = new LayerState[spec.Layers.Count];
            for (int i = 0; i < Layers.Length; i++)
                Layers[i] = new LayerState { Visible = true, Scale = 1.0, Alpha = spec.Layers[i].Color.A };
        }

        public bool Finished { get { return T > ExplosionSpec.Lifetime; } }

        public void Step(double dt)
        {
            T += dt;
            double f = Math.Exp(-T * 5.0);
            FlashEnergy = 30.0 * Spec.Power * f;
            CoreEnergy = 14.0 * Spec.Power * Math.Exp(-T * 1.6) * (0.85 + 0.15 * Math.Sin(T * 40.0));
            if (T > 3.0) { FlashVisible = false; CoreVisible = false; }
            for (int i = 0; i < Layers.Length; i++)
            {
                var L = Spec.Layers[i];
                double u = T / L.Life;
                if (u >= 1.0) { Layers[i].Visible = false; continue; }
                double g = 1.0 - (1.0 - u) * (1.0 - u);
                Layers[i].Scale = L.R0 + (L.R1 - L.R0) * g;
                Layers[i].Alpha = L.A0 * (1.0 - u) * (1.0 - u);
            }
        }
    }
}
