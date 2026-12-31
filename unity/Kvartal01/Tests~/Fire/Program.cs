using System;

namespace Kvartal.School.Fire.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            GridTests.Run(t);
            SmokeTests.Run(t);
            ExposureTests.Run(t);
            DamageTests.Run(t);
            GoldenTests.Run(t, args);
            ContractTests.Run(t);
            PropFireTests.Run(t);
            Console.WriteLine("[fire_cs] failures=" + t.Failures);
            return t.Failures == 0 ? 0 : 1;
        }
    }

    public sealed class TestContext
    {
        public int Failures;

        public void Check(bool ok, string label)
        {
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
