using System;

namespace Kvartal.World.District
{
    /// <summary>
    /// Генератор случайных чисел района: <c>rnd()</c> из <c>scripts/district/district.gd</c>.
    /// Линейный конгруэнтный, 32 бита: <c>s = (s * 1664525 + 1013904223) &amp; 0xffffffff</c>, значение <c>s / 2^32</c>.
    /// Это не встроенный генератор Godot, поэтому ряд воспроизводится точно. Порядок вызовов и есть содержимое района:
    /// любой лишний или пропущенный вызов сдвигает цвета всех следующих объектов.
    /// </summary>
    public sealed class DistrictRng
    {
        public const uint DefaultSeed = 5245;
        public const ulong Multiplier = 1664525UL;
        public const ulong Increment = 1013904223UL;
        const double Range = 4294967296.0;

        ulong state;

        public DistrictRng(uint seed = DefaultSeed) { state = seed; }

        /// <summary>Текущее состояние (в Godot <c>rng_seed</c>).</summary>
        public uint State => (uint)state;

        /// <summary>Сколько раз генератор сделал шаг.</summary>
        public long Draws { get; private set; }

        /// <summary>Один шаг: <c>rnd()</c>, число от 0 (включая) до 1 (не включая).</summary>
        public double Next()
        {
            state = (state * Multiplier + Increment) & 0xffffffffUL;
            Draws++;
            return state / Range;
        }

        /// <summary><c>range_f(a, b)</c>: a + (b − a) · rnd(), один шаг.</summary>
        public double RangeF(double a, double b) => a + (b - a) * Next();

        /// <summary><c>pick(a)</c>: индекс <c>floor(rnd() · n)</c>, один шаг.</summary>
        public int PickIndex(int count)
        {
            if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
            return (int)Math.Floor(Next() * count);
        }

        /// <summary>Состояние после <paramref name="steps"/> шагов от <paramref name="from"/>, не создавая генератор.</summary>
        public static uint Advance(uint from, long steps)
        {
            ulong s = from;
            for (long i = 0; i < steps; i++) s = (s * Multiplier + Increment) & 0xffffffffUL;
            return (uint)s;
        }
    }

    /// <summary>
    /// Этапы построения района в порядке вызова из <c>district.gd _ready()</c>. После каждого Godot записывает
    /// состояние <c>rnd()</c> (<c>_mark</c>). Порядок этапов — часть контракта: от него зависят все цвета и сдвиги.
    /// </summary>
    public static class DistrictStages
    {
        public static readonly string[] Order =
        {
            "start", "ground", "school", "block_b", "fences", "stadium", "yard", "houses",
            "poles", "cars", "trees", "fire_escape", "cover_props", "roof_props", "lamps",
        };

        /// <summary>Этап, после которого начинаются дома: состояние на его метке — вход для <see cref="HousePlanner"/>.</summary>
        public const string BeforeHouses = "yard";
        public const string AfterHouses = "houses";
    }
}
