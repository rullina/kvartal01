using System;

namespace Kvartal.Scenarios.Tests
{
    internal static class Program
    {
        private static int _checks;

        internal static void Check(bool condition, string message)
        {
            _checks++;
            if (!condition) throw new Exception("FAIL: " + message);
        }

        internal static void Near(double actual, double expected, double eps, string message)
        {
            _checks++;
            if (double.IsNaN(actual) || Math.Abs(actual - expected) > eps)
                throw new Exception($"FAIL: {message} (actual={actual}, expected={expected}, eps={eps})");
        }

        private static void Main()
        {
            PrologueScenarioTests.RunAll();
            Defense203ScenarioTests.RunAll();
            StadiumEvacScenarioTests.RunAll();
            Console.WriteLine($"PASS {_checks} checks");
        }
    }
}
