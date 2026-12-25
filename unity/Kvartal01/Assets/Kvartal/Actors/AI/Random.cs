using System;

namespace Kvartal.Actors.AI
{
    /// <summary>Random source equivalent to Godot randf() and randf_range(a, b) with doubles.</summary>
    public interface IRandom
    {
        /// <summary>Uniform sample in [0, 1).</summary>
        double Randf();
    }

    public static class RandomExt
    {
        /// <summary>randf_range(from, to) = from + randf() * (to - from).</summary>
        public static double Range(this IRandom r, double from, double to) => from + r.Randf() * (to - from);
    }

    /// <summary>
    /// Deterministic xorshift32. The Godot test export (tools/unity-ai/) uses the same steps,
    /// so golden tests share one random stream. A double represents all 24 bits exactly.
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

    /// <summary>Game wrapper for System.Random. Unity can substitute UnityEngine.Random.</summary>
    public sealed class SystemRandom : IRandom
    {
        readonly Random rng;
        public SystemRandom(int seed) { rng = new Random(seed); }
        public SystemRandom() { rng = new Random(); }
        public double Randf() => rng.NextDouble();
    }
}
