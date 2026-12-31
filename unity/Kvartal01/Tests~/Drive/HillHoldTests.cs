using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class HillHoldTests
    {
        private enum Hold { Park, Service, Hand }
        private enum Scenario { Rest, Across, BrakeToStop, Restart }

        public static void Run(TestContext t)
        {
            foreach (int hz in new[] { 30, 50, 60, 120 })
            {
                foreach (var hold in new[] { Hold.Park, Hold.Service, Hold.Hand })
                {
                    // Positive pitch points the nose uphill. Run the same road in both directions.
                    Stopped(t, hz, hold, DriveSurface.Dry, 10, Scenario.Restart);
                    Stopped(t, hz, hold, DriveSurface.Dry, -10);
                    Stopped(t, hz, hold, DriveSurface.Dry, 30);
                    Stopped(t, hz, hold, DriveSurface.Dry, -30);
                    Stopped(t, hz, hold, DriveSurface.Grass, -20);
                    Stopped(t, hz, hold, DriveSurface.Grass, 20, Scenario.Across);
                    BeyondGrip(t, hz, hold);
                }
                Stopped(t, hz, Hold.Service, DriveSurface.Wet, -26);
                Stopped(t, hz, Hold.Service, DriveSurface.Dirt, -24);
                Stopped(t, hz, Hold.Service, DriveSurface.Dry, -30, Scenario.BrakeToStop);
            }
        }

        private static Rig OnSlope(int hz, Hold hold, DriveSurface surface, int degrees, bool across,
            out Vector3 normal)
        {
            var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(degrees * Math.PI / 180));
            normal = Vector3.Transform(Vector3.UnitY, tilt);
            var plane = new PlaneGround { Normal = normal, SurfaceKind = (int)surface };
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = true; // NivaPilotCar default
            var rig = new Rig(spec, plane, Vector3.Zero, 1.0 / hz, parked: true);
            rig.Body.Rotation = across ? tilt * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2) : tilt;
            rig.Body.SetPosition(Vector3.Zero);
            if (hold == Hold.Park)
                rig.Body.Sleeping = false; // Wake once so a newly parked body must solve contact.
            else
                rig.Car.ChangeMode(DriveMode.Driver);
            return rig;
        }

        private static void Step(Rig rig, Hold hold)
        {
            // NivaPilotCar sends W+S for sustained braking. S alone selects reverse after 0.36 s.
            if (hold == Hold.Service) rig.Car.Command(1, 1, 0, false);
            if (hold == Hold.Hand) rig.Car.Command(0, 0, 0, true);
            rig.Tick();
        }

        private static bool Applied(Chassis car, Hold hold)
        {
            if (car.Gear != 1 || car.Gas != 0) return false;
            if (hold == Hold.Park) return car.Mode == DriveMode.Park && car.Hand;
            if (car.Mode != DriveMode.Driver) return false;
            return hold == Hold.Service ? !car.Hand && car.Brake > .99 : car.Hand && car.Brake < .01;
        }

        private static void Stopped(TestContext t, int hz, Hold hold, DriveSurface surface, int degrees,
            Scenario scenario = Scenario.Rest)
        {
            var rig = OnSlope(hz, hold, surface, degrees, scenario == Scenario.Across, out var normal);
            var body = rig.Body;
            var car = rig.Car;
            var forward = Vector3.Transform(-Vector3.UnitZ, body.Rotation);
            bool approach = scenario == Scenario.BrakeToStop;
            if (approach) body.LinearVelocity = 3 * forward;
            string label = $"hill {hz} Hz {hold} {surface} {degrees} deg {scenario}";

            // Measure in the road plane. Bound the initial excursion separately from sustained drift.
            float initial = 0, drift = 0, speed = 0;
            int settle = (approach ? 3 : 2) * hz;
            var start = body.Position;
            for (int i = 0; i < settle; i++)
            {
                Step(rig, hold);
                initial = Math.Max(initial, Vector3.Cross(normal, body.Position - start).Length());
            }
            var at = body.Position;
            bool supported = true, braking = true;
            for (int i = 0; i < 10 * hz; i++)
            {
                Step(rig, hold);
                supported &= car.Contacts == 4;
                braking &= Applied(car, hold);
                drift = Math.Max(drift, Vector3.Cross(normal, body.Position - at).Length());
                speed = Math.Max(speed, body.LinearVelocity.Length());
            }
            if (hold == Hold.Service && degrees == -30 && scenario == Scenario.Rest)
                Console.WriteLine($"[slopeHold] {hz} Hz initial={initial:F5} m drift10s={drift:F6} m peak={speed:F6} m/s");
            bool settled = approach ? Vector3.Dot(at - start, forward) > .5f && initial < 5 : initial < .05f;
            t.Check(settled && supported && braking && drift < .02f && speed < .02f,
                $"{label}: initial={initial:F4} m drift10s={drift:F4} m peak={speed:F4} m/s " +
                $"supported={supported} braking={braking} sleeping={body.Sleeping}");

            if (scenario != Scenario.Restart) return;
            if (hold == Hold.Park) car.ChangeMode(DriveMode.Driver);
            at = body.Position;
            car.Command(1, 0, 0, false);
            rig.Run(2 * hz);
            t.Check(Vector3.Dot(body.Position - at, forward) > 1 && !body.Sleeping,
                $"{label}: release and drive uphill");
        }

        private static void BeyondGrip(TestContext t, int hz, Hold hold)
        {
            // tan(27 deg) > 0.44. Even four loaded tyres cannot hold this grass slope.
            var rig = OnSlope(hz, hold, DriveSurface.Grass, -27, false, out _);
            var downhill = Vector3.Transform(-Vector3.UnitZ, rig.Body.Rotation);
            var start = rig.Body.Position;
            for (int i = 0; i < 2 * hz; i++) Step(rig, hold);
            t.Check(Vector3.Dot(rig.Body.Position - start, downhill) > .5f && rig.Car.Contacts == 4,
                $"hill {hz} Hz {hold}: slide downhill beyond grass grip");
        }
    }
}
