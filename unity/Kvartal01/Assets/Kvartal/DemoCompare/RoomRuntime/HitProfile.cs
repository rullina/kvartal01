using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // Time the room's own code spends while a hit lands; the unattended check logs it.
    internal static class HitProfile
    {
        static readonly SortedDictionary<string, double> worst = new SortedDictionary<string, double>();

        public static long Start() => Stopwatch.GetTimestamp();

        // Adds the time since start to the key's total.
        public static void Add(string key, long start)
        {
            worst.TryGetValue(key, out var total);
            worst[key] = total + Since(start);
        }

        // Keeps the longest single time under the key.
        public static void Max(string key, long start)
        {
            worst.TryGetValue(key, out var longest);
            var now = Since(start);
            if (now > longest) worst[key] = now;
        }

        static double Since(long start) => (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;

        public static string Take()
        {
            var text = new StringBuilder();
            foreach (var item in worst) text.Append($"{item.Key} {item.Value:F1} ms; ");
            worst.Clear();
            return text.ToString();
        }
    }
}
