using System;
using Kvartal.DemoAudio;

class Program
{
    static int count;
    static void Check(bool ok, string label)
    { if (!ok) throw new Exception(label); ++count; Console.WriteLine("PASS " + label); }

    static void Main()
    {
        var gait = new StepClock();
        bool Step(float x, float z = 0, bool grounded = true, bool seated = false) =>
            gait.Advance(x, z, grounded, seated, .75f, 3f);
        Check(!Step(100) && !Step(100) && !Step(100.5f) && Step(100.75f), "grounded horizontal distance, no idle timer");
        Check(!Step(100.75f, .3f) && Step(100.75f, .76f), "lateral displacement also counts");
        Check(!Step(102, 0, false) && !Step(103) && !Step(103.2f), "flight breaks continuity; landing does not stamp");
        Check(!Step(110, 0, true, true) && !Step(114, 0, true, true) && !Step(114), "passenger never walks; dismount re-primes");
        Check(!Step(-50) && !Step(-50) && Step(-49.2f), "teleport cut clears carried distance");
        gait.Reset();
        Check(!gait.Advance(0, 0, true, false, float.NaN, float.NaN) && gait.Advance(.8f, 0, true, false, float.NaN, float.NaN), "non-finite settings fall back");
        Check(!Step(float.NaN) && !Step(0), "bad position does not poison the next frame");
        var off = Mix.Vehicle(false, 15, 3, 1, true, false);
        Check(off.Motor == 0 && off.Road == 0 && off.Brake == 0, "no driver, no loops");
        var idle = Mix.Vehicle(true, 0, 0, 1, true, false);
        Check(idle.Motor > 0 && idle.Road == 0 && idle.Brake == 0, "idle motor, stationary tyres and brake silent");
        var low = Mix.Vehicle(true, 5, 1, 1, true, false);
        var high = Mix.Vehicle(true, 5, 4, 1, true, false);
        Check(low.MotorPitch > high.MotorPitch && low.Road > 0 && low.Brake > 0, "gear and moving brake affect mix");
        var inside = Mix.Vehicle(true, 5, 1, 1, true, true);
        Check(inside.Blend < low.Blend && inside.Road < low.Road && inside.Motor < low.Motor, "cabin quieter and less spatial than exterior");
        var air = Mix.Vehicle(true, 12, 1, 1, false, false);
        Check(air.Motor > 0 && air.Road == 0 && air.Brake == 0, "airborne wheels do not scrape or brake");
        Check(Mix.Vehicle(true, -5, -1, 0, true, false).Road > 0, "reversing rolls");
        Check(Mix.Vehicle(true, 10, 2, 0, true, false).Brake == 0, "speed alone never implies braking");
        Check(Mix.Vehicle(true, float.NaN, 1, 1, true, true).Motor == 0, "invalid speed fails silent");
        float max = 0; int states = 0;
        foreach (bool drive in new[] {false, true}) foreach (bool contact in new[] {false, true})
        foreach (bool cabin in new[] {false, true}) for (int g = -1; g <= 6; ++g)
        for (int speed = -42; speed <= 42; ++speed) for (int b = -1; b <= 3; ++b)
        {
            var m = Mix.Vehicle(drive, speed, g, b * .5f, contact, cabin);
            max = Math.Max(max, Mix.BedMax + Mix.StepMax + m.Motor + m.Road + m.Brake);
            ++states;
        }
        Check(max <= .831f, $"five-voice linear source-gain ceiling {max:F3} over {states} cases");
        foreach (Voice v in Enum.GetValues(typeof(Voice)))
        {
            float[] samples = PreviewSignal.Render(v); double power = 0, peak = 0;
            foreach (var n in samples) { power += n * n; peak = Math.Max(peak, Math.Abs(n)); }
            double rms = Math.Sqrt(power / samples.Length);
            bool oneshot = v == Voice.HardStep || v == Voice.GrassStep || v == Voice.GravelStep;
            double seam = Math.Abs(samples[0] - samples[samples.Length - 1]);
            Check(rms > .015 && peak <= 1 && (oneshot || seam < .20),
                  $"original {v}: RMS={rms:F3}, peak={peak:F3}, boundary delta={seam:F3}");
        }
        Console.WriteLine($"{count} host checks passed (pure production C#, not Unity).");
    }
}
