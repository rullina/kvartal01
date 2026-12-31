using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class CenterLockTests
    {
        // Sweep the boundary where either axle or the engine limits delivered force.
        static void CheckAllocation(TestContext t)
        {
            double[] forces = { 0, .001, 50, 1200, 3000, 6500 };
            foreach (double demand in forces)
            foreach (double front in forces)
            foreach (double rear in forces)
            {
                double half = .5 * demand;
                double transfer = AxleTorque.TransferN(half, front, rear);
                double f = Math.Min(half - transfer, front), r = Math.Min(half + transfer, rear);
                t.Check(f >= 0 && r >= 0 && Math.Abs(f + r - Math.Min(demand, front + rear)) < 1e-6
                    && transfer == -AxleTorque.TransferN(-half, front, rear)
                    && transfer == -AxleTorque.TransferN(half, rear, front),
                    "no invented force, no sign or axle bias");
            }
        }

        static void CheckRaisedWheel(TestContext t, int gear, bool locked)
        {
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = spec.SelectableCenterLock = true;
            var stand = new AxleTorqueTests.Stand(spec) { Air = 1 };
            var car = stand.Car;
            car.ChangeMode(DriveMode.Driver);
            car.Gear = gear;
            if (locked) car.TryToggleCenterLock();
            car.Command(gear > 0 ? 1 : 0, gear < 0 ? 1 : 0, 0, false);
            stand.Run();
            var raised = car.Wheels[0];
            Console.WriteLine($"[lift] gear={gear} locked={locked} speed={raised.Speed:F2} m/s rpm={car.Rpm:F0}");
            t.Check(locked ? raised.Speed == 0 : gear * raised.Speed > .5,
                "lifted wheel rotates with an unloaded free center, not a stationary locked shaft");
            t.Check(!raised.Touching && raised.Slip == 0 && raised.SlipAngle == 0 && raised.SlipRatio == 0 &&
                stand.Force[0] == 0 && stand.Force[2] == 0, "no ground impulse or slip on lift");
            stand.Air = 1 | 8;
            stand.Run();
            t.Check(gear * raised.Speed > .5 && Math.Abs(raised.Speed - car.Wheels[3].Speed) < .01 &&
                Math.Abs(RoughRoadTests.Total(stand)) < .01, "diagonal wheel motion without traction");
            stand.Air = 1;
            car.Command(1, 1, 0, false);
            stand.Run();
            t.Check(Math.Abs(raised.Speed) < .01, "service brake stops free wheel");
            stand.Air = 0;
            stand.Run();
            t.Check(raised.Touching && raised.LoadN > 0 && Math.Abs(raised.Speed) < .01, "restored contact rolls");
        }

        public static void Run(TestContext t)
        {
            foreach (int sign in new[] { 1, -1 })
            foreach (bool low in new[] { false, true })
            {
                var spec = DriveSpec.Niva();
                spec.OpenAxleDifferentials = spec.SelectableCenterLock = true;
                var bench = new AxleTorqueTests.Stand(spec);
                Chassis car = bench.Car;
                car.ChangeMode(DriveMode.Driver);
                if (low) car.TryToggleRange();
                car.Gear = sign;
                void Drive() => car.Command(sign > 0 ? 1 : 0, sign < 0 ? 1 : 0, 0, false);
                double Pull(int air = 0, int grass = 0)
                {
                    bench.Air = air;
                    bench.Grass = grass;
                    bench.Run();
                    return sign * RoughRoadTests.Total(bench);
                }

                Drive();
                double dry = Pull();
                double freeMixed = Pull(0, 1);
                for (int i = 0; i < 4; i++)
                    t.Check(Math.Abs(Pull(1 << i)) < .01, "free center cannot pull with a lifted wheel");
                t.Check(!car.TryToggleCenterLock(), "no engagement under power at rest");
                car.Command(0, 0, 0, true);
                bench.Run(35);
                t.Check(car.TryToggleCenterLock() && car.CenterLocked && car.LowRange == low, "select center at rest");
                t.Check(!car.TryToggleCenterLock() && !car.TryToggleRange(), "transfer interlock");
                Drive();
                double lockedDry = Pull();
                double lockedMixed = Pull(0, 1);
                double frontLift = Pull(1);
                double rearLift = Pull(2);
                double diagonal = Pull(1 | 8);
                Console.WriteLine($"[centre] gear={sign} low={low} dry={dry:F1}/{lockedDry:F1} grassFL={freeMixed:F1}/{lockedMixed:F1} liftFL={frontLift:F1} liftRL={rearLift:F1} diagonal={diagonal:F1}");
                t.Check(dry > 0 && Math.Abs(lockedDry - dry) < .01, "center lock does not create power on asphalt");
                t.Check(lockedMixed >= freeMixed - .01 && lockedMixed <= dry + .01, "mixed grip demand bounded");
                t.Check(!low || lockedMixed > freeMixed + 100, "spare rear grip used in low range");
                t.Check(frontLift > 1000 && rearLift > 1000 && frontLift <= dry + .01 && rearLift <= dry + .01,
                    "one axle alone pulls within demand");
                t.Check(Math.Abs(diagonal) < .01 && Math.Abs(Pull(2 | 4)) < .01, "open cross-axle differentials stay open");
                for (int i = 0; i < 4; i++)
                {
                    double pull = Pull(1 << i);
                    int other = i ^ 1;
                    double cap = 2 * Math.Min(car.Wheels[other].LoadN, car.Wheels[other ^ 2].LoadN) * spec.Grip[0];
                    t.Check(Math.Abs(pull - Math.Min(dry, cap)) < .05 && bench.Force[i] == 0 &&
                        bench.Force[i ^ 2] == 0, "traction limited by remaining axle " + i);
                }
                car.Command(0, 0, 0, false);
                bench.Run();
                bench.LinearVelocity = Vector3.UnitX;
                t.Check(!car.TryToggleCenterLock() && car.CenterLocked, "lateral motion rejects toggle");
                bench.LinearVelocity = Vector3.Zero;
                car.ChangeMode(DriveMode.Park);
                t.Check(!car.TryToggleCenterLock() && car.CenterLocked, "parking preserves selection");
                car.Reset();
                t.Check(!car.CenterLocked && !car.LowRange, "recovery restores free center");
            }

            CheckAllocation(t);
            foreach (int gear in new[] { -1, 1 })
                foreach (bool locked in new[] { true, false })
                    CheckRaisedWheel(t, gear, locked);
            var patrol = new Rig(DriveSpec.Uaz(), new PlaneGround(), Vector3.Zero);
            t.Check(!patrol.Car.HasCenterLock && !patrol.Car.TryToggleCenterLock(), "patrol unchanged");
            var niva = DriveSpec.Niva();
            niva.OpenAxleDifferentials = niva.SelectableCenterLock = true;
            var inverted = new AxleTorqueTests.Stand(niva) {
                Air = 15, Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI)
            };
            inverted.Run();
            Console.WriteLine($"[rollover] tread={inverted.Car.Wheels[0].Speed:F3} m/s");
            t.Check(Array.TrueForAll(inverted.Car.Wheels, wheel => wheel.Speed == 0 && wheel.Spin == 0),
                "inverted car does not wind up airborne wheels");
            var rig = new Rig(niva, new PlaneGround(), Vector3.Zero);
            rig.Car.ChangeMode(DriveMode.Driver);
            rig.Run(120);
            t.Check(rig.Body.Sleeping && rig.Car.TryToggleCenterLock(), "transfer wakes resting rig");
            rig.Run(24);
            t.Check(rig.Car.Shift == 0 && rig.Car.TryToggleRange(), "stationary transfer shift completes");
        }
    }
}
