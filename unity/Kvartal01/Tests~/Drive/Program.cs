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
            PedalOverrideTests.Run(t);
            HillHoldTests.Run(t);
            ChassisResetTests.Run(t);
            SteeringTests.Run(t);
            TransferTests.Run(t);
            TransmissionTests.Run(t);
            RollbackTests.Run(t);
            AxleTorqueTests.Run(t);
            RoughRoadTests.Run(t);
            CurbTests.Run(t);
            CenterLockTests.Run(t);
            SplitHillTests.Run(t);
            DryAxleSpinTests.Run(t);
            ContractTests.Run(t);
            DirectionTests.Run(t);
            SuspensionChecks.Run(t);
            TerrainSurfaceTests.Run(t);
            Console.WriteLine("[drive_cs] checks=" + t.Checks + " failures=" + t.Failures);
            return t.Failures == 0 ? 0 : 1;
        }
    }

    public sealed class TestContext
    {
        public int Checks;
        public int Failures;

        public void Check(bool ok, string label)
        {
            Checks++;
            if (ok) return;
            Failures++;
            Console.Error.WriteLine("[check] FAIL " + label);
        }
    }
}
