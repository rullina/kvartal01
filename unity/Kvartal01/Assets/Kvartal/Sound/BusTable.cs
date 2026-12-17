using System;
using System.Collections.Generic;

namespace Kvartal.Sound
{
    // Данные Data/audio_buses.json: шины Godot (scripts/sound/buses.gd) как данные.
    // Классы совместимы с JsonUtility: публичные поля, имена как в JSON.
    // Имена @params и @base — служебные слова C#; в JSON и в JsonUtility они «params» и «base».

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
        public string send;         // шина-приёмник; пусто у Master (и у Music: в Godot пусто = Master)
        public float volume_db;
        public List<BusEffect> effects = new List<BusEffect>();
    }

    [Serializable]
    public class OccludedPair
    {
        public string @base;        // исходная шина
        public string bus;          // шина «за стеной» (−7 дБ и ФНЧ)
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

        /// <summary>Родитель в дереве групп: у Master нет, пустая отправка у остальных означает Master.</summary>
        public string ParentOf(string name)
        {
            var b = Find(name);
            if (b == null || b.name == "Master") return null;
            return string.IsNullOrEmpty(b.send) ? "Master" : b.send;
        }

        /// <summary>Путь группы в AudioMixer: «Master/Mix/World/Cars». Шины Godot образуют дерево (у каждой одна отправка), как группы Unity.</summary>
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

        /// <summary>Проверка целостности. Пустой список — таблица годна для сборки групп.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var seen = new Dictionary<string, int>();
            for (int i = 0; i < buses.Count; i++)
            {
                var b = buses[i];
                if (string.IsNullOrEmpty(b.name)) { errors.Add("шина " + i + " без имени"); continue; }
                if (seen.ContainsKey(b.name)) errors.Add("повтор имени шины " + b.name);
                else seen[b.name] = i;
                if (b.index != i) errors.Add(b.name + ": index " + b.index + " не равен позиции " + i);
            }
            if (buses.Count == 0 || buses[0].name != "Master") errors.Add("первой должна быть Master");
            else if (!string.IsNullOrEmpty(buses[0].send)) errors.Add("у Master не должно быть отправки");
            if (bus_count != buses.Count) errors.Add("bus_count " + bus_count + " не равен числу шин " + buses.Count);
            for (int i = 1; i < buses.Count; i++)
            {
                var b = buses[i];
                string parent = string.IsNullOrEmpty(b.send) ? "Master" : b.send;
                int pi;
                if (!seen.TryGetValue(parent, out pi)) errors.Add(b.name + ": нет шины-приёмника " + parent);
                else if (pi >= i) errors.Add(b.name + ": приёмник " + parent + " должен стоять левее источника");
            }
            for (int i = 0; i < occluded.Count; i++)
            {
                if (Find(occluded[i].@base) == null) errors.Add("occluded: нет шины " + occluded[i].@base);
                var ob = Find(occluded[i].bus);
                if (ob == null) errors.Add("occluded: нет шины " + occluded[i].bus);
                else if (ob.send != occluded[i].@base) errors.Add("occluded: " + ob.name + " должна отправляться в " + occluded[i].@base);
            }
            for (int i = 0; i < buses.Count; i++)
                for (int j = 0; j < buses[i].effects.Count; j++)
                {
                    var e = buses[i].effects[j];
                    if (EffectMapping.Find(e.type) == null) errors.Add(buses[i].name + ": эффект " + e.type + " не описан в EffectMapping");
                }
            return errors;
        }
    }

    /// <summary>Как эффект Godot выразить в Unity AudioMixer. Это таблица соответствия, а не настройка на слух.</summary>
    public sealed class EffectMappingEntry
    {
        public string GodotType;
        public string UnityEffect;
        public bool Exact;       // true: прямой аналог; false: приближение или нужен собственный фильтр
        public string Notes;
    }

    public static class EffectMapping
    {
        public static readonly EffectMappingEntry[] All =
        {
            new EffectMappingEntry { GodotType = "AudioEffectLowPassFilter", UnityEffect = "Lowpass", Exact = true,
                Notes = "cutoff_hz → Cutoff freq, resonance → Lowpass Resonance. Параметр db в Godot у фильтра — крутизна, в Unity у «Lowpass» нет аналога." },
            new EffectMappingEntry { GodotType = "AudioEffectHighPassFilter", UnityEffect = "Highpass", Exact = true,
                Notes = "cutoff_hz → Cutoff freq, resonance → Highpass Resonance." },
            new EffectMappingEntry { GodotType = "AudioEffectBandPassFilter", UnityEffect = "Highpass + Lowpass", Exact = false,
                Notes = "В Unity нет полосового фильтра. Цепочка из двух вокруг cutoff_hz; ширина по resonance подбирается позже." },
            new EffectMappingEntry { GodotType = "AudioEffectReverb", UnityEffect = "SFX Reverb", Exact = false,
                Notes = "room_size, damping, predelay, dry, wet переносятся по смыслу, шкалы разные; настройка на слух отложена." },
            new EffectMappingEntry { GodotType = "AudioEffectDelay", UnityEffect = "Echo", Exact = false,
                Notes = "Три отвода Godot (tap1, tap2, feedback) в Unity сводятся к одному Echo (Delay, Decay); для точности нужен собственный фильтр." },
            new EffectMappingEntry { GodotType = "AudioEffectEQ6", UnityEffect = "ParamEQ ×6", Exact = false,
                Notes = "Шесть полос 32, 100, 320, 1000, 3200, 10000 Гц; ParamEQ в Unity одна полоса, поэтому цепочка из нескольких. Имена параметров band_db/<гц>_hz." },
            new EffectMappingEntry { GodotType = "AudioEffectCompressor", UnityEffect = "Compressor", Exact = true,
                Notes = "threshold, ratio, attack_us → Attack (мс), release_ms → Release, gain → Make-up gain, mix → Wet mix." },
            new EffectMappingEntry { GodotType = "AudioEffectHardLimiter", UnityEffect = "Compressor (высокий ratio) или собственный фильтр", Exact = false,
                Notes = "В Unity нет лимитера в микшере. ceiling_db −0.5 дБ; нужен OnAudioFilterRead-фильтр или Compressor с большим ratio." },
            new EffectMappingEntry { GodotType = "AudioEffectDistortion", UnityEffect = "Distortion", Exact = false,
                Notes = "В Godot режим, pre_gain, drive, post_gain; в Unity один параметр Level. Соответствие приблизительное." },
        };

        public static EffectMappingEntry Find(string godotType)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].GodotType == godotType) return All[i];
            return null;
        }
    }
}
