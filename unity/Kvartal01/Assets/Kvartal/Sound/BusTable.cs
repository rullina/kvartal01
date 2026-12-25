using System;
using System.Collections.Generic;

namespace Kvartal.Sound
{
    // Data/audio_buses.json describes Godot buses from scripts/sound/buses.gd.
    // JsonUtility-compatible classes use public fields matching JSON names.
    // C# escapes reserved words as @params and @base. JSON and JsonUtility use "params" and "base".

    [Serializable]
    public class EffectParam
    {
        public string name;
        public float value;
    }

    [Serializable]
    public class BusEffect
    {
        public string type;       // AudioEffectLowPassFilter, AudioEffectReverb, ...
        public bool enabled;
        public List<EffectParam> @params = new List<EffectParam>();

        public bool TryGet(string param, out float value)
        {
            for (int i = 0; i < @params.Count; i++)
                if (@params[i].name == param) { value = @params[i].value; return true; }
            value = 0f;
            return false;
        }
    }

    [Serializable]
    public class BusDef
    {
        public int index;
        public string name;
        public string send;         // destination bus, blank for Master and Music (Godot defaults blank sends to Master)
        public float volume_db;
        public List<BusEffect> effects = new List<BusEffect>();
    }

    [Serializable]
    public class OccludedPair
    {
        public string @base;        // source bus
        public string bus;          // occluded bus (−7 dB and low-pass filter)
    }

    [Serializable]
    public class BusTable
    {
        public int bus_count;
        public List<BusDef> buses = new List<BusDef>();
        public List<OccludedPair> occluded = new List<OccludedPair>();

        public BusDef Find(string name)
        {
            for (int i = 0; i < buses.Count; i++)
                if (buses[i].name == name) return buses[i];
            return null;
        }

        /// <summary>Parent group. Master has none. Empty sends on other buses default to Master.</summary>
        public string ParentOf(string name)
        {
            var b = Find(name);
            if (b == null || b.name == "Master") return null;
            return string.IsNullOrEmpty(b.send) ? "Master" : b.send;
        }

        /// <summary>AudioMixer group path, e.g. "Master/Mix/World/Cars". Godot buses form a tree like Unity groups, with one send per bus.</summary>
        public string GroupPath(string name)
        {
            var parts = new List<string>();
            var cur = name;
            int guard = 0;
            while (cur != null && guard++ < 64)
            {
                parts.Insert(0, cur);
                cur = ParentOf(cur);
            }
            return string.Join("/", parts.ToArray());
        }

        public string OccludedBusFor(string baseBus)
        {
            for (int i = 0; i < occluded.Count; i++)
                if (occluded[i].@base == baseBus) return occluded[i].bus;
            return null;
        }

