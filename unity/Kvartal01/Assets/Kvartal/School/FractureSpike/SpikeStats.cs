// Статистика кадров пробы (U-23c). Чистый C#, без UnityEngine: проверяется dotnet-тестом (Tests~/FractureSpike).
// Процентиль считается по рангу ⌈p × n⌉ (как в tools/unity-cloth/Measure-Cloth.ps1), чтобы цифры разных проб сопоставлялись.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Kvartal.School.Fracture.Spike
{
    public static class SpikeStats
    {
        public static double Percentile(IList<double> values, double p)
        {
            if (values == null || values.Count == 0) return 0;
            var sorted = new double[values.Count];
            for (int i = 0; i < sorted.Length; i++) sorted[i] = values[i];
            Array.Sort(sorted);
            int rank = (int)Math.Ceiling(p * sorted.Length);
            if (rank < 1) rank = 1;
            if (rank > sorted.Length) rank = sorted.Length;
            return sorted[rank - 1];
        }

        public static double Median(IList<double> values)
        {
            if (values == null || values.Count == 0) return 0;
            var sorted = new double[values.Count];
            for (int i = 0; i < sorted.Length; i++) sorted[i] = values[i];
            Array.Sort(sorted);
            int n = sorted.Length;
            return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) * 0.5;
        }

        public static double Max(IList<double> values)
        {
            double m = 0;
            if (values != null) for (int i = 0; i < values.Count; i++) if (values[i] > m) m = values[i];
            return m;
        }

        public static double Mean(IList<double> values)
        {
            if (values == null || values.Count == 0) return 0;
            double s = 0;
            for (int i = 0; i < values.Count; i++) s += values[i];
            return s / values.Count;
        }

        /// <summary>Кадры и тела в окне замера -> поля SpikeResult. physicsMs и gcBytes могут быть null (счётчика нет).</summary>
        public static void Fill(SpikeResult r, IList<double> frameMs, IList<double> physicsMs, IList<double> gcBytes, IList<int> bodiesPerFrame, double frameStepSeconds)
        {
            r.frames = frameMs == null ? 0 : frameMs.Count;
            r.frameMedianMs = Median(frameMs);
            r.frameP95Ms = Percentile(frameMs, 0.95);
            r.frameP99Ms = Percentile(frameMs, 0.99);
            r.frameMaxMs = Max(frameMs);
            if (physicsMs != null && physicsMs.Count > 0) { r.physicsMedianMs = Median(physicsMs); r.physicsP95Ms = Percentile(physicsMs, 0.95); }
            else { r.physicsMedianMs = -1; r.physicsP95Ms = -1; }
            r.gcBytesPerFrame = gcBytes != null && gcBytes.Count > 0 ? Mean(gcBytes) : -1;
            if (bodiesPerFrame != null && bodiesPerFrame.Count > 0)
            {
                int peak = 0, last = bodiesPerFrame[bodiesPerFrame.Count - 1];
                int lastGrowth = 0;
                for (int i = 0; i < bodiesPerFrame.Count; i++)
                {
                    if (bodiesPerFrame[i] > peak) { peak = bodiesPerFrame[i]; lastGrowth = i; }
                }
                r.bodiesPeak = peak; r.bodiesAfter = last;
                r.settleSeconds = lastGrowth * frameStepSeconds;
            }
        }

        static string F(double v, string fmt = "0.00") => v < 0 ? "н/д" : v.ToString(fmt, CultureInfo.InvariantCulture);

        public const string TableHeader =
            "| Поставщик | Сценарий | Кадр, мс: медиана / p95 / p99 / макс | Стоимость выстрела или взрыва, мс | Physics.Simulate, мс: медиана / p95 | GC, байт/кадр | Тела: до / пик / после | Куски |\n" +
            "|---|---|---|---|---|---|---|---|";

        public static string TableRow(SpikeResult r)
        {
            if (!r.ok) return "| " + r.provider + " | " + r.scenario + " | не выполнено: " + (r.note ?? "").Replace("|", "/") + " | | | | | |";
            var sb = new StringBuilder();
            sb.Append("| ").Append(r.provider).Append(" | ").Append(r.scenario).Append(" | ");
            sb.Append(F(r.frameMedianMs)).Append(" / ").Append(F(r.frameP95Ms)).Append(" / ").Append(F(r.frameP99Ms)).Append(" / ").Append(F(r.frameMaxMs)).Append(" | ");
            sb.Append(F(r.triggerMs)).Append(" | ");
            sb.Append(F(r.physicsMedianMs)).Append(" / ").Append(F(r.physicsP95Ms)).Append(" | ");
            sb.Append(F(r.gcBytesPerFrame, "0")).Append(" | ");
            sb.Append(r.bodiesBefore).Append(" / ").Append(r.bodiesPeak).Append(" / ").Append(r.bodiesAfter).Append(" | ");
            sb.Append(r.fragmentsAfter).Append(" |");
            return sb.ToString();
        }

        /// <summary>Пороги S1 из docs/unity/physics-cloth.md: физика ≤ 3 мс, кадр ≤ 16,6 мс (p99 как замена «1 % low ≥ 50 FPS»: ≤ 20 мс).</summary>
        public static string VerdictS1(SpikeResult r)
        {
            if (!r.ok) return "нет данных";
            var parts = new List<string>();
            parts.Add(r.frameP95Ms <= 16.6 ? "p95 кадра в норме" : "p95 кадра выше 16,6 мс");
            parts.Add(r.frameP99Ms <= 20.0 ? "p99 ≤ 20 мс" : "p99 выше 20 мс");
            if (r.physicsP95Ms >= 0) parts.Add(r.physicsP95Ms <= 3.0 ? "физика ≤ 3 мс" : "физика выше 3 мс");
            else parts.Add("физика не измерена");
            return string.Join("; ", parts);
        }
    }
}
