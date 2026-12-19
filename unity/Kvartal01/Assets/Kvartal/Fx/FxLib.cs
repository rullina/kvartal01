using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Fx
{
    /// <summary>Материал частиц: что настроено в <c>VehFx.particle_mat</c>. Числа режимов совпадают с Godot.</summary>
    public readonly struct ParticleMaterialSpec
    {
        public readonly bool Additive;          // BLEND_MODE_ADD
        public readonly bool Unshaded;          // все виды без освещения
        public readonly int Billboard;          // 3 = BILLBOARD_PARTICLES, 1 = BILLBOARD_ENABLED (ореол)
        public readonly Rgba Albedo;
        public readonly bool GlowTexture;       // иначе текстура клуба (puff)

        public ParticleMaterialSpec(bool additive, int billboard, Rgba albedo, bool glowTexture)
        {
            Additive = additive; Unshaded = true; Billboard = billboard; Albedo = albedo; GlowTexture = glowTexture;
        }
    }

    /// <summary>
    /// Общие ресурсы эффектов (<c>scripts/fx/fx_lib.gd</c>) без движка: слои столкновений, таблица
    /// материалов частиц, формулы пикселей процедурных текстур, расчёт тряски.
    /// Сами текстуры строит адаптер Unity. Шум FastNoiseLite (клуб дыма и гарь) не воспроизводится
    /// побитно, поэтому для него здесь только формула пикселя при заданном значении шума.
    /// </summary>
    public static class FxLib
    {
        public static readonly int LayerWorld = CollisionLayers.Bit(CollisionLayers.World);
        public static readonly int LayerVehicle = CollisionLayers.Bit(CollisionLayers.Vehicle);      // слой 3
        public static readonly int LayerDebris = CollisionLayers.Bit(CollisionLayers.Debris);        // слой 5

        /// <summary>Мост на границе модуля: System.Numerics.Vector3 <-> Kvartal.Contracts.Vec3.</summary>
        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        public const int PuffSize = 96, GlowSize = 64, RingSize = 128, ScorchSize = 128;
        public const int PuffSeed = 11, ScorchSeed = 5;

        public static ParticleMaterialSpec Material(FxMat kind)
        {
            switch (kind)
            {
                case FxMat.Fire: return new ParticleMaterialSpec(true, 3, new Rgba(1.1f, 1.0f, 0.95f), false);
                case FxMat.Smoke: return new ParticleMaterialSpec(false, 3, new Rgba(1, 1, 1), false);
                case FxMat.Dust: return new ParticleMaterialSpec(false, 3, new Rgba(1, 1, 1), false);
                case FxMat.Spark: return new ParticleMaterialSpec(true, 3, new Rgba(3.0f, 2.2f, 1.2f), true);
                default: return new ParticleMaterialSpec(true, 1, new Rgba(1, 1, 1), true);
            }
        }

        private static double Dist(int x, int y, int size)
        {
            double dx = x - size / 2.0 + 0.5, dy = y - size / 2.0 + 0.5;
            return Math.Sqrt(dx * dx + dy * dy) / (size / 2.0);
        }

        private static double Clamp01(double v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

        /// <summary>Альфа пикселя текстуры свечения (glow_tex, 64×64).</summary>
        public static double GlowAlpha(int x, int y)
        {
            double a = Clamp01(1.0 - Dist(x, y, GlowSize));
            return a * a * (0.4 + 0.6 * a);
        }

        /// <summary>Альфа пикселя ударного кольца (ring_tex, 128×128).</summary>
        public static double RingAlpha(int x, int y)
        {
            double d = Dist(x, y, RingSize);
            double a = Math.Exp(-Math.Pow((d - 0.82) / 0.09, 2.0)) + 0.25 * Math.Exp(-Math.Pow((d - 0.6) / 0.25, 2.0));
            if (d > 1.0) a = 0.0;
            return Clamp01(a);
        }

        /// <summary>Пиксель клуба дыма (puff_tex, 96×96); noise в [-1, 1] из шума с seed 11, частота 0,09, 4 октавы.</summary>
        public static (double c, double a) PuffPixel(int x, int y, double noise)
        {
            double d = Dist(x, y, PuffSize);
            double nv = noise * 0.5 + 0.5;
            double a = Clamp01(1.0 - d);
            a = Math.Pow(a, 1.2) * (0.55 + 0.75 * nv);
            a = Clamp01(a * 1.25);
            return (0.75 + 0.25 * nv, a);
        }

        /// <summary>Пиксель пятна гари (scorch_tex, 128×128); шум с seed 5, частота 0,05, 3 октавы.</summary>
        public static (double c, double a) ScorchPixel(int x, int y, double noise)
        {
            double d = Dist(x, y, ScorchSize);
            double nv = noise * 0.5 + 0.5;
            double a = Clamp01((1.0 - d) * 1.6 + (nv - 0.5) * 0.9) * 0.92;
            return (0.02 + 0.05 * nv, a);
        }

        /// <summary>Сила тряски камеры от взрыва: 1,4·power / (1 + расстояние·0,06), в 0..1.</summary>
        public static double ExplosionShake(double power, double cameraDistance)
        {
            double v = 1.4 * power / (1.0 + cameraDistance * 0.06);
            return v < 0 ? 0 : (v > 1 ? 1 : v);
        }

        /// <summary>Расстояние до камеры, если активной камеры нет (как в Explosion).</summary>
        public const double NoCameraDistance = 30.0;
    }

    /// <summary>Мягкая круглая текстура пыли и дыма (<c>SoftDust</c>): радиальный градиент 128×128.</summary>
    public static class SoftDust
    {
        public const int Size = 128;
        public static readonly ColorRamp Ramp = ColorRamp.Of(
            (0.0f, new Rgba(1, 1, 1, 1f)), (0.45f, new Rgba(1, 1, 1, 0.55f)), (1.0f, new Rgba(1, 1, 1, 0f)));
        public static readonly Vector2 FillFrom = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 FillTo = new Vector2(1.0f, 0.5f);
        public const int Billboard = 1;         // BILLBOARD_ENABLED; без освещения, альфа, без отсечения граней
    }
}
