using System.Text.Json;

namespace Kvartal.Sound.Tests
{
    static class MixTests
    {
        public static void Run(TestContext t)
        {
            // Эталон: настоящий Buses.apply_mix в Godot
            using (var doc = Data.Doc("golden/sound_golden.json"))
            {
                int n = 0;
                foreach (var g in doc.RootElement.GetProperty("mix").EnumerateArray())
                {
                    double duck = g.GetProperty("duck").GetDouble(), muffle = g.GetProperty("muffle").GetDouble();
                    var o = MixController.Apply(duck, muffle);
                    string tag = "mix duck=" + duck + " muffle=" + muffle;
                    t.Near(o.VolumeDb, g.GetProperty("volume_db").GetDouble(), 1e-4, tag + " дБ");
                    bool on = g.GetProperty("lowpass_enabled").GetBoolean();
                    t.Check(o.LowpassEnabled == on, tag + " ФНЧ включён");
                    // Выключенный фильтр в Godot хранит старый срез: сравниваем только включённый.
                    if (on) t.Near(o.CutoffHz, g.GetProperty("cutoff_hz").GetDouble(), 1e-2, tag + " срез");
                    else t.Near(o.CutoffHz, 20000.0, 1e-9, tag + " срез в покое 20000");
                    n++;
                }
                t.Check(n == 28, "28 эталонных точек микса, проверено " + n);
            }

            // Порог 0.01 строго «больше»
            t.Check(!MixController.Apply(0, 0.01).LowpassEnabled, "muffle 0.01 ФНЧ выключен");
            t.Check(MixController.Apply(0, 0.0101).LowpassEnabled, "muffle 0.0101 ФНЧ включён");

            // Приглушение голосом: быстро вверх, медленно вниз
            var m = new MixController();
            var o2 = m.Update(0.01, 1.0, true);
            t.Near(m.Duck, 0.32, 1e-9, "duck за 0.01 с вверх = 0.32");
            t.Near(o2.VolumeDb, -16.0 * 0.32, 1e-9, "громкость Mix при duck 0.32");
            m.Update(0.1, 1.0, true);
            t.Near(m.Duck, 1.0, 1e-9, "duck насыщается 1");
            m.Update(0.2, 1.0, false);
            t.Near(m.Duck, 0.5, 1e-9, "duck за 0.2 с вниз = 0.5");
            m.Update(10.0, 1.0, false);
            t.Near(m.Duck, 0.0, 1e-9, "duck возвращается к 0");

            // Замедление времени: звук идёт в реальном времени
            var slow = new MixController();
            slow.Update(0.005, 0.5, true);
            t.Near(slow.Duck, 0.32, 1e-9, "при time_scale 0.5 dt=0.005 равно 0.01 реального");
            var zero = new MixController();
            zero.Update(0.0, 0.0, true);
            t.Near(zero.Duck, 0.0, 1e-9, "time_scale 0 не делит на ноль");

            // Контузия
            var c = new MixController();
            t.Check(!c.Concussion(0.04), "слабее 0.05 игнорируется");
            t.Check(!c.RingActive && c.Muffle == 0.0, "звона нет");
            t.Check(c.Concussion(0.8), "контузия 0.8 запускает звон");
            t.Check(c.RingActive, "звон идёт");
            t.Near(c.Muffle, 0.8 * MixController.SmoothStep(0, 2, 2.5), 1e-9, "muffle в начале = сила (2.5 с > 2 с, насыщено)");
            t.Near(c.Muffle, 0.8, 1e-9, "muffle в начале 0.8");
            var oc = c.Update(0.5, 1.0, false); // осталось 2.0 с
            t.Near(c.Muffle, 0.8, 1e-9, "осталось 2.0 с: ещё 0.8");
            t.Check(oc.LowpassEnabled, "ФНЧ контузии включён");
            t.Near(oc.VolumeDb, -12.0 * 0.8, 1e-9, "Mix −12 дБ·muffle");
            c.Update(1.0, 1.0, false); // осталось 1.0 с
            t.Near(c.Muffle, 0.8 * 0.5, 1e-9, "в середине спада smoothstep(0.5)=0.5");
            t.Near(c.RingVolumeDb, 20.0 * System.Math.Log10(0.4) - 16.0, 1e-9, "громкость звона");
            c.Update(1.5, 1.0, false); // конец
            t.Check(!c.RingActive && c.Muffle == 0.0, "звон закончился, muffle 0");
            var after = c.Update(0.1, 1.0, false);
            t.Check(!after.LowpassEnabled, "после звона ФНЧ выключен");

            // Повторная контузия не слабее текущего muffle
            var d = new MixController();
            d.Concussion(0.9);
            d.Update(1.0, 1.0, false);
            double before = d.Muffle;
            d.Concussion(0.1);
            t.Near(d.Muffle, before, 1e-9, "слабая контузия не ослабляет звон: " + before);
            d.Concussion(5.0);
            t.Check(d.Muffle <= 1.0 + 1e-9, "сила ограничена 1");

            // Голос приглушает звон ещё на 8 дБ·duck
            var e = new MixController();
            e.Concussion(1.0);
            double quiet = e.RingVolumeDb;
            e.Update(0.1, 1.0, true);
            t.Near(e.RingVolumeDb - quiet, -8.0 * e.Duck + (20.0 * System.Math.Log10(e.Muffle) - 20.0 * System.Math.Log10(1.0)), 1e-9, "звон тише под голосом");

            c.Reset();
            t.Check(c.Duck == 0.0 && c.Muffle == 0.0 && !c.RingActive, "Reset");
        }
    }
}
