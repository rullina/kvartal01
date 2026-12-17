using System;

namespace Kvartal.Actors.AI
{
    /// <summary>Источник случайных чисел. Godot: randf() и randf_range(a, b) на double.</summary>
    public interface IRandom
    {
        /// <summary>Равномерное число в [0, 1).</summary>
        double Randf();
    }

    public static class RandomExt
    {
        /// <summary>randf_range(from, to) = from + randf() * (to - from).</summary>
        public static double Range(this IRandom r, double from, double to) => from + r.Randf() * (to - from);
    }

    /// <summary>
    /// Детерминированный xorshift32. Те же шаги стоят в тестовой выгрузке Godot (tools/unity-ai/), поэтому
    /// золотая сверка идёт по одному и тому же потоку чисел. 24 бита дают точное double без округления.
    /// </summary>
    public sealed class XorShiftRandom : IRandom
    {
        uint state;

        public XorShiftRandom(uint seed) { state = seed == 0 ? 0x9E3779B9u : seed; }

        public double Randf()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            return (x >> 8) / 16777216.0;
        }
    }

    /// <summary>Обёртка над System.Random для игры (в Unity можно подставить UnityEngine.Random).</summary>
    public sealed class SystemRandom : IRandom
    {
        readonly Random rng;
        public SystemRandom(int seed) { rng = new Random(seed); }
        public SystemRandom() { rng = new Random(); }
        public double Randf() => rng.NextDouble();
    }
}
