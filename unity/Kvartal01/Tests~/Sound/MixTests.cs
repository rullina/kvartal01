using System.Text.Json;

namespace Kvartal.Sound.Tests
{
    static class MixTests
    {
        public static void Run(TestContext t)
        {
            // Reference from the real Godot Buses.apply_mix
            using (var doc = Data.Doc("golden/sound_golden.json"))
            {
                int n = 0;
                foreach (var g in doc.RootElement.GetProperty("mix").EnumerateArray())
                {
                    double duck = g.GetProperty("duck").GetDouble(), muffle = g.GetProperty("muffle").GetDouble();
                    var o = MixController.Apply(duck, muffle);
                    string tag = "mix duck=" + duck + " muffle=" + muffle;
                    t.Near(o.VolumeDb, g.GetProperty("volume_db").GetDouble(), 1e-4, tag + " dB");
                    bool on = g.GetProperty("lowpass_enabled").GetBoolean();
                    t.Check(o.LowpassEnabled == on, tag + " low-pass filter on");
                    // Godot retains the old cutoff when disabled. Compare only enabled filters.
                    if (on) t.Near(o.CutoffHz, g.GetProperty("cutoff_hz").GetDouble(), 1e-2, tag + " cutoff");
                    else t.Near(o.CutoffHz, 20000.0, 1e-9, tag + " idle cutoff 20000");
                    n++;
                }
                t.Check(n == 28, "28 reference mix samples, checked " + n);
            }

            // Strictly above 0.01
            t.Check(!MixController.Apply(0, 0.01).LowpassEnabled, "muffle 0.01 leaves filter off");
            t.Check(MixController.Apply(0, 0.0101).LowpassEnabled, "muffle 0.0101 enables filter");

            // Voice ducking rises quickly and falls slowly.
            var m = new MixController();
            var o2 = m.Update(0.01, 1.0, true);
            t.Near(m.Duck, 0.32, 1e-9, "duck rises to 0.32 in 0.01 s");
            t.Near(o2.VolumeDb, -16.0 * 0.32, 1e-9, "Mix volume at duck 0.32");
            m.Update(0.1, 1.0, true);
            t.Near(m.Duck, 1.0, 1e-9, "duck saturates at 1");
            m.Update(0.2, 1.0, false);
            t.Near(m.Duck, 0.5, 1e-9, "duck falls to 0.5 in 0.2 s");
            m.Update(10.0, 1.0, false);
            t.Near(m.Duck, 0.0, 1e-9, "duck returns to 0");

            // Audio uses real time during slow motion.
            var slow = new MixController();
            slow.Update(0.005, 0.5, true);
            t.Near(slow.Duck, 0.32, 1e-9, "at time_scale 0.5, dt=0.005 equals 0.01 real seconds");
            var zero = new MixController();
            zero.Update(0.0, 0.0, true);
            t.Near(zero.Duck, 0.0, 1e-9, "time_scale 0 avoids division by zero");

            // Concussion
            var c = new MixController();
            t.Check(!c.Concussion(0.04), "ignore strengths below 0.05");
            t.Check(!c.RingActive && c.Muffle == 0.0, "no ringing");
            t.Check(c.Concussion(0.8), "concussion 0.8 starts ringing");
            t.Check(c.RingActive, "ringing active");
            t.Near(c.Muffle, 0.8 * MixController.SmoothStep(0, 2, 2.5), 1e-9, "Initial muffle equals strength (2.5 s > 2 s, saturated).");
            t.Near(c.Muffle, 0.8, 1e-9, "initial muffle 0.8");
            var oc = c.Update(0.5, 1.0, false); // 2.0 s left
            t.Near(c.Muffle, 0.8, 1e-9, "still 0.8 with 2.0 s left");
            t.Check(oc.LowpassEnabled, "concussion low-pass filter on");
            t.Near(oc.VolumeDb, -12.0 * 0.8, 1e-9, "Mix −12 dB·muffle");
            c.Update(1.0, 1.0, false); // 1.0 s left
            t.Near(c.Muffle, 0.8 * 0.5, 1e-9, "midway through decay, smoothstep(0.5)=0.5");
            t.Near(c.RingVolumeDb, 20.0 * System.Math.Log10(0.4) - 16.0, 1e-9, "ring volume");
            c.Update(1.5, 1.0, false); // end
            t.Check(!c.RingActive && c.Muffle == 0.0, "ringing ended, muffle 0");
            var after = c.Update(0.1, 1.0, false);
            t.Check(!after.LowpassEnabled, "filter off after ringing");

            // Repeat concussion cannot reduce current muffle.
            var d = new MixController();
            d.Concussion(0.9);
            d.Update(1.0, 1.0, false);
            double before = d.Muffle;
            d.Concussion(0.1);
            t.Near(d.Muffle, before, 1e-9, "weak concussion preserves ringing: " + before);
            d.Concussion(5.0);
            t.Check(d.Muffle <= 1.0 + 1e-9, "strength capped at 1");

            // Voice reduces ringing by another 8 dB·duck.
            var e = new MixController();
            e.Concussion(1.0);
            double quiet = e.RingVolumeDb;
            e.Update(0.1, 1.0, true);
            t.Near(e.RingVolumeDb - quiet, -8.0 * e.Duck + (20.0 * System.Math.Log10(e.Muffle) - 20.0 * System.Math.Log10(1.0)), 1e-9, "quieter ringing under voice");

            c.Reset();
            t.Check(c.Duck == 0.0 && c.Muffle == 0.0 && !c.RingActive, "Reset");
        }
    }
}
