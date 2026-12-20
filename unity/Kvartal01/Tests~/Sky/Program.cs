using System;

namespace Kvartal.World.Light.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            ProfileTests.Run(t);
            GoldenTests.Run(t);
            ContractTests.Run(t);
            Console.WriteLine("[sky_cs] checks=" + t.Checks + " failures=" + t.Failures);
            return t.Failures == 0 ? 0 : 1;
        }
    }

    public sealed class TestContext
    {
        public int Failures, Checks;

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
