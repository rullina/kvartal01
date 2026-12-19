using System;

namespace Kvartal.School.Fracture.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            var cat = Loader.Load(t, args);
            if (cat != null)
            {
                DataTests.Run(t, cat);
                GodotSourceTests.Run(t, cat, args);
                ProviderTests.Run(t, cat);
                ContractTests.Run(t, cat, args);
            }
            Console.WriteLine("[fracture_cs] checks=" + t.Checks + " failures=" + t.Failures);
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
