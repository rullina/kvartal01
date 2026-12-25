using System;

namespace Kvartal.SoundDsp
{
    /// <summary>
    /// Godot's PCG32 generator reproduces the same numbers for the same seed. It drives hit_cues noise (seed 7),
    /// wind gusts and footstep selection. Godot's `rng` vectors verify the sequence.
    /// </summary>
    public sealed class GodotRandom
    {
        const ulong DefaultInc = 1442695040888963407UL;
        ulong _state;
        ulong _inc;

        public GodotRandom(ulong seed) { Seed(seed); }

        public void Seed(ulong seed)
        {
            _state = 0UL;
            _inc = (DefaultInc << 1) | 1UL;
            Next();
            _state += seed;
            Next();
        }

        public uint Next()
        {
            ulong old = _state;
            _state = unchecked(old * 6364136223846793005UL + _inc);
            uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorshifted >> rot) | (xorshifted << ((-rot) & 31));
        }

        static int LeadingZeros(uint x)
        {
            int n = 0;
            for (uint bit = 0x80000000u; bit != 0 && (x & bit) == 0; bit >>= 1)
                n++;
            return n;
        }

        // Powers of two are exact, so multiplication matches C's ldexp. netstandard2.1 lacks Math.ScaleB.
        static double Ldexp(double x, int e) { return x * Math.Pow(2.0, e); }

        /// <summary>RandomPCG::randf() returns a float in [0, 1].</summary>
        public float Randf()
        {
            uint exp = Next();
            if (exp == 0)
                return 0f;
            return (float)Ldexp((double)(Next() | 0x80000001u), -32 - LeadingZeros(exp));
        }

        /// <summary>RandomPCG::randd() returns a double in [0, 1]. The global randf_range calls it.</summary>
        public double Randd()
        {
            uint exp = Next();
            if (exp == 0)
                return 0.0;
            ulong significand = ((ulong)Next() << 32) | Next() | 0x8000000000000001UL;
            return Ldexp((double)significand, -64 - LeadingZeros(exp));
        }

        /// <summary>RandomNumberGenerator.randf_range uses float32 arithmetic.</summary>
        public float RandfRange(float from, float to) { return Randf() * (to - from) + from; }

        /// <summary>GDScript's global randf_range uses double precision.</summary>
        public double RandfRangeGlobal(double from, double to) { return Randd() * (to - from) + from; }

        public uint Randi() { return Next(); }
    }
}
