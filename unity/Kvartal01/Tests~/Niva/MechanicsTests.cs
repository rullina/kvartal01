using System.Numerics;

namespace Kvartal.Vehicles.Niva.Tests
{
    static class MechanicsTests
    {
        static bool Intact(NivaMechanics car) =>
            car.EngineLoss == 0 && car.Pull == 0 && car.FlatMask == 0 && car.BrokenLampMask == 0;

        public static void Run(TestContext t)
        {
            var car = new NivaMechanics();
            var left = new Vector3(-.79f, .54f, -1.765f);
            var right = new Vector3(.79f, .54f, -1.765f);
            var grille = new Vector3(0, .69f, -1.765f);

            for (int i = 0; i < 100; i++) car.Impact(left, 2.2);
            car.Impact(new Vector3(.79f, 1.45f, -1.765f), 20);
            car.Impact(right, double.NaN);
            car.Impact(left, double.PositiveInfinity);
            car.Shot(grille, double.NaN);
            car.Shot(grille, -25);
            car.Shot(new Vector3(float.NaN, .35f, -1.1f), 25);
            car.Shot(new Vector3(0, .69f, -9), 25);
            car.Shot(new Vector3(.79f, .35f, 0), 25);
            car.Shot(new Vector3(.79f, .80f, -1.1f), 25);
            car.Shot(new Vector3(0, .7f, 1.765f), 25);
            t.Check(Intact(car), "bumps, roof strikes, invalid hits and unrelated panels spare mechanics");

            car.Impact(left, 5);
            t.Check(car.Pull < 0 && car.Pull > -1 && car.FlatMask == 0 && car.BrokenLampMask == 1,
                "left front corner pulls left before tyre failure");
            double first = car.Pull;
            car.Impact(left, 5);
            t.Check(car.Pull < first, "tie rod damage accumulates");
            car.Impact(right, 5);
            t.Near(car.Pull, first, 1e-9, "opposite tie rod counters pull");
            car.Reset();
            car.Impact(right, 9);
            t.Check(car.Pull == 1 && car.FlatMask == 4 && car.BrokenLampMask == 4 &&
                car.EngineLoss > 0 && car.EngineLoss < 1, "hard right impact loads only that corner and engine");
            car.Reset();
            t.Check(Intact(car), "repair restores steering, engine, tyres and lamps");
            car.Impact(grille, 18);
            t.Check(car.Pull == 0 && car.EngineLoss == 1 && car.FlatMask == 0, "central crash stalls without steering bias");

            for (int i = 0; i < 4; i++)
            {
                int side = i < 2 ? -1 : 1;
                int end = i % 2 == 0 ? -1 : 1;
                int bit = 1 << i;
                car.Reset();
                var tyre = new Vector3(side * .79f, .346f, end * 1.1f);
                car.Shot(tyre, 25);
                double bias = car.Pull;
                car.Shot(tyre, 25);
                t.Check(car.FlatMask == bit && bias * side > 0 && car.Pull == bias &&
                    car.BrokenLampMask == 0 && car.EngineLoss == 0, "isolated tyre, repeat shot " + i);

                car.Reset();
                var lamp = new Vector3(side * (end < 0 ? .571f : .470f), .70f, end * 1.765f);
                car.Shot(lamp, 25);
                t.Check(car.BrokenLampMask == bit && car.FlatMask == 0 && car.EngineLoss == 0 && car.Pull == 0,
                    "isolated lamp on box face " + i);
            }

            car.Reset();
            car.Shot(new Vector3(0, 1.45f, -1.24f), 25);
            t.Check(car.EngineLoss == .25, "hood hit at top of chassis collider");
            for (int i = 2; i <= 4; i++)
            {
                car.Shot(grille, 25);
                t.Check(car.EngineLoss == .25 * i, "progressive grille damage " + i);
            }
            car.Shot(grille, 25);
            t.Check(car.EngineLoss == 1 && car.FlatMask == 0 && car.BrokenLampMask == 0 && car.Pull == 0,
                "engine loss capped and local");
            car.Reset();
            t.Check(Intact(car), "repair after engine failure");
        }
    }
}
