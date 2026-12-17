using System;

namespace Kvartal.Actors.AI.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            PoliceTests.Run(t);
            CrowdTests.Run(t);
            GoldenTests.Run(t, args);
            Console.WriteLine("[ai_cs] checks=" + t.Checks + " failures=" + t.Failures);
            return t.Failures == 0 ? 0 : 1;
        }
    }

    public sealed class TestContext
    {
        public int Failures;
        public int Checks;

        public void Check(bool ok, string label)
        {
            Checks++;
            if (ok) return;
            Failures++;
            Console.Error.WriteLine("[check] FAIL " + label);
        }

        public void Near(double actual, double expected, double tolerance, string label)
        {
            Check(Math.Abs(actual - expected) <= tolerance, label + " (" + actual.ToString("R") + " vs " + expected.ToString("R") + ")");
        }
    }
}
