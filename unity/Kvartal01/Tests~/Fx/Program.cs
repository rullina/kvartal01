using System;

namespace Kvartal.Fx.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            UnitTests.Run(t);
            GoldenTests.Run(t, args);
            ContractTests.Run(t);
            Console.WriteLine("[fx_cs] checks=" + t.Checks + " failures=" + t.Failures);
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

        /// <summary>Допуск относительный: числа из Godot хранятся во float32.</summary>
        public void Close(double actual, double expected, string label)
        {
            Near(actual, expected, 2e-5 * Math.Max(1.0, Math.Abs(expected)), label);
        }
    }
}
