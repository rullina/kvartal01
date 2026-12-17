using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            DriveTests.Run(t);
            ContractTests.Run(t);
            Console.WriteLine("[drive_cs] failures=" + t.Failures);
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
    }
}
