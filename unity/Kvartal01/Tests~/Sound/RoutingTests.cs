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
            t.Check(table.profiles.Count == 29, "expected 29 profiles, found " + table.profiles.Count);
            t.Near(table.constants.SPEED_OF_SOUND, 343.0, 1e-9, "speed of sound");
            t.Check(table.constants.WORLD_MASK == CollisionLayers.Bit(CollisionLayers.World), "WORLD_MASK matches CollisionLayers.World");

            // Reference from real sound.gd via Sound.profile() for 20 names.
            using (var doc = Data.Doc("golden/sound_golden.json"))
            {
                int n = 0;
                foreach (var g in doc.RootElement.GetProperty("profile").EnumerateArray())
                {
                    string name = g.GetProperty("name").GetString();
                    // Reference name is the requested sound. Other fields describe the matched profile.
                    string query = name;
                    var p = r.Profile(query);
                    string tag = "profile «" + query + "»";
                    t.Check(p.bus == g.GetProperty("bus").GetString(), tag + " bus");
                    t.Near(p.unit, g.GetProperty("unit").GetDouble(), 1e-6, tag + " unit");
                    t.Near(p.max, g.GetProperty("max").GetDouble(), 1e-6, tag + " max");
                    t.Near(p.filter, g.GetProperty("filter").GetDouble(), 1e-6, tag + " filter");
                    t.Check(p.limit == g.GetProperty("limit").GetInt32(), tag + " limit");
                    t.Near(p.pv, g.GetProperty("pv").GetDouble(), 1e-6, tag + " pv");
                    t.Check(p.tail == g.GetProperty("tail").GetBoolean(), tag + " tail");
                    n++;
                }
                t.Check(n == 20, "20 reference profiles, checked " + n);
            }

            // Profile lookup rules
            t.Check(r.Profile("step_3").name == "step", "step_3 → step");
            t.Check(r.Profile("metal7").name == "metal", "metal7 → metal");
            t.Check(r.Profile("unknownclip").name == "default", "unknown → default");
            t.Check(r.Profile("").name == "default", "empty → default");

            // Bus for Play
            t.Check(r.PlayBus("pickup") == "UI", "pickup uses UI");
            t.Check(r.PlayBus("slow") == "UI", "slow uses UI");
            t.Check(r.PlayBus("zzz") == "Near", "World → Near");
            t.Check(r.PlayBus("report") == "Guns", "report uses Guns");
            t.Check(r.IsLoop("rain") && r.IsLoop("tinnitus") && !r.IsLoop("report"), "loops");

            // Weather loops rain/wind via play(..., loop=true) (sound.gd:149-152)
            t.Near(SfxRouting.WeatherLoopLevel("rain", -6.0), 1.0, 1e-9, "rain -6 dB → 1.0");
            t.Near(SfxRouting.WeatherLoopLevel("rain", 0.0), 1.0, 1e-9, "rain 0 dB capped at 1.0");
            t.Near(SfxRouting.WeatherLoopLevel("rain", -26.0), 0.1, 1e-9, "rain -26 dB → 0.1");
            t.Near(SfxRouting.WeatherLoopLevel("wind", -14.0), 1.0, 1e-9, "wind -14 dB → 1.0");
            t.Near(SfxRouting.WeatherLoopLevel("wind", -34.0), 0.1, 1e-9, "wind -34 dB → 0.1");
            t.Near(SfxRouting.WeatherLoopLevel("other", 0.0), 0.0, 1e-9, "non-weather loop → 0.0");

            // Hit confirmation
            t.Check(SfxRouting.HitConfirmClip("head") == "hit_head", "head");
            t.Check(SfxRouting.HitConfirmClip("kill") == "hit_kill", "kill");
            t.Check(SfxRouting.HitConfirmClip("hit") == "hit_tick", "hit");
            t.Check(SfxRouting.HitConfirmClip("что угодно") == "hit_tick", "other → tick");
            double last = -1000.0;
            t.Check(r.HitConfirmGate(100.0, ref last), "first sound plays");
            t.Check(!r.HitConfirmGate(139.0, ref last), "blocked after 39 ms");
            t.Check(r.HitConfirmGate(140.0, ref last), "allowed after 40 ms");

            // Player damage
            t.Near(SfxRouting.HurtVolumeDb(0.0), -8.0, 1e-9, "damage 0");
            t.Near(SfxRouting.HurtVolumeDb(10.0), -5.5, 1e-9, "damage 10");
            t.Near(SfxRouting.HurtVolumeDb(100.0), 0.0, 1e-9, "damage 100 no louder than 0");

            // Gunshots (all 5 SHOT_KINDS from sound.gd)
            var ear = Vec3.Zero;
            var near = r.Shot(new Vec3(34.3f, 0f, 0f), ear, "rifle", 1.0);
            t.Check(!near.Far && near.Clip == "report" && near.HasTail, "near shot uses report with tail");
            t.Near(near.DelaySeconds, 0.1, 1e-6, "34.3 m delay = 0.1 s");
            t.Near(near.VolumeDb, 1.0, 1e-9, "rifle db 0 + 1");
            t.Near(near.TailVolumeDb, 1.0, 1e-9, "rifle tail");
            var mg = r.Shot(new Vec3(0f, 0f, 50f), ear, "mg", 0.0);
            t.Near(mg.VolumeDb, -5.0, 1e-6, "mg db"); t.Near(mg.Pitch, 1.42, 1e-6, "mg pitch");
            t.Near(mg.TailVolumeDb, -9.0, 1e-9, "mg tail −5−4");
            var pol = r.Shot(new Vec3(0f, 0f, 40f), ear, "police", 0.0);
            t.Near(pol.VolumeDb, -3.0, 1e-6, "police db"); t.Near(pol.Pitch, 1.18, 1e-6, "police pitch");
            t.Near(pol.TailVolumeDb, -6.0, 1e-6, "police tail −3−3");
            var sw = r.Shot(new Vec3(0f, 0f, 40f), ear, "swat", 0.0);
            t.Near(sw.VolumeDb, -2.0, 1e-6, "swat db"); t.Near(sw.Pitch, 1.1, 1e-6, "swat pitch");
            t.Near(sw.TailVolumeDb, -4.0, 1e-6, "swat tail −2−2");
            var far = r.Shot(new Vec3(0f, 0f, 200f), ear, "pistol", 0.0);
            t.Check(far.Far && far.Clip == "far" && !far.HasTail, "distant shot uses far without tail");
            t.Near(far.VolumeDb, -6.0 + 4.0, 1e-9, "far volume");
            t.Near(far.Pitch, 1.35 * 0.8, 1e-6, "far pitch");
            t.Check(!r.Shot(new Vec3(0f, 0f, 180f), ear, "rifle", 0).Far, "exactly 180 m still counts as near");
            t.Check(r.Shot(new Vec3(0f, 0f, 10f), ear, "нет_такого", 0).Pitch == 1.0, "unknown kind defaults to rifle");

            // Explosion (parity with sound.gd:explosion, lines 213-227)
            var exNear = r.Explosion(new Vec3(14f, 0f, 0f), ear, 1.0);
            t.Near(exNear.PowerClamped, 1.0, 1e-9, "explosion power=1");
            t.Near(exNear.DelaySeconds, 14.0 / 343.0, 1e-6, "explosion delay 14/343");
            t.Near(exNear.BoomVolumeDb, 8.0, 1e-9, "explosion boom_db at power=1");
            t.Near(exNear.SubBoomVolumeDb, 9.0, 1e-9, "explosion sub_boom_db");
            t.Near(exNear.TailVolumeDb, 6.0, 1e-9, "explosion tail_db");
            t.Near(exNear.TailPitch, 0.7, 1e-9, "explosion tail_pitch");
            t.Check(exNear.TailName == "boom", "explosion tail_name=boom");
            t.Check(exNear.DebrisCount == 6, "explosion debris 3 + int(1*3) = 6");
            t.Check(exNear.TriggersConcussion, "explosion at 14 m < 28 m causes concussion");
            t.Near(exNear.ConcussionDelaySeconds, 14.0 / 343.0 + 0.12, 1e-6, "explosion concussion delay +0.12 s");
            t.Near(exNear.ConcussionStrength, 0.5, 1e-6, "explosion concussion strength 1 - 14/28 = 0.5");

            var exEdge = r.Explosion(new Vec3(28f, 0f, 0f), ear, 1.0);
            t.Check(!exEdge.TriggersConcussion, "no concussion at exactly 28 m");

            var exSmall = r.Explosion(new Vec3(0f, 0f, 5f), ear, 0.05);
            t.Near(exSmall.PowerClamped, 0.3, 1e-9, "explosion power floor 0.3");
            t.Near(exSmall.BoomVolumeDb, 8.0 + 6.0 * Math.Log10(0.3), 1e-9, "explosion boom_db at power=0.3");
            t.Check(exSmall.DebrisCount == 3, "explosion debris 3 + int(0.9) = 3");
            t.Check(exSmall.TriggersConcussion, "explosion at 5 m < 28*0.3=8.4 m causes concussion");

            var exBig = r.Explosion(new Vec3(0f, 0f, 50f), ear, 10.0);
            t.Near(exBig.PowerClamped, 3.0, 1e-9, "explosion power cap 3.0");
            t.Near(exBig.BoomVolumeDb, 8.0 + 6.0 * Math.Log10(3.0), 1e-9, "explosion boom_db at power=3.0");
            t.Check(exBig.DebrisCount == 12, "explosion debris 3 + int(9.0) = 12");
            t.Check(exBig.TriggersConcussion, "explosion at 50 m < 28*3=84 m causes concussion");
            t.Near(exBig.ConcussionStrength, 1.0 - 50.0 / 84.0, 1e-6, "explosion concussion strength at power=3");

            // Surface impact (strings and ISurface from Kvartal.Contracts)
            var st = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Stone, 0.0);
            t.Check(st.Clip == SurfaceKinds.Stone && st.VolumeDb == -4.0 && st.Ricochet && st.RicochetClip == "ricochet_wall", "nearby stone");
            t.Near(st.RicochetVolumeDb, -10.0, 1e-9, "ricochet −6");
            t.Near(st.RicochetMaxDb, -4.0, 1e-9, "ricochet max_db");
            var me = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Car, 0.0);
            t.Check(me.Clip == SurfaceKinds.Metal && me.VolumeDb == -2.0 && me.RicochetClip == "ricochet_metal", "car treated as metal");
            var wa = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Water, 0.0);
            t.Check(wa.Clip == SurfaceKinds.Water && wa.VolumeDb == -10.0 && !wa.Ricochet, "water −2−8, no ricochet");
            t.Check(!r.Impact(new Vec3(0f, 0f, 65f), ear, SurfaceKinds.Stone, 0).Ricochet, "ricochet only within 65 m");
            t.Check(r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Wood, 0).Clip == SurfaceKinds.Fence
                && !r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Wood, 0).Ricochet, "wood → fence");
            t.Check(SfxRouting.ImpactClip(SurfaceKinds.Brick) == SurfaceKinds.Stone
                && SfxRouting.ImpactClip(SurfaceKinds.Flesh) == "hit"
                && SfxRouting.ImpactClip(SurfaceKinds.Wall) == SurfaceKinds.Stone, "surface mapping");
            var wall = r.Impact(new Vec3(0f, 0f, 10f), ear, SurfaceKinds.Wall, 0.0);
            t.Check(wall.Ricochet, "wall ricochets");

            // Impact(ISurface) overload via SurfaceKinds.ForImpact
            var vehHit = r.Impact(new Vec3(0f, 0f, 10f), ear, new TestSurface { IsVehicle = true }, 0.0);
            t.Check(vehHit.Clip == SurfaceKinds.Metal && vehHit.Ricochet && vehHit.RicochetClip == "ricochet_metal", "vehicle ISurface → metal + ricochet_metal");
            var glassVeh = r.Impact(new Vec3(0f, 0f, 10f), ear, new TestSurface { SurfaceMeta = SurfaceKinds.Glass, IsVehicle = true }, 0.0);
            t.Check(glassVeh.Clip == SurfaceKinds.Glass && !glassVeh.Ricochet, "vehicle glass ISurface → glass without ricochet");
            var nullSurf = r.Impact(new Vec3(0f, 0f, 10f), ear, (ISurface)null, 0.0);
            t.Check(nullSurf.Clip == SurfaceKinds.Stone && nullSurf.Ricochet, "ISurface null → stone");

            // Whiz
            t.Check(SfxRouting.WhizAudible(new Vec3(0f, 0f, 5.9f), ear) && !SfxRouting.WhizAudible(new Vec3(0f, 0f, 6.0f), ear), "whiz within 6 m");
        }
    }
}
