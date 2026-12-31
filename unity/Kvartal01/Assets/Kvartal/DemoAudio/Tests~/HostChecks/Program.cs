using System;
using System.IO;
using Kvartal.DemoAudio.Editor;
using Kvartal.DemoAudio;

class Program
{
    static int count;
    static void Check(bool ok, string label)
    { if (!ok) throw new Exception(label); ++count; Console.WriteLine("PASS " + label); }

    static void Main(string[] wavs)
    {
        var wav = FixtureWave();
        Check(ValidWave(wav), "minimal mono PCM16 wave accepted");
        Check(!ValidWave(new byte[44]) && !ValidWave(wav[..^1]), "non-WAV and truncated WAV rejected");
        byte[] changed = (byte[])wav.Clone();
        changed[22] = 2; // stereo without updating the other fields
        Check(!ValidWave(changed), "mismatched channel count rejected");
        changed = (byte[])wav.Clone();
        changed[40] = 255; // data chunk extends past RIFF
        Check(!ValidWave(changed), "out-of-bounds data chunk rejected");
        foreach (string path in wavs)
        {
            using var file = File.OpenRead(path);
            LocalWave.RequireMonoPcm16(file);
            Check(true, "repository clip format " + Path.GetFileName(path));
        }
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
        CheckEngineRpm();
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
        CombatChecks.Run(Check);
        Console.WriteLine($"{count} host checks passed (pure production C#, not Unity).");
    }

    static void CheckEngineRpm()
    {
        VehicleMix Sample(float? rpm, int gear = 2, float speed = 6f) =>
            Mix.Vehicle(true, speed, gear, .5f, true, false, rpm);
        bool SameRoadAndBrake(VehicleMix a, VehicleMix b) =>
            a.Road == b.Road && a.RoadPitch == b.RoadPitch && a.Brake == b.Brake && a.Blend == b.Blend;

        // Rounded Niva shaft speeds at 6 m/s with no slip.
        var first = Sample(2844, 1);
        var second = Sample(1627);
        var reduced = Sample(2896);
        Check(first.MotorPitch > second.MotorPitch, "upshift lowers pitch at fixed speed");
        Check(reduced.MotorPitch > second.MotorPitch, "low range raises pitch in the same gear at fixed speed");
        Check(first.MotorPitch == Sample(2844).MotorPitch && first.MotorPitch == Sample(2844, -1, -3).MotorPitch,
              "gear change and reverse cannot override measured RPM");
        var legacy = Mix.Vehicle(true, 6, 2, .5f, true, false);
        Check(legacy.MotorPitch == Sample(null).MotorPitch, "missing RPM retains speed and gear fallback");
        Check(SameRoadAndBrake(legacy, first) && SameRoadAndBrake(legacy, reduced), "RPM affects only the engine");
        Check(Math.Abs(Sample(3475).MotorPitch - 1.17f) < .00001f, "midrange RPM maps to midpoint pitch");
        Check(Sample(1).MotorPitch == Sample(850).MotorPitch && Math.Abs(Sample(850).MotorPitch - .80f) < .00001f &&
              Sample(9000).MotorPitch == Sample(6100).MotorPitch && Math.Abs(Sample(6100).MotorPitch - 1.54f) < .00001f,
              "positive RPM clamps at idle and redline");
        Check(second.Motor > 0 && reduced.Motor > 0 && Sample(9000).Motor <= Mix.MotorMax, "engine gain stays bounded");
        foreach (float rpm in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            var stopped = Sample(rpm);
            Check(stopped.Motor == 0 && Mix.Finite(stopped.MotorPitch) && SameRoadAndBrake(legacy, stopped),
                  $"invalid or stopped engine ({rpm} RPM) mutes only the motor");
        }
        var off = Mix.Vehicle(false, 6, 2, .5f, true, false, 2844f);
        Check(off.Motor == 0 && off.Road == 0 && off.Brake == 0, "RPM cannot reactivate an unoccupied car");
    }

    static bool ValidWave(byte[] data)
    {
        using var s = new MemoryStream(data);
        try { LocalWave.RequireMonoPcm16(s); return true; }
        catch (InvalidDataException) { return false; }
    }

    static byte[] FixtureWave()
    {
        using var s = new MemoryStream();
        using var w = new BinaryWriter(s);
        w.Write(0x46464952u); w.Write(38u); w.Write(0x45564157u); // RIFF / WAVE
        w.Write(0x20746D66u); w.Write(16u); w.Write((ushort)1); w.Write((ushort)1);
        w.Write(44100u); w.Write(88200u); w.Write((ushort)2); w.Write((ushort)16);
        w.Write(0x61746164u); w.Write(2u); w.Write((short)128);
        return s.ToArray();
    }
}