        /// <summary>Validate integrity. An empty list means the table is ready for group creation.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var seen = new Dictionary<string, int>();
            for (int i = 0; i < buses.Count; i++)
            {
                var b = buses[i];
                if (string.IsNullOrEmpty(b.name)) { errors.Add("Bus " + i + " has no name"); continue; }
                if (seen.ContainsKey(b.name)) errors.Add("Duplicate bus name " + b.name);
                else seen[b.name] = i;
                if (b.index != i) errors.Add(b.name + ": index " + b.index + " does not match position " + i);
            }
            if (buses.Count == 0 || buses[0].name != "Master") errors.Add("Master must be the first bus");
            else if (!string.IsNullOrEmpty(buses[0].send)) errors.Add("Master must have no send target");
            if (bus_count != buses.Count) errors.Add("bus_count " + bus_count + " does not match the number of buses, " + buses.Count);
            for (int i = 1; i < buses.Count; i++)
            {
                var b = buses[i];
                string parent = string.IsNullOrEmpty(b.send) ? "Master" : b.send;
                int pi;
                if (!seen.TryGetValue(parent, out pi)) errors.Add(b.name + ": missing send target " + parent);
                else if (pi >= i) errors.Add(b.name + ": send target " + parent + " must be to the left of the source bus");
            }
            for (int i = 0; i < occluded.Count; i++)
            {
                if (Find(occluded[i].@base) == null) errors.Add("occluded: missing bus " + occluded[i].@base);
                var ob = Find(occluded[i].bus);
                if (ob == null) errors.Add("occluded: missing bus " + occluded[i].bus);
                else if (ob.send != occluded[i].@base) errors.Add("occluded: " + ob.name + " must send to " + occluded[i].@base);
            }
            for (int i = 0; i < buses.Count; i++)
                for (int j = 0; j < buses[i].effects.Count; j++)
                {
                    var e = buses[i].effects[j];
                    if (EffectMapping.Find(e.type) == null) errors.Add(buses[i].name + ": effect " + e.type + " is missing from EffectMapping");
                }
            return errors;
        }
    }

    /// <summary>Map Godot effects to Unity AudioMixer equivalents. Values have not been tuned by ear.</summary>
    public sealed class EffectMappingEntry
    {
        public string GodotType;
        public string UnityEffect;
        public bool Exact;       // true for a direct equivalent, false for an approximation or custom filter requirement
        public string Notes;
    }

    public static class EffectMapping
    {
        public static readonly EffectMappingEntry[] All =
        {
            new EffectMappingEntry { GodotType = "AudioEffectLowPassFilter", UnityEffect = "Lowpass", Exact = true,
                Notes = "cutoff_hz → Cutoff freq, resonance → Lowpass Resonance. Godot db controls filter slope. Unity Lowpass has no equivalent." },
            new EffectMappingEntry { GodotType = "AudioEffectHighPassFilter", UnityEffect = "Highpass", Exact = true,
                Notes = "cutoff_hz → Cutoff freq, resonance → Highpass Resonance." },
            new EffectMappingEntry { GodotType = "AudioEffectBandPassFilter", UnityEffect = "Highpass + Lowpass", Exact = false,
                Notes = "Unity lacks a band-pass filter. Chain two filters around cutoff_hz and tune bandwidth from resonance later." },
            new EffectMappingEntry { GodotType = "AudioEffectReverb", UnityEffect = "SFX Reverb", Exact = false,
                Notes = "Map room_size, damping, predelay, dry and wet by function. Scales differ. Tune by ear later." },
            new EffectMappingEntry { GodotType = "AudioEffectDelay", UnityEffect = "Echo", Exact = false,
                Notes = "Map three Godot taps (tap1, tap2, feedback) to one Unity Echo (Delay, Decay). Exact reproduction requires a custom filter." },
            new EffectMappingEntry { GodotType = "AudioEffectEQ6", UnityEffect = "ParamEQ ×6", Exact = false,
                Notes = "Chain single-band Unity ParamEQ effects for 32, 100, 320, 1000, 3200 and 10000 Hz. Parameter names use band_db/<frequency>_hz." },
            new EffectMappingEntry { GodotType = "AudioEffectCompressor", UnityEffect = "Compressor", Exact = true,
                Notes = "threshold, ratio, attack_us → Attack (ms), release_ms → Release, gain → Make-up gain, mix → Wet mix." },
            new EffectMappingEntry { GodotType = "AudioEffectHardLimiter", UnityEffect = "High-ratio Compressor or custom filter", Exact = false,
                Notes = "Unity mixer lacks a limiter. For ceiling_db −0.5 dB, use an OnAudioFilterRead filter or a high-ratio Compressor." },
            new EffectMappingEntry { GodotType = "AudioEffectDistortion", UnityEffect = "Distortion", Exact = false,
                Notes = "Godot mode, pre_gain, drive and post_gain map approximately to one Unity Level parameter." },
        };

        public static EffectMappingEntry Find(string godotType)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].GodotType == godotType) return All[i];
            return null;
        }
    }
}
