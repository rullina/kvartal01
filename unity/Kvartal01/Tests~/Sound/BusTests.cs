using System.Collections.Generic;
using System.Linq;

namespace Kvartal.Sound.Tests
{
    static class BusTests
    {
        public static void Run(TestContext t)
        {
            var table = Data.Load<BusTable>("data/audio_buses.json");
            var errors = table.Validate();
            foreach (var e in errors) t.Check(false, "validate: " + e);
            t.Check(errors.Count == 0, "valid bus table");
            t.Check(table.buses.Count == 28 && table.bus_count == 28, "28 buses");
            t.Check(table.buses[0].name == "Master", "Master comes first");

            // Group tree paths
            t.Check(table.GroupPath("Cars") == "Master/Mix/World/Cars", "Cars path: " + table.GroupPath("Cars"));
            t.Check(table.GroupPath("HiddenGuns") == "Master/Mix/Guns/HiddenGuns", "HiddenGuns path");
            t.Check(table.GroupPath("Rain_Metal") == "Master/Mix/Ambience/Rain_Metal", "Rain_Metal path");
            t.Check(table.GroupPath("Voice") == "Master/Voice", "Voice bypasses Mix");
            t.Check(table.GroupPath("UI") == "Master/UI", "UI bypasses Mix");
            t.Check(table.GroupPath("Music") == "Master/Music", "Music defaults to Master for an empty send");
            t.Check(table.GroupPath("HiddenHeli") == "Master/Mix/World/Heli/HiddenHeli", "HiddenHeli path");

            // Occluded buses
            t.Check(table.occluded.Count == 4, "4 occluded pairs");
            t.Check(table.OccludedBusFor("World") == "Occluded", "World → Occluded");
            t.Check(table.OccludedBusFor("Heli") == "HiddenHeli", "Heli → HiddenHeli");
            t.Check(table.OccludedBusFor("Cars") == null, "Cars has no occluded bus");
            foreach (var p in table.occluded)
            {
                var b = table.Find(p.bus);
                t.Near(b.volume_db, -7.0, 1e-6, p.bus + " −7 dB");
                t.Check(b.effects.Count == 1 && b.effects[0].type == "AudioEffectLowPassFilter", p.bus + " one low-pass filter");
                float hz, res;
                b.effects[0].TryGet("cutoff_hz", out hz); b.effects[0].TryGet("resonance", out res);
                t.Near(hz, 900.0, 1e-6, p.bus + " 900 Hz cutoff");
                t.Near(res, 0.5, 1e-6, p.bus + " resonance 0.5");
            }

            // Key settings
            var master = table.Find("Master");
            t.Check(master.effects.Select(e => e.type).SequenceEqual(new[] { "AudioEffectCompressor", "AudioEffectHardLimiter" }), "Master compressor and limiter");
            float v;
            master.effects[1].TryGet("ceiling_db", out v); t.Near(v, -0.5, 1e-6, "limiter ceiling −0.5 dB");
            var mix = table.Find("Mix");
            t.Check(mix.effects.Count == 1 && !mix.effects[0].enabled, "Mix concussion low-pass filter off at rest");
            t.Near(table.Find("Ambience").volume_db, -1.0, 1e-6, "Ambience −1 dB");
            var eq = table.Find("Voice").effects.First(e => e.type == "AudioEffectEQ6");
            t.Check(eq.TryGet("band_db/1000_hz", out v), "EQ6 band names use band_db/<hz>_hz");

            // Every effect type has a mapping.
            var types = new HashSet<string>(table.buses.SelectMany(b => b.effects).Select(e => e.type));
            t.Check(types.Count == 9, "expected 9 effect types, found " + types.Count);
            foreach (var ty in types) t.Check(EffectMapping.Find(ty) != null, "EffectMapping recognizes " + ty);

            // Validator detects corruption.
            var bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.Find("Cars").send = "Heli"; // AudioServer forbids this because Heli is right of Cars.
            t.Check(bad.Validate().Any(e => e.Contains("to the left of")), "validator detects a send target to the right");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.Find("Guns").send = "None";
            t.Check(bad.Validate().Any(e => e.Contains("missing send target")), "validator detects missing destination bus");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.buses[5].name = "Mix";
            t.Check(bad.Validate().Any(e => e.Contains("Duplicate bus name")), "validator detects duplicate name");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.buses[3].effects[0].type = "AudioEffectFoo";
            t.Check(bad.Validate().Any(e => e.Contains("AudioEffectFoo")), "validator detects unknown effect");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.occluded[1].bus = "Cars"; // Cars sends to World but the pair is based on Heli.
            t.Check(bad.Validate().Any(e => e.Contains("must send to")), "validator detects invalid occluded pair");
        }
    }
}
