using System;
using System.Text.Json;
using Kvartal.Contracts;

namespace Kvartal.Sound.Tests
{
    static class RoutingTests
    {
        sealed class TestSurface : ISurface
        {
            public string SurfaceMeta { get; set; }
            public bool IsVehicle { get; set; }
        }

        public static void Run(TestContext t)
        {
            var table = Data.Load<SfxTable>("data/sfx_profiles.json");
            var r = new SfxRouting(table);
            t.Check(table.profiles.Count == 29, "29 профилей, найдено " + table.profiles.Count);
            t.Near(table.constants.SPEED_OF_SOUND, 343.0, 1e-9, "скорость звука");
            t.Check(table.constants.WORLD_MASK == CollisionLayers.Bit(CollisionLayers.World), "WORLD_MASK совпадает с CollisionLayers.World");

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

            // Погодные петли rain/wind через play(..., loop=true) (sound.gd:149-152)
            t.Near(SfxRouting.WeatherLoopLevel("rain", -6.0), 1.0, 1e-9, "rain -6 дБ → 1.0");
            t.Near(SfxRouting.WeatherLoopLevel("rain", 0.0), 1.0, 1e-9, "rain 0 дБ ограничен 1.0");
            t.Near(SfxRouting.WeatherLoopLevel("rain", -26.0), 0.1, 1e-9, "rain -26 дБ → 0.1");
            t.Near(SfxRouting.WeatherLoopLevel("wind", -14.0), 1.0, 1e-9, "wind -14 дБ → 1.0");
            t.Near(SfxRouting.WeatherLoopLevel("wind", -34.0), 0.1, 1e-9, "wind -34 дБ → 0.1");
            t.Near(SfxRouting.WeatherLoopLevel("other", 0.0), 0.0, 1e-9, "непогодная петля → 0.0");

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

            // Выстрел (все 5 видов SHOT_KINDS из sound.gd)
            var ear = Vec3.Zero;
            var near = r.Shot(new Vec3(34.3f, 0f, 0f), ear, "rifle", 1.0);
            t.Check(!near.Far && near.Clip == "report" && near.HasTail, "ближний выстрел: report с хвостом");
            t.Near(near.DelaySeconds, 0.1, 1e-6, "задержка 34.3 м = 0.1 с");
            t.Near(near.VolumeDb, 1.0, 1e-9, "rifle db 0 + 1");
            t.Near(near.TailVolumeDb, 1.0, 1e-9, "хвост rifle");
            var mg = r.Shot(new Vec3(0f, 0f, 50f), ear, "mg", 0.0);
            t.Near(mg.VolumeDb, -5.0, 1e-6, "mg db"); t.Near(mg.Pitch, 1.42, 1e-6, "mg pitch");
            t.Near(mg.TailVolumeDb, -9.0, 1e-9, "mg хвост −5−4");
            var pol = r.Shot(new Vec3(0f, 0f, 40f), ear, "police", 0.0);
            t.Near(pol.VolumeDb, -3.0, 1e-6, "police db"); t.Near(pol.Pitch, 1.18, 1e-6, "police pitch");
            t.Near(pol.TailVolumeDb, -6.0, 1e-6, "police хвост −3−3");
            var sw = r.Shot(new Vec3(0f, 0f, 40f), ear, "swat", 0.0);
            t.Near(sw.VolumeDb, -2.0, 1e-6, "swat db"); t.Near(sw.Pitch, 1.1, 1e-6, "swat pitch");
            t.Near(sw.TailVolumeDb, -4.0, 1e-6, "swat хвост −2−2");
            var far = r.Shot(new Vec3(0f, 0f, 200f), ear, "pistol", 0.0);
            t.Check(far.Far && far.Clip == "far" && !far.HasTail, "дальний выстрел: far без хвоста");
            t.Near(far.VolumeDb, -6.0 + 4.0, 1e-9, "far громкость");
            t.Near(far.Pitch, 1.35 * 0.8, 1e-6, "far высота");
            t.Check(!r.Shot(new Vec3(0f, 0f, 180f), ear, "rifle", 0).Far, "ровно 180 м ещё ближний");
            t.Check(r.Shot(new Vec3(0f, 0f, 10f), ear, "нет_такого", 0).Pitch == 1.0, "неизвестный вид = rifle");

            // Взрыв (паритет с sound.gd:explosion, строки 213-227)
            var exNear = r.Explosion(new Vec3(14f, 0f, 0f), ear, 1.0);
            t.Near(exNear.PowerClamped, 1.0, 1e-9, "explosion power=1");
            t.Near(exNear.DelaySeconds, 14.0 / 343.0, 1e-6, "explosion задержка 14/343");
            t.Near(exNear.BoomVolumeDb, 8.0, 1e-9, "explosion boom_db при power=1");
            t.Near(exNear.SubBoomVolumeDb, 9.0, 1e-9, "explosion sub_boom_db");
            t.Near(exNear.TailVolumeDb, 6.0, 1e-9, "explosion tail_db");
            t.Near(exNear.TailPitch, 0.7, 1e-9, "explosion tail_pitch");
            t.Check(exNear.TailName == "boom", "explosion tail_name=boom");
            t.Check(exNear.DebrisCount == 6, "explosion осыпь 3 + int(1*3) = 6");
            t.Check(exNear.TriggersConcussion, "explosion 14 м < 28 м вызывает контузию");
            t.Near(exNear.ConcussionDelaySeconds, 14.0 / 343.0 + 0.12, 1e-6, "explosion задержка контузии +0.12 с");
            t.Near(exNear.ConcussionStrength, 0.5, 1e-6, "explosion сила контузии 1 - 14/28 = 0.5");

            var exEdge = r.Explosion(new Vec3(28f, 0f, 0f), ear, 1.0);
            t.Check(!exEdge.TriggersConcussion, "explosion ровно 28 м без контузии");

            var exSmall = r.Explosion(new Vec3(0f, 0f, 5f), ear, 0.05);
            t.Near(exSmall.PowerClamped, 0.3, 1e-9, "explosion power зажат снизу 0.3");
            t.Near(exSmall.BoomVolumeDb, 8.0 + 6.0 * Math.Log10(0.3), 1e-9, "explosion boom_db при power=0.3");
            t.Check(exSmall.DebrisCount == 3, "explosion осыпь 3 + int(0.9) = 3");
            t.Check(exSmall.TriggersConcussion, "explosion 5 м < 28*0.3=8.4 м вызывает контузию");

            var exBig = r.Explosion(new Vec3(0f, 0f, 50f), ear, 10.0);
            t.Near(exBig.PowerClamped, 3.0, 1e-9, "explosion power зажат сверху 3.0");
            t.Near(exBig.BoomVolumeDb, 8.0 + 6.0 * Math.Log10(3.0), 1e-9, "explosion boom_db при power=3.0");
            t.Check(exBig.DebrisCount == 12, "explosion осыпь 3 + int(9.0) = 12");
            t.Check(exBig.TriggersConcussion, "explosion 50 м < 28*3=84 м вызывает контузию");
            t.Near(exBig.ConcussionStrength, 1.0 - 50.0 / 84.0, 1e-6, "explosion сила контузии при power=3");

            // Попадание в поверхность (строки и ISurface из Kvartal.Contracts)
            var st = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Stone, 0.0);
            t.Check(st.Clip == SurfaceKinds.Stone && st.VolumeDb == -4.0 && st.Ricochet && st.RicochetClip == "ricochet_wall", "stone вблизи");
            t.Near(st.RicochetVolumeDb, -10.0, 1e-9, "рикошет −6");
            t.Near(st.RicochetMaxDb, -4.0, 1e-9, "рикошет max_db");
            var me = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Car, 0.0);
            t.Check(me.Clip == SurfaceKinds.Metal && me.VolumeDb == -2.0 && me.RicochetClip == "ricochet_metal", "car как metal");
            var wa = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Water, 0.0);
            t.Check(wa.Clip == SurfaceKinds.Water && wa.VolumeDb == -10.0 && !wa.Ricochet, "water −2−8, без рикошета");
            t.Check(!r.Impact(new Vec3(0f, 0f, 65f), ear, SurfaceKinds.Stone, 0).Ricochet, "рикошет только ближе 65 м");
            t.Check(r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Wood, 0).Clip == SurfaceKinds.Fence
                && !r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Wood, 0).Ricochet, "wood → fence");
            t.Check(SfxRouting.ImpactClip(SurfaceKinds.Brick) == SurfaceKinds.Stone
                && SfxRouting.ImpactClip(SurfaceKinds.Flesh) == "hit"
                && SfxRouting.ImpactClip(SurfaceKinds.Wall) == SurfaceKinds.Stone, "карта поверхностей");
            var wall = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Wall, 0.0);
            t.Check(wall.Ricochet, "wall рикошетит");

            // Перегрузка Impact(ISurface) через SurfaceKinds.ForImpact
            var vehHit = r.Impact(new Vec3(0f, 0f, 10f), ear, new TestSurface { IsVehicle = true }, 0.0);
            t.Check(vehHit.Clip == SurfaceKinds.Metal && vehHit.Ricochet && vehHit.RicochetClip == "ricochet_metal", "ISurface техника → metal + ricochet_metal");
            var glassVeh = r.Impact(new Vec3(0f, 0f, 10f), ear, new TestSurface { SurfaceMeta = SurfaceKinds.Glass, IsVehicle = true }, 0.0);
            t.Check(glassVeh.Clip == SurfaceKinds.Glass && !glassVeh.Ricochet, "ISurface glass на технике → glass без рикошета");
            var nullSurf = r.Impact(new Vec3(0f, 0f, 10f), ear, (ISurface)null, 0.0);
            t.Check(nullSurf.Clip == SurfaceKinds.Stone && nullSurf.Ricochet, "ISurface null → stone");

            // Свист
            t.Check(SfxRouting.WhizAudible(new Vec3(0f, 0f, 5.9f), ear) && !SfxRouting.WhizAudible(new Vec3(0f, 0f, 6.0f), ear), "свист ближе 6 м");
        }
    }
}
