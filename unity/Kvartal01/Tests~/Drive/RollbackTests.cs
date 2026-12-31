using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class RollbackTests
    {
        public static void Run(TestContext t)
        {
            CheckHandbrakeRate(t);
            foreach (int hz in new[] { 30, 50, 60, 120 })
            {
                foreach (int sign in new[] { 1, -1 })
                {
                    CheckBrakes(t, hz, sign);
                    foreach (bool locked in new[] { false, true })
                    foreach (double pedal in new[] { .55, 1.0 })
                        CheckGrade(t, hz, sign, locked, pedal);
                }
                CheckShift(t, hz, true);
                CheckGripChange(t, hz, false);
                CheckGripChange(t, hz, true);
                foreach (bool locked in new[] { false, true })
                foreach (int lifted in new[] { 1, 2, 1 | 8 }) // FL, RL, FL + RR
                    CheckPartialLift(t, hz, locked, lifted);
                CheckShift(t, hz, false);
            }
        }

        private static Rig Hill(int hz, int sign, float degrees, bool locked, DriveSurface surface, double settle = .36)
        {
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = spec.SelectableCenterLock = true;
            var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, sign * degrees * MathF.PI / 180);
            var ground = new PlaneGround { Normal = Vector3.Transform(Vector3.UnitY, tilt), SurfaceKind = (int)surface };
            var rig = new Rig(spec, ground, Vector3.Zero, 1.0 / hz);
            rig.Body.Rotation = tilt;
            rig.Body.SetPosition(Vector3.Zero);
            var car = rig.Car;
            car.ChangeMode(DriveMode.Driver);
            car.Gear = sign;
            car.Command(0, 0, 0, true);
            if (!car.TryToggleRange()) throw new InvalidOperationException("low range");
            rig.Run((int)Math.Ceiling(settle * hz));
            if (locked && !car.TryToggleCenterLock()) throw new InvalidOperationException("centre lock");
            rig.Run((int)Math.Ceiling(settle * hz));
            return rig;
        }

        private static void CheckHandbrakeRate(TestContext t)
        {
            // Compare equal handbrake times on both sides of the grip limit.
            foreach (float grade in new[] { 23.5f, 24f })
            foreach (int sign in new[] { 1, -1 })
            foreach (bool locked in new[] { false, true })
            {
                double slow = double.PositiveInfinity, fast = double.NegativeInfinity;
                foreach (int hz in new[] { 30, 50, 60, 120 })
                {
                    var rig = Hill(hz, sign, grade, locked, DriveSurface.Grass, .4);
                    var surface = (PlaneGround)rig.Car.Ground;
                    var downhill = Vector3.Cross(Vector3.UnitX, surface.Normal) * sign;
                    double v = Vector3.Dot(rig.Body.LinearVelocity, downhill);
                    Console.WriteLine($"[handSlope] {hz} Hz grade={grade} sign={sign} locked={locked} v={v:F5}");
                    t.Check(v > .01 && rig.Car.Hand && rig.Car.LowRange && rig.Car.Gear == sign &&
                        rig.Car.CenterLocked == locked && rig.Car.Contacts == 4, "grass slide before throttle");
                    slow = Math.Min(slow, v);
                    fast = Math.Max(fast, v);
                }
                t.Check(fast - slow < .025, $"handbrake rate spread grade={grade} sign={sign} lock={locked} range={fast-slow:F5}");
            }
        }

        private static void CheckBrakes(TestContext t, int hz, int sign)
        {
            var rig = Hill(hz, sign, 12, false, DriveSurface.Dry);
            var car = rig.Car;
            string id = $"[lowBrake] {hz} Hz gear={sign}";
            car.Command(1, 1, 0, false);
            rig.Run(hz);
            t.Check(Math.Abs(car.Speed) < .01 && car.Gas == 0, id + " full service hold");
            // 5% of 12.6 kN, even with rolling resistance, cannot hold a 12 degree grade.
            car.Command(.05, .05, 0, false);
            rig.Run(hz);
            double light = sign * car.Speed;
            t.Check(light < -.5 && car.Gas == 0 && car.Gear == sign, id + " light brake permits rollback");
            car.Command(1, 1, 0, false);
            rig.Run(hz);
            var stopped = rig.Body.Position;
            rig.Run(hz);
            t.Check(Math.Abs(car.Speed) < .01 && car.Gear == sign && (rig.Body.Position - stopped).Length() < .02,
                $"{id} arrest rollback v={car.Speed:F4}, gear={car.Gear}");
            car.Command(0, 0, 0, false);
            rig.Run(hz);
            double coast = sign * car.Speed;
            t.Check(coast < light && car.Brake == 0 && car.Gear == sign, id + " coast after release");
            car.Command(0, 0, 0, true);
            // In reverse the handbrake acts on the lighter uphill axle.
            rig.Run(hz);
            t.Check(sign * car.Speed > coast + .3, id + " handbrake slows rollback");
            rig.Run(3 * hz);
            t.Check(Math.Abs(car.Speed) < .01 && car.Hand, $"{id} handbrake catches rollback speed={car.Speed:F4}");
            car.Command(sign > 0 ? 1 : 0, sign < 0 ? 1 : 0, 0, false);
            rig.Run(hz);
            t.Check(sign * car.Speed > 1 && car.Brake == 0 && car.Gear == sign, id + " drive after release");
            Console.WriteLine($"{id} light={light:F3} m/s release={sign * car.Speed:F3} m/s");
        }

        private static void CheckGrade(TestContext t, int hz, int sign, bool locked, double pedal)
        {
            string id = $"[lowGrass] {hz} Hz gear={sign} locked={locked} pedal={pedal}";
            foreach (int degrees in new[] { 22, 24 })
            {
                var rig = Hill(hz, sign, degrees, locked, DriveSurface.Grass);
                var car = rig.Car;
                car.Command(sign > 0 ? pedal : 0, sign < 0 ? pedal : 0, 0, false);
                rig.Run(6 * hz);
                double travel = 0;
                bool supported = true;
                for (int i = 0; i < 2 * hz; ++i)
                {
                    rig.Tick();
                    supported &= car.Contacts == 4 && car.CenterLocked == locked && car.Gear == sign;
                    travel += sign * car.Speed * rig.Dt;
                }
                // tan(22°) + rolling > grip. At 24° the slope alone exceeds grip.
                t.Check(supported && car.LowRange && car.Rpm < 4500 && travel < .025,
                    $"{id} {degrees} deg unsupported ascent over last 2 s: {travel:F3} m");
                if (degrees == 24) t.Check(travel < -.1, id + " slide beyond grass grip");
                if (locked && pedal == 1 && sign > 0)
                    Console.WriteLine($"{id} grade={degrees} tail={travel:F3} m");
            }
        }

        // Contact loss and a change of surface must affect this tick's
        // upshift, even when the last frame had four dry loaded tyres.
        private static void CheckGripChange(TestContext t, int hz, bool inAir)
        {
            var rig = Hill(hz, 1, inAir ? 0 : 20, false, DriveSurface.Dry);
            var hill = (PlaneGround)rig.Car.Ground;
            var car = rig.Car;
            rig.Body.LinearVelocity = Vector3.Cross(Vector3.UnitX, -hill.Normal) * 6.65f;
            car.Command(1, 0, 0, false);
            car.Gas = 1;
            string id = $"[lowTransition] {hz} Hz airborne={inAir}";
            t.Check(car.Contacts == 4 && car.Gear == 1 && car.Shift == 0, id + " initial support");
            if (inAir) hill.Point = -10 * Vector3.UnitY;
            else hill.SurfaceKind = (int)DriveSurface.Grass;
            rig.Tick();
            t.Check(car.Contacts == (inAir ? 0 : 4) && car.Gear == 1 && car.Shift == 0,
                id + " keep first when available drive drops");
            if (inAir)
            {
                rig.Tick();
                t.Check(car.Contacts == 0 && car.Gear == 1 && car.Shift == 0, id + " no shift while airborne");
            }
            hill.Point = Vector3.Zero;
            hill.SurfaceKind = (int)DriveSurface.Dry;
            rig.Run(hz);
            t.Check(car.Contacts == 4 && car.Gear >= 2, id + " shift after recovery");
        }

        private static void CheckPartialLift(TestContext t, int hz, bool locked, int lifted)
        {
            var spec = DriveSpec.Niva();
            spec.OpenAxleDifferentials = spec.SelectableCenterLock = true;
            var stand = new AxleTorqueTests.Stand(spec);
            var car = stand.Car;
            double dt = 1.0 / hz;
            string id = $"[lowLift] {hz} Hz locked={locked} lifted={lifted}";
            car.ChangeMode(DriveMode.Driver);
            car.Command(0, 0, 0, true);
            t.Check(car.TryToggleRange(), id + " low range");
            for (int i = 0; i < hz; ++i) car.Step(dt);
            if (locked)
            {
                t.Check(car.TryToggleCenterLock(), id + " select centre lock");
                for (int i = 0; i < hz; ++i) car.Step(dt);
            }
            t.Check(car.Contacts == 4 && car.Shift == 0 && car.Gear == 1, id + " initial support");

            // Cross the full-throttle upshift threshold on the same tick the pads drop.
            stand.Air = lifted;
            stand.LinearVelocity = -5.8f * Vector3.UnitZ;
            car.Command(1, 0, 0, false);
            car.Gas = 1;
            car.Step(dt);
            bool diagonal = lifted == (1 | 8);
            bool canShift = locked && !diagonal;
            t.Check(car.Contacts == (diagonal ? 2 : 3) && car.LowRange && car.CenterLocked == locked,
                id + " actual pad loss and transfer state");
            t.Check(car.Gear == (canShift ? 2 : 1) && (car.Shift > 0) == canShift,
                $"{id} shift requires a driven axle, gear={car.Gear} shift={car.Shift:F2}");
            stand.Air = 0;
            car.Step(dt);
            t.Check(car.Contacts == 4 && car.Gear == 2 && car.Shift > 0, id + " upshift with grip restored");
        }

        private static void CheckShift(TestContext t, int hz, bool mud)
        {
            var rig = Hill(hz, 1, mud ? 14 : 20, false, mud ? DriveSurface.Dry : DriveSurface.Grass);
            var car = rig.Car;
            if (mud) car.MudAt = p => p.X < 0 ? 1 : 0;
            rig.Run(hz);
            var hill = (PlaneGround)car.Ground;
            var uphill = Vector3.Cross(Vector3.UnitX, -hill.Normal);
            rig.Body.LinearVelocity = uphill * 6.65f;
            double resistance = rig.Spec.Kg * 9.8 * uphill.Y;
            double weakest = double.PositiveInfinity;
            foreach (var wheel in car.Wheels)
            {
                // With an open centre and open axles, all four tyres share the weakest limit.
                double grip = wheel.Mud > .9 ? .28 : rig.Spec.Grip[wheel.Surface];
                weakest = Math.Min(weakest, grip * wheel.LoadN);
                resistance += wheel.LoadN * (rig.Spec.Rolling[wheel.Surface] + .082 * wheel.Mud);
            }
            car.Command(1, 0, 0, false);
            car.Gas = 1;
            rig.Tick();
            string id = $"[lowShift] {hz} Hz mud={mud}";
            Console.WriteLine($"{id} gear={car.Gear} limit={4 * weakest:F0} N load={resistance:F0} N");
            t.Check(4 * weakest < resistance, id + " load exceeds open-centre grip");
            t.Check(car.Gear == 1 && car.Shift == 0 && car.Contacts == 4 &&
                (!mud || (car.Wheels[0].Mud > .9 && car.Wheels[2].Mud == 0)), id + " no tyre reserve for second");
            hill.SurfaceKind = (int)DriveSurface.Dry;
            car.MudAt = null;
            car.ClearMud();
            rig.Run(hz);
            t.Check(car.Gear >= 2 && car.Speed > 4 && !car.CenterLocked, id + " shift when grip returns");
        }
    }
}
