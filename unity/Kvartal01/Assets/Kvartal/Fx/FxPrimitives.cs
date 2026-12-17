using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Fx
{
    /// <summary>Цвет с плавающей точкой, как Color в Godot (значения вне 0..1 допустимы: яркие искры).</summary>
    public readonly struct Rgba
    {
        public readonly float R, G, B, A;
        public Rgba(float r, float g, float b, float a = 1f) { R = r; G = g; B = b; A = a; }
        public Rgba WithAlpha(float a) { return new Rgba(R, G, B, a); }
        public static Rgba Lerp(Rgba a, Rgba b, double t)
        {
            float k = (float)t;
            return new Rgba(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k, a.A + (b.A - a.A) * k);
        }
    }

    /// <summary>Градиент по меткам (как Gradient в Godot): смещения по возрастанию, цвета линейно.</summary>
    public sealed class ColorRamp
    {
        public readonly float[] Offsets;
        public readonly Rgba[] Colors;

        public ColorRamp(float[] offsets, Rgba[] colors)
        {
            if (offsets.Length != colors.Length) throw new ArgumentException("offsets and colors differ");
            Offsets = offsets;
            Colors = colors;
        }

        public static ColorRamp Of(params (float offset, Rgba color)[] stops)
        {
            var o = new float[stops.Length];
            var c = new Rgba[stops.Length];
            for (int i = 0; i < stops.Length; i++) { o[i] = stops[i].offset; c[i] = stops[i].color; }
            return new ColorRamp(o, c);
        }

        public Rgba Sample(double t)
        {
            if (t <= Offsets[0]) return Colors[0];
            for (int i = 1; i < Offsets.Length; i++)
            {
                if (t <= Offsets[i])
                {
                    double span = Offsets[i] - Offsets[i - 1];
                    return span <= 0 ? Colors[i] : Rgba.Lerp(Colors[i - 1], Colors[i], (t - Offsets[i - 1]) / span);
                }
            }
            return Colors[Colors.Length - 1];
        }
    }

    /// <summary>
    /// Кривая Curve из Godot с точками без касательных: между точками кубический эрмит с нулевыми
    /// касательными, то есть y = a + (b - a)(3t² - 2t³). Так её считает Curve.sample; запечённая версия
    /// (sample_baked, 100 отсчётов, линейная между ними) нужна движку частиц.
    /// </summary>
    public sealed class FxCurve
    {
        public const int BakeResolution = 100;
        public readonly (double x, double y)[] Points;
        private readonly double[] _baked;

        public FxCurve(params (double x, double y)[] points)
        {
            Points = points;
            _baked = new double[BakeResolution];
            double minX = points[0].x, maxX = points[points.Length - 1].x;
            for (int i = 0; i < BakeResolution; i++)
                _baked[i] = Sample(minX + (maxX - minX) * i / (BakeResolution - 1));
        }

        public double Sample(double x)
        {
            int n = Points.Length;
            if (n == 0) return 0;
            if (n == 1 || x <= Points[0].x) return Points[0].y;
            if (x >= Points[n - 1].x) return Points[n - 1].y;
            int i = 0;
            while (i < n - 2 && x >= Points[i + 1].x) i++;
            var a = Points[i];
            var b = Points[i + 1];
            double d = b.x - a.x;
            if (Math.Abs(d) < 1e-9) return b.y;
            double t = (x - a.x) / d;
            double s = t * t * (3.0 - 2.0 * t);
            return a.y + (b.y - a.y) * s;
        }

        public double SampleBaked(double x)
        {
            double minX = Points[0].x, maxX = Points[Points.Length - 1].x;
            if (maxX <= minX) return _baked[0];
            double f = (x - minX) / (maxX - minX) * (BakeResolution - 1);
            if (f <= 0) return _baked[0];
            int i = (int)f;
            if (i >= BakeResolution - 1) return _baked[BakeResolution - 1];
            return _baked[i] + (_baked[i + 1] - _baked[i]) * (f - i);
        }
    }

    /// <summary>Вид материала частиц (<c>VehFx.particle_mat</c>).</summary>
    public enum FxMat { Fire, Smoke, Dust, Spark, Glow }

    /// <summary>Форма эмиссии. Числа совпадают с CPUParticles3D.EmissionShape в Godot.</summary>
    public enum EmissionShape { Point = 0, Sphere = 1, Ring = 6 }

    /// <summary>Источник случайных чисел. Порядок вызовов повторяет GDScript, сами числа у Unity свои.</summary>
    public interface IFxRandom
    {
        /// <summary>Число из [0, 1).</summary>
        double Next();
    }

    public static class FxRandomExt
    {
        public static double Range(this IFxRandom r, double a, double b) { return a + (b - a) * r.Next(); }
    }

    /// <summary>Простой детерминированный генератор (SplitMix64) для тестов и повторяемых сборок.</summary>
    public sealed class SeededRandom : IFxRandom
    {
        private ulong _s;
        public SeededRandom(ulong seed) { _s = seed; }

        public double Next()
        {
            _s += 0x9E3779B97F4A7C15UL;
            ulong z = _s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
