using System;

namespace Kvartal.World.District
{
    /// <summary>
    /// District generator <c>rnd()</c> from <c>scripts/district/district.gd</c>.
    /// The 32-bit linear congruential generator updates <c>s = (s * 1664525 + 1013904223) &amp; 0xffffffff</c> and returns <c>s / 2^32</c>.
    /// This custom generator reproduces the sequence exactly. Call order determines district content.
    /// Any extra or missing call shifts all subsequent object colors.
    /// </summary>
    public sealed class DistrictRng
    {
        public const uint DefaultSeed = 5245;
        public const ulong Multiplier = 1664525UL;
        public const ulong Increment = 1013904223UL;
        const double Range = 4294967296.0;

        ulong state;

        public DistrictRng(uint seed = DefaultSeed) { state = seed; }

        /// <summary>Current state (Godot <c>rng_seed</c>).</summary>
        public uint State => (uint)state;

        /// <summary>Number of generator steps.</summary>
        public long Draws { get; private set; }

        /// <summary>One <c>rnd()</c> step returns a value in [0, 1).</summary>
        public double Next()
        {
            state = (state * Multiplier + Increment) & 0xffffffffUL;
            Draws++;
            return state / Range;
        }

        /// <summary><c>range_f(a, b)</c> computes a + (b − a) · rnd() in one step.</summary>
        public double RangeF(double a, double b) => a + (b - a) * Next();

        /// <summary><c>pick(a)</c> selects index <c>floor(rnd() · n)</c> in one step.</summary>
        public int PickIndex(int count)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            return (int)Math.Floor(Next() * count);
        }

        /// <summary>State after <paramref name="steps"/> steps from <paramref name="from"/> without creating a generator.</summary>
        public static uint Advance(uint from, long steps)
        {
            ulong s = from;
            for (long i = 0; i < steps; i++) s = (s * Multiplier + Increment) & 0xffffffffUL;
            return (uint)s;
        }
    }

    /// <summary>
    /// District stages follow <c>district.gd _ready()</c> order. After each stage Godot records
    /// <c>rnd()</c> state via <c>_mark</c>. Order is contractual because it determines every color and offset.
    /// </summary>
    public static class DistrictStages
    {
        public static readonly string[] Order =
        {
            "start", "ground", "school", "block_b", "fences", "stadium", "yard", "houses",
            "poles", "cars", "trees", "fire_escape", "cover_props", "roof_props", "lamps",
        };

        /// <summary>Stage immediately before houses. Its marker initializes <see cref="HousePlanner"/>.</summary>
        public const string BeforeHouses = "yard";
        public const string AfterHouses = "houses";
    }
}
