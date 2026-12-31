using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class ChassisResetTests
    {
        public static void Run(TestContext t)
        {
            foreach (int hz in new[] { 30, 50, 60, 120 })
                foreach (bool open in new[] { false, true })
                    MuddySkid(t, hz, open);
            ParkedReset(t);
        }

        static void MuddySkid(TestContext t, int hz, bool open)
        {
            string id = $"reset {hz} Hz open={open} ";
            var ground = new PlaneGround
            {
                SurfaceKind = (int)DriveSurface.Dirt,
                Normal = Vector3.Normalize(new Vector3(0, .999f, .02f))
            };
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = open;
            var rig = new Rig(spec, ground, Vector3.Zero, 1.0 / hz);
            var car = rig.Car;
            car.ChangeMode(DriveMode.Driver);
            car.MudAt = p => 1;
            car.RutAt = p => .65;
            t.Check(car.TryToggleRange(), id + "select low range");
            car.Command(1, 0, .8, false);
            rig.Body.LinearVelocity = new Vector3(3, 0, -4);
            rig.Run((int)Math.Round(.24 * hz));
            t.Check(car.Speed > 1 && car.LowRange && car.Shift > 0 && car.Wheels[0].Angle != 0 &&
                Array.Exists(car.Wheels, w => w.Touching && w.LoadN > 0 && w.MudSink > 0 &&
                    w.ShearSpeed != 0 && w.Slip > 0 && w.SlipRatio != 0 && w.SlipAngle != 0),
                id + "loaded skid before reset");

            // The host stops and rights the body before calling Reset. No new probes yet.
            var wheels = (Wheel[])car.Wheels.Clone();
            var hubs = Array.ConvertAll(wheels, w => w.Hub);
            rig.Body.LinearVelocity = rig.Body.AngularVelocity = Vector3.Zero;
            rig.Body.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f);
            rig.Body.SetPosition(new Vector3(12, .05f, 0));
            ground.Normal = Vector3.UnitY;
            var forward = Vector3.Transform(-Vector3.UnitZ, rig.Body.Rotation);
            car.Reset();
            t.Check(car.Mode == DriveMode.Driver && !rig.Body.Sleeping && !car.Hand && car.Brake == 0 &&
                car.Speed == 0 && car.Steer == 0 && car.Gas == 0 && car.Rpm == 850 && car.Gear == 1 &&
                !car.LowRange && car.Shift == 0, id + "awake with controls and transmission reset");
            for (int i = 0; i < wheels.Length; i++)
                t.Check(car.Wheels[i] == wheels[i] && wheels[i].Hub == hubs[i], id + "preserve hub " + i);
            t.Check(car.Contacts == 0 && Array.TrueForAll(wheels, w => !w.Touching && w.LoadN == 0 &&
                w.Point == Vector3.Zero && w.Normal == Vector3.UnitY && w.Surface == default), id + "clear contacts");
            t.Check(Array.TrueForAll(wheels, w => w.Angle == 0 && w.Heading == forward && w.Toe == 0 &&
                w.Travel == 0 && w.Speed == 0 && w.Spin == 0), id + "straight wheels in the new pose");
            t.Check(Array.TrueForAll(wheels, w => w.Slip == 0 && w.SlipRatio == 0 && w.SlipAngle == 0),
                id + "clear slip");
            t.Check(Array.TrueForAll(wheels, w => w.Mud == 0 && w.Rut == 0 && w.MudSink == 0 &&
                w.GroundSpeed == 0 && w.ShearSpeed == 0 && !w.Settling && w.MudPoint == Vector3.Zero),
                id + "clear mud samples");

            car.ChangeMode(DriveMode.Park);
            rig.Run(20);
            t.Check(rig.Body.Sleeping && car.Hand && car.Contacts == 0, id + "sleep without stale contacts");
            car.ChangeMode(DriveMode.Driver);
            t.Check(!rig.Body.Sleeping && !car.Hand && car.Brake == 0 && car.Contacts == 0 &&
                Array.TrueForAll(wheels, w => !w.Touching && w.Angle == 0 && w.SlipRatio == 0 &&
                    w.SlipAngle == 0), id + "clean re-entry before Step");
            rig.Tick();
            t.Check(car.Contacts == 4 && car.Gas == 0 && car.Steer == 0 && car.Brake == 0 &&
                Array.TrueForAll(wheels, w => w.Touching && w.Point.X > 10), id + "resample at new position");
            car.Command(1, 0, 0, false);
            rig.Run(hz);
            t.Check(car.Speed > .25 && car.Gear == 1 && !car.LowRange && car.Brake == 0 && !car.Hand &&
                Array.Exists(wheels, w => w.MudSink > 0 && w.Rut > 0), id + "drive again with mud enabled");
        }

        static void ParkedReset(TestContext t)
        {
            var rig = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero, .02);
            var car = rig.Car;
            car.ChangeMode(DriveMode.Driver);
            t.Check(car.TryToggleRange(), "reset: engage low range");
            car.Command(0, 1, 0, false);
            rig.Run(50);
            t.Check(car.Speed < -.25 && car.Gear == -1 && car.LowRange, "reset: drive in low reverse");
            // The pilot can exit below 0.15 m/s. Keep rolling slowly so Park applies pressure.
            rig.Body.LinearVelocity = new Vector3(0, 0, .1f);
            rig.Body.AngularVelocity = Vector3.Zero;
            car.ChangeMode(DriveMode.Park);
            rig.Tick();
            t.Check(car.Gear == -1 && car.LowRange && car.Hand && car.Brake == 1,
                "reset: Park brakes in low reverse");
            rig.Body.LinearVelocity = rig.Body.AngularVelocity = Vector3.Zero;
            rig.Body.Rotation = Quaternion.Identity;
            rig.Body.SetPosition(Vector3.Zero);
            car.Reset();
            t.Check(car.Mode == DriveMode.Park && car.Hand && !rig.Body.Sleeping && car.Brake == 0 &&
                car.Gear == 1 && !car.LowRange && car.Shift == 0, "reset: preserve Park and reset range");
            car.Command(1, 0, 1, false);
            rig.Tick();
            t.Check(car.Hand && car.Brake == 1 && car.Gas == 0 && car.Steer == 0, "reset: Park holds");
            car.ChangeMode(DriveMode.Driver);
            t.Check(!car.Hand && car.Brake == 0, "reset: release both brakes on entry");

            // A partial reverse hold must not shorten the next hold across a reset.
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1) car.Reset();
                car.Command(0, 1, 0, false);
                rig.Run(17);
                t.Check(car.Gear == 1 && car.Brake == 1 && car.Gas == 0, "reset: still braking at 0.34 s");
            }
            rig.Tick();
            t.Check(car.Gear == -1 && car.Brake == 0 && car.Gas > 0, "reset: reverse after a fresh 0.36 s");
        }
    }
}
