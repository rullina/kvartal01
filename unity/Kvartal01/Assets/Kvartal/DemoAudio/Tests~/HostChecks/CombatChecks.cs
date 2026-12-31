using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Kvartal.DemoAudio;

static class CombatChecks
{
    // Deterministic PCM and source-gain analysis, independent of Unity or an audio device.
    internal static void Run(Action<bool, string> check, [CallerFilePath] string caller = "")
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(caller), "../../../../../../.."));
        var data = new Dictionary<CombatCue, (float[] Pcm, int Rate)>();
        var expected = new[] { CombatCue.Mechanism, CombatCue.MagOut, CombatCue.MagIn, CombatCue.Slide,
            CombatCue.Reload, CombatCue.Glass, CombatCue.Metal };

        foreach (var cue in Enum.GetValues<CombatCue>())
        {
            var synth = CombatSignal.Render(cue);
            double rms = Math.Sqrt(synth.Average(x => (double)x * x));
            check(synth[0] == 0 && synth[^1] == 0 && rms > .01 &&
                  synth.All(x => Math.Abs(x) <= .91f) && synth.SequenceEqual(CombatSignal.Render(cue)),
                  $"fallback {cue} duration={synth.Length * 1000 / CombatSignal.Rate} ms RMS={rms:F4}");
            bool bank = CombatRecordingBank.TryRender(cue, root, false, out var samples);
            check(bank == expected.Contains(cue) && (!bank || (samples.All(float.IsFinite) &&
                  Math.Abs(samples.Max(x => Math.Abs(x)) - .88f) < .0001)),
                  $"stock {cue} from {(bank ? "verified WAV" : "synthesis")}");
            data[cue] = bank ? (samples, CombatRecordingBank.Rate) : (synth, CombatSignal.Rate);
        }

        check(CombatMix.Contact("metal") == CombatCue.Metal && CombatMix.Local("metal") == CombatCue.Reload &&
              CombatMix.Spatial("metal") == null, "reload and metal impact do not share a route");
        check(CombatMix.Contact("glass") == null && CombatMix.Spatial("glass_break") == CombatCue.Glass,
              "only the pane can trigger a break");
        check(CombatMix.Contact("concrete") == CombatMix.Contact("stone") &&
              CombatMix.Contact("fence") == CombatCue.Wood && CombatMix.Contact("car") == CombatCue.Metal &&
              CombatMix.Contact("water") == null, "surface aliases and delegation");
        check(CombatMix.For(CombatCue.Mechanism).Delay == .028f &&
              CombatMix.For(CombatCue.Reflection).Delay == .082f &&
              CombatMix.For(CombatCue.Gear).Delay == .036f, "ordered mechanical, reflected and gear layers");
        check(Math.Abs(CombatMix.Level(-18) - .1258925) < .00001 && CombatMix.Level(6) == 1 &&
              CombatMix.Level(float.NaN) == 0, "dB conversion and safe ceiling");

        check(CombatMix.For(CombatCue.PlayerHit).Range == 0 &&
              CombatMix.Spatial("vehicle_damage") == CombatCue.VehicleDamage &&
              CombatMix.For(CombatCue.VehicleDamage).Range == 38 &&
              CombatMix.Local("vehicle_damage") == null, "local player and spatial chassis stay separate");
        check(CombatMix.HitPan(-1) == -.65f && CombatMix.HitPan(.5f) == .325f &&
              CombatMix.HitPan(7) == .65f && CombatMix.HitPan(float.NaN) == 0,
              "stereo pan is signed, bounded and finite");
        check(!CombatMix.HitLevel(0, true, false, out _) &&
              !CombatMix.HitLevel(-1, true, true, out _) &&
              !CombatMix.HitLevel(double.NaN, true, true, out _) &&
              !CombatMix.HitLevel(double.PositiveInfinity, true, true, out _) &&
              !CombatMix.HitLevel(12, false, false, out _) &&
              CombatMix.HitLevel(.1, false, true, out var final) && final == 0,
              "invalid losses and directionless drain stay silent until a valid lethal loss");
        check(CombatMix.HitLevel(1, true, false, out var light) &&
              CombatMix.HitLevel(15, true, false, out var mid) &&
              CombatMix.HitLevel(100, true, false, out var heavy) &&
              light < mid && mid == -5 && heavy == 0, "damage gain rises to a 30 HP ceiling");

        float ceiling = CombatMix.CourtyardTrim *
            (Mix.BedMax + Mix.StepMax + Mix.MotorMax + Mix.RoadMax + Mix.BrakeMax) + CombatMix.EventBudget;
        check(ceiling < 1f && Enumerable.Range(1, 12).Select(n => n * .45f)
              .All(sum => sum * CombatMix.Trim(sum) <= CombatMix.EventBudget + 1e-6f),
              $"source gain upper bound for five courtyard and twelve event voices: {ceiling:F4}");

        // Mono reference, unity pitch, no distance loss, effects or interpolation gain.
        // Place the first 0.49 s of all signals at their nominal delays with fixed onset gains.
        float Peak(IEnumerable<CombatCue> events, bool courtyard)
        {
            var output = new float[(int)(CombatSignal.Rate * .49)];
            void Add((float[] Pcm, int Rate) clip, float volume, float delay = 0)
            {
                int start = (int)Math.Round(delay * CombatSignal.Rate);
                for (int i = start; i < output.Length; ++i)
                {
                    int index = (int)((long)(i - start) * clip.Rate / CombatSignal.Rate);
                    if (index >= clip.Pcm.Length) break;
                    output[i] += volume * clip.Pcm[index];
                }
            }
            float trim = CombatMix.Trim(events.Sum(c => CombatMix.For(c).Gain));
            foreach (var cue in events)
            {
                var mix = CombatMix.For(cue);
                Add(data[cue], mix.Gain * trim, mix.Delay);
            }
            if (courtyard)
            {
                void Car(string file, float volume)
                {
                    using var stream = File.OpenRead(Path.Combine(root, "audio/cars", file));
                    if (!PackagedAudio05E.TryDecode(stream, out var rate, out var pcm)) throw new IOException(file);
                    Add((pcm, rate), volume * CombatMix.CourtyardTrim);
                }
                Add((PreviewSignal.Render(Voice.Ambience), PreviewSignal.Rate), Mix.BedMax * CombatMix.CourtyardTrim);
                Add((PreviewSignal.Render(Voice.HardStep), PreviewSignal.Rate), Mix.StepMax * CombatMix.CourtyardTrim);
                Car("idle.wav", Mix.MotorMax);
                Car("asphalt.wav", Mix.RoadMax);
                Car("pads.wav", Mix.BrakeMax);
            }
            return output.Max(x => Math.Abs(x));
        }
        var pistol = new[] { CombatCue.Pistol, CombatCue.Mechanism, CombatCue.Reflection };
        var full = pistol.Concat(pistol).Concat(new[] { CombatCue.Stone, CombatCue.Glass,
            CombatCue.Step, CombatCue.Gear, CombatCue.Reply, CombatCue.Casing }).ToArray();
        var damage = full.Take(10).Concat(new[] { CombatCue.PlayerHit, CombatCue.VehicleDamage }).ToArray();
        float damagePeak = Peak(damage, true);
        check(damagePeak > .01 && damagePeak < ceiling,
              $"offline mono damage mix with 12+5 coincident voices peak={damagePeak:F5}");
        float one = Peak(pistol, false), together = Peak(full, true);
        check(one > .1 && one < 1 && together > .01 && together < ceiling,
              $"offline mono PCM peaks, one PM={one:F5}, 12+5 coincident onsets={together:F5} (no Unity output)");
    }
}
