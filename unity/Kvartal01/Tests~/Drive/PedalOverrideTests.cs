using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive.Tests
{
    internal static class PedalOverrideTests
    {
        enum Stop { Opposite, Both, Hand, Park, Coast }

        public static void Run(TestContext t)
        {
            foreach (int hz in new[] { 30, 50, 60, 120 })
                foreach (int sign in new[] { 1, -1 })
                    foreach (int model in new[] { 0, 1, 2 })
                        foreach (Stop stop in Enum.GetValues(typeof(Stop)))
                            FromPower(t, hz, sign, model, stop);
        }

        static void FromPower(TestContext t, int hz, int sign, int model, Stop stop)
        {
            var spec = model == 2 ? DriveSpec.Uaz() : DriveSpec.Niva();
            spec.OpenAxleDifferentials = model != 2;
            var rig = new Rig(spec, new PlaneGround(), Vector3.Zero, 1.0 / hz);
            var car = rig.Car;
            car.ChangeMode(DriveMode.Driver);
            car.Gear = sign;
            if (model == 1) car.TryToggleRange();
            car.Command(sign > 0 ? 1 : 0, sign < 0 ? 1 : 0, 0, false);
            rig.Run(hz);
            double at = -sign * rig.Body.LinearVelocity.Z;
            string id = $"pedals {hz} Hz model={model} gear={sign} {stop}";
            t.Check(car.Gas > .99 && at > .5 && car.Gear == sign, id + " powered approach");
            if (stop == Stop.Park) car.ChangeMode(DriveMode.Park);
            else if (stop == Stop.Both) car.Command(1, 1, 0, false);
            else if (stop == Stop.Opposite) car.Command(sign < 0 ? 1 : 0, sign > 0 ? 1 : 0, 0, false);
            else car.Command(0, 0, 0, stop == Stop.Hand);
            rig.Tick();
            if (stop == Stop.Coast)
            {
                t.Check(car.Gas > 0 && car.Gas < 1 && car.Brake == 0, id + " gradual lift");
                return;
            }
            double gas = car.Gas;
            double peak = -sign * rig.Body.LinearVelocity.Z;
            for (int i = 1; i < hz / 5; ++i)
            {
                rig.Tick();
                peak = Math.Max(peak, -sign * rig.Body.LinearVelocity.Z);
            }
            if (model == 1 && hz == 50 && sign > 0)
                Console.WriteLine($"[pedals] {stop} entry={at:F3} peak={peak:F3} firstGas={gas:F3}");
            t.Check(gas == 0 && peak <= at + .001 && car.Gear == sign,
                $"{id} after full throttle: gas={gas:F3} extra={peak-at:F4} m/s");
        }
    }
}
