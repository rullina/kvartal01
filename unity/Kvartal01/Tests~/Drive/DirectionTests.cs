using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    public static class DirectionTests
    {
        private static Rig NewCar(int gear = 1)
        {
            var rig = new Rig(DriveSpec.Niva(), new PlaneGround(), Vector3.Zero, 0.02);
            rig.Car.ChangeMode(DriveMode.Driver);
            rig.Car.Gear = gear;
            return rig;
        }

        public static void Run(TestContext t)
        {
            foreach (int gear in new[] { 1, -1 })
            {
                BothPedals(t, gear, 0);
                BothPedals(t, gear, 1);
                StallWhileBraking(t, gear);
                Hold(t, gear);
            }
            EngineFailure(t);
            var sliding = NewCar();
            sliding.Car.Command(0, 1, 0, false);
            for (int i = 0; i < 40; ++i)
            {
                sliding.Body.LinearVelocity = new Vector3(2f, 0, 0);
                sliding.Car.Step(.02);
            }
            t.Check(sliding.Car.Gear == 1 && sliding.Car.Brake == 1, "direction: sliding sideways cannot select reverse");
        }

        private static void EngineFailure(TestContext t)
        {
            var rig = NewCar();
            var car = rig.Car;
            car.Command(0, 1, 0, false);
            rig.Run(17);
            car.SetDamage(1, 0, 0);
            rig.Run(40);
            t.Check(car.Gear == 1 && car.Brake == 1, "direction: stall cancels a pending shift");
            car.SetDamage(0, 0, 0);
            rig.Run(17);
            t.Check(car.Gear == 1, "direction: repair requires a fresh hold");
            rig.Tick();
            t.Check(car.Gear == -1 && car.Gas > 0, "direction: selection resumes after repair");

            rig = NewCar();
            car = rig.Car;
            car.SetDamage(1, 0, 0);
            car.Command(0, 1, 0, false);
            rig.Run(18);
            t.Check(car.Gear == -1 && car.Rpm == 0 && car.Gas == 0, "direction: unpowered preselection");
            car.Command(1, 0, 0, false);
            rig.Run(40);
            t.Check(car.Gear == -1 && car.Brake == 1, "direction: no second unpowered shift");
        }

        private static void BothPedals(TestContext t, int gear, double loss)
        {
            var rig = NewCar(gear);
            var car = rig.Car;
            car.SetDamage(loss, 0, 0);
            car.Command(1, 1, 0, false);
            bool held = true;
            for (int i = 0; i < 125; i++)
            {
                rig.Tick();
                held &= car.Gear == gear && car.Gas == 0 && (i < 12 || car.Brake == 1);
            }
            t.Check(held, $"direction: both pedals hold gear and pressure, gear={gear} loss={loss}");
        }

        private static void StallWhileBraking(TestContext t, int gear)
        {
            var rig = NewCar(gear);
            var car = rig.Car;
            rig.Body.LinearVelocity = new Vector3(0, 0, -5 * gear);
            car.SetDamage(1, 0, 0);
            car.Command(gear < 0 ? 1 : 0, gear > 0 ? 1 : 0, 0, false);
            rig.Run(125);
            t.Check(car.Gear == gear && car.Brake == 1 && car.Rpm == 0 && Math.Abs(car.Speed) < 0.1,
                $"direction: failed engine keeps the brake through the stop, gear={gear}");
        }

        private static void Hold(TestContext t, int gear)
        {
            var rig = NewCar(gear);
            var car = rig.Car;
            void Opposite(bool hand) => car.Command(gear < 0 ? 1 : 0, gear > 0 ? 1 : 0, 0, hand);
            Opposite(false);
            rig.Run(15);
            car.Command(1, 1, 0, false);
            rig.Tick();
            Opposite(false);
            rig.Run(15);
            t.Check(car.Gear == gear && car.Brake == 1, "direction: overlap cancels a partial hold");
            Opposite(true);
            rig.Run(40);
            t.Check(car.Gear == gear && car.Hand, "direction: handbrake blocks a shift");
            Opposite(false);
            rig.Run(17);
            t.Check(car.Gear == gear && car.Brake == 1, "direction: still braking at 0.34 s");
            rig.Tick();
            t.Check(car.Gear == -gear && car.Brake == 0 && car.Gas > 0, "direction: shift at 0.36 s");
            rig.Run(50);
            t.Check(car.Gear == -gear && car.Speed * gear < -0.5, "direction: held key drives the new gear");
        }
    }
}
