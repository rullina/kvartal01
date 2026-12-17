using System.Text.Json;

namespace Kvartal.Sound.Tests
{
    static class RoutingTests
    {
        public static void Run(TestContext t)
        {
            var table = Data.Load<SfxTable>("data/sfx_profiles.json");
            var r = new SfxRouting(table);
            t.Check(table.profiles.Count == 29, "29 профилей, найдено " + table.profiles.Count);
            t.Near(table.constants.SPEED_OF_SOUND, 343.0, 1e-9, "скорость звука");

            // Эталон из настоящего sound.gd: Sound.profile() для 20 имён
            using (var doc = Data.Doc("golden/sound_golden.json"))
            {
                int n = 0;
                foreach (var g in doc.RootElement.GetProperty("profile").EnumerateArray())
                {
                    string name = g.GetProperty("name").GetString();
                    // name в эталоне — запрошенное имя звука; остальные поля — найденный профиль.
                    string query = name;
                    var p = r.Profile(query);
                    string tag = "профиль «" + query + "»";
                    t.Check(p.bus == g.GetProperty("bus").GetString(), tag + " шина");
                    t.Near(p.unit, g.GetProperty("unit").GetDouble(), 1e-6, tag + " unit");
                    t.Near(p.max, g.GetProperty("max").GetDouble(), 1e-6, tag + " max");
                    t.Near(p.filter, g.GetProperty("filter").GetDouble(), 1e-6, tag + " filter");
                    t.Check(p.limit == g.GetProperty("limit").GetInt32(), tag + " limit");
                    t.Near(p.pv, g.GetProperty("pv").GetDouble(), 1e-6, tag + " pv");
                    t.Check(p.tail == g.GetProperty("tail").GetBoolean(), tag + " tail");
                    n++;
                }
                t.Check(n == 20, "20 эталонных профилей, проверено " + n);
            }

            // Правила поиска профиля
            t.Check(r.Profile("step_3").name == "step", "step_3 → step");
            t.Check(r.Profile("metal7").name == "metal", "metal7 → metal");
            t.Check(r.Profile("unknownclip").name == "default", "неизвестное → default");
            t.Check(r.Profile("").name == "default", "пустое → default");

            // Шина для Play
            t.Check(r.PlayBus("pickup") == "UI", "pickup — интерфейс");
            t.Check(r.PlayBus("slow") == "UI", "slow — интерфейс");
            t.Check(r.PlayBus("zzz") == "Near", "World → Near");
            t.Check(r.PlayBus("report") == "Guns", "report на Guns");
            t.Check(r.IsLoop("rain") && r.IsLoop("tinnitus") && !r.IsLoop("report"), "петли");

            // Подтверждение попадания
            t.Check(SfxRouting.HitConfirmClip("head") == "hit_head", "head");
            t.Check(SfxRouting.HitConfirmClip("kill") == "hit_kill", "kill");
            t.Check(SfxRouting.HitConfirmClip("hit") == "hit_tick", "hit");
            t.Check(SfxRouting.HitConfirmClip("что угодно") == "hit_tick", "прочее — tick");
            double last = -1000.0;
            t.Check(r.HitConfirmGate(100.0, ref last), "первый звук проходит");
            t.Check(!r.HitConfirmGate(139.0, ref last), "через 39 мс не проходит");
            t.Check(r.HitConfirmGate(140.0, ref last), "через 40 мс проходит");

            // Урон игроку
            t.Near(SfxRouting.HurtVolumeDb(0.0), -8.0, 1e-9, "урон 0");
            t.Near(SfxRouting.HurtVolumeDb(10.0), -5.5, 1e-9, "урон 10");
            t.Near(SfxRouting.HurtVolumeDb(100.0), 0.0, 1e-9, "урон 100 не громче 0");

            // Выстрел
            var ear = V3.Zero;
            var near = r.Shot(new V3(34.3, 0, 0), ear, "rifle", 1.0);
            t.Check(!near.Far && near.Clip == "report" && near.HasTail, "ближний выстрел: report с хвостом");
            t.Near(near.DelaySeconds, 0.1, 1e-9, "задержка 34.3 м = 0.1 с");
            t.Near(near.VolumeDb, 1.0, 1e-9, "rifle db 0 + 1");
            t.Near(near.TailVolumeDb, 1.0, 1e-9, "хвост rifle");
            var mg = r.Shot(new V3(0, 0, 50), ear, "mg", 0.0);
            t.Near(mg.VolumeDb, -5.0, 1e-6, "mg db"); t.Near(mg.Pitch, 1.42, 1e-6, "mg pitch");
            t.Near(mg.TailVolumeDb, -9.0, 1e-9, "mg хвост −5−4");
            var far = r.Shot(new V3(0, 0, 200), ear, "pistol", 0.0);
            t.Check(far.Far && far.Clip == "far" && !far.HasTail, "дальний выстрел: far без хвоста");
            t.Near(far.VolumeDb, -6.0 + 4.0, 1e-9, "far громкость");
            t.Near(far.Pitch, 1.35 * 0.8, 1e-6, "far высота");
            t.Check(!r.Shot(new V3(0, 0, 180), ear, "rifle", 0).Far, "ровно 180 м ещё ближний");
            t.Check(r.Shot(new V3(0, 0, 10), ear, "нет_такого", 0).Pitch == 1.0, "неизвестный вид = rifle");

            // Попадание в поверхность
            var st = r.Impact(new V3(0, 0, 10), ear, "stone", 0.0);
            t.Check(st.Clip == "stone" && st.VolumeDb == -4.0 && st.Ricochet && st.RicochetClip == "ricochet_wall", "stone вблизи");
            t.Near(st.RicochetVolumeDb, -10.0, 1e-9, "рикошет −6");
            t.Near(st.RicochetMaxDb, -4.0, 1e-9, "рикошет max_db");
            var me = r.Impact(new V3(0, 0, 10), ear, "car", 0.0);
            t.Check(me.Clip == "metal" && me.VolumeDb == -2.0 && me.RicochetClip == "ricochet_metal", "car как metal");
            var wa = r.Impact(new V3(0, 0, 10), ear, "water", 0.0);
            t.Check(wa.Clip == "water" && wa.VolumeDb == -10.0 && !wa.Ricochet, "water −2−8, без рикошета");
            t.Check(!r.Impact(new V3(0, 0, 65), ear, "stone", 0).Ricochet, "рикошет только ближе 65 м");
            t.Check(r.Impact(new V3(0, 0, 10), ear, "wood", 0).Clip == "fence" && !r.Impact(new V3(0, 0, 10), ear, "wood", 0).Ricochet, "wood → fence");
            t.Check(SfxRouting.ImpactClip("brick") == "stone" && SfxRouting.ImpactClip("flesh") == "hit" && SfxRouting.ImpactClip("wall") == "stone", "карта поверхностей");
            var wall = r.Impact(new V3(0, 0, 10), ear, "wall", 0.0);
            t.Check(wall.Ricochet, "wall рикошетит");

            // Свист
            t.Check(SfxRouting.WhizAudible(new V3(0, 0, 5.9), ear) && !SfxRouting.WhizAudible(new V3(0, 0, 6.0), ear), "свист ближе 6 м");
        }
    }
}
