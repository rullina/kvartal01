using System;

namespace Kvartal.Actors.Bodies.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            ManagerTests.Run(t);
            PoolTests.Run(t);
            GoreTests.Run(t);
            ContractTests.Run(t);
            Console.WriteLine("[bodies_cs] failures=" + t.Failures);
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

        public void Near(double actual, double expected, double tol, string label) =>
            Check(Math.Abs(actual - expected) <= tol, label + " (" + actual.ToString("R") + " vs " + expected.ToString("R") + ")");
    }
}
