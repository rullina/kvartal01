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
            t.Check(errors.Count == 0, "таблица шин целостна");
            t.Check(table.buses.Count == 28 && table.bus_count == 28, "28 шин");
            t.Check(table.buses[0].name == "Master", "Master первой");

            // Дерево групп: пути
            t.Check(table.GroupPath("Cars") == "Master/Mix/World/Cars", "путь Cars: " + table.GroupPath("Cars"));
            t.Check(table.GroupPath("HiddenGuns") == "Master/Mix/Guns/HiddenGuns", "путь HiddenGuns");
            t.Check(table.GroupPath("Rain_Metal") == "Master/Mix/Ambience/Rain_Metal", "путь Rain_Metal");
            t.Check(table.GroupPath("Voice") == "Master/Voice", "Voice обходит Mix");
            t.Check(table.GroupPath("UI") == "Master/UI", "UI обходит Mix");
            t.Check(table.GroupPath("Music") == "Master/Music", "Music: пустая отправка = Master");
            t.Check(table.GroupPath("HiddenHeli") == "Master/Mix/World/Heli/HiddenHeli", "путь HiddenHeli");

            // Шины «за стеной»
            t.Check(table.occluded.Count == 4, "4 пары occluded");
            t.Check(table.OccludedBusFor("World") == "Occluded", "World → Occluded");
            t.Check(table.OccludedBusFor("Heli") == "HiddenHeli", "Heli → HiddenHeli");
            t.Check(table.OccludedBusFor("Cars") == null, "у Cars нет occluded");
            foreach (var p in table.occluded)
            {
                var b = table.Find(p.bus);
                t.Near(b.volume_db, -7.0, 1e-6, p.bus + " −7 дБ");
                t.Check(b.effects.Count == 1 && b.effects[0].type == "AudioEffectLowPassFilter", p.bus + " один ФНЧ");
                float hz, res;
                b.effects[0].TryGet("cutoff_hz", out hz); b.effects[0].TryGet("resonance", out res);
                t.Near(hz, 900.0, 1e-6, p.bus + " срез 900 Гц");
                t.Near(res, 0.5, 1e-6, p.bus + " резонанс 0.5");
            }

            // Ключевые настройки
            var master = table.Find("Master");
            t.Check(master.effects.Select(e => e.type).SequenceEqual(new[] { "AudioEffectCompressor", "AudioEffectHardLimiter" }), "Master: компрессор и лимитер");
            float v;
            master.effects[1].TryGet("ceiling_db", out v); t.Near(v, -0.5, 1e-6, "потолок лимитера −0.5 дБ");
            var mix = table.Find("Mix");
            t.Check(mix.effects.Count == 1 && !mix.effects[0].enabled, "Mix: ФНЧ контузии выключен в покое");
            t.Near(table.Find("Ambience").volume_db, -1.0, 1e-6, "Ambience −1 дБ");
            var eq = table.Find("Voice").effects.First(e => e.type == "AudioEffectEQ6");
            t.Check(eq.TryGet("band_db/1000_hz", out v), "EQ6 именует полосы band_db/<гц>_hz");

            // Все типы эффектов описаны в таблице соответствия
            var types = new HashSet<string>(table.buses.SelectMany(b => b.effects).Select(e => e.type));
            t.Check(types.Count == 9, "9 типов эффектов, найдено " + types.Count);
            foreach (var ty in types) t.Check(EffectMapping.Find(ty) != null, "EffectMapping знает " + ty);

            // Валидатор ловит порчу
            var bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.Find("Cars").send = "Heli"; // Heli стоит правее Cars в AudioServer: нельзя
            t.Check(bad.Validate().Any(e => e.Contains("левее")), "валидатор ловит приёмник правее");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.Find("Guns").send = "Нет";
            t.Check(bad.Validate().Any(e => e.Contains("нет шины-приёмника")), "валидатор ловит отсутствующий приёмник");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.buses[5].name = "Mix";
            t.Check(bad.Validate().Any(e => e.Contains("повтор")), "валидатор ловит повтор имени");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.buses[3].effects[0].type = "AudioEffectFoo";
            t.Check(bad.Validate().Any(e => e.Contains("AudioEffectFoo")), "валидатор ловит неизвестный эффект");
            bad = Data.Load<BusTable>("data/audio_buses.json");
            bad.occluded[1].bus = "Cars"; // Cars отправляется в World, а база пары — Heli
            t.Check(bad.Validate().Any(e => e.Contains("должна отправляться")), "валидатор ловит неверную occluded");
        }
    }
}
