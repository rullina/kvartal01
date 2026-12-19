using System;
using Kvartal.Contracts;
using System.IO;
using System.Text.Json;

namespace Kvartal.World.Light.Tests
{
    /// <summary>
    /// Сверка с Godot. golden/sky_golden.json выгружает tools/unity-sky/godot/export_sky.gd из настоящих
    /// day_evening_cycle.gd и sky_cycle.gd (без правок): профиль sample(k), street_lamp_gain, затем set_time(k) и
    /// чтение Environment, DirectionalLight3D и параметров шейдера неба. Допуск 2e-5 (Godot хранит float32).
    /// </summary>
    public static class GoldenTests
    {
        const double Tol = 2e-5;

        sealed class Cmp
        {
            readonly TestContext t;
            readonly string where;
            public int Bad;
            public Cmp(TestContext t, string where) { this.t = t; this.where = where; }

            void Fail(string field, string what)
            {
                Bad++;
                if (Bad <= 4) t.Check(false, "golden " + where + " " + field + ": " + what);
                else t.Failures++;
                t.Checks++;
            }

            public void Num(string field, double actual, JsonElement g)
            {
                t.Checks++;
                double e = g.GetDouble();
                if (Math.Abs(actual - e) > Tol * Math.Max(1.0, Math.Abs(e))) Fail(field, actual.ToString("R") + " против " + e.ToString("R"));
            }

            public void Color(string field, Rgba c, JsonElement g)
            {
                Num(field + ".r", c.R, g[0]); Num(field + ".g", c.G, g[1]); Num(field + ".b", c.B, g[2]); Num(field + ".a", c.A, g[3]);
            }

            public void Vec(string field, Vec3 v, JsonElement g)
            {
                Num(field + ".x", v.X, g[0]); Num(field + ".y", v.Y, g[1]); Num(field + ".z", v.Z, g[2]);
            }
        }

        public static void Run(TestContext t)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "golden", "sky_golden.json");
            if (!File.Exists(path)) path = Path.Combine("golden", "sky_golden.json");
            if (!File.Exists(path)) { t.Check(false, "нет golden/sky_golden.json"); return; }
            using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
            {
                var root = doc.RootElement;
                CycleRows(t, root.GetProperty("cycle"));
                SkyRun(t, "sky_default", root.GetProperty("sky_default"), new LookParams(), 1.0);
                SkyRun(t, "sky_tweaked", root.GetProperty("sky_tweaked"), new LookParams
                {
                    FogMul = 1.5, Vfog = 0.002, VfogAlbedoLift = 0.3, FogSky = 0.2, Contrast = 1.3, Saturation = 1.1,
                    AmbientMul = 0.8, SunMul = 1.3, ExposureDay = 1.1, Tonemap = 3, White = 6.0,
                }, 0.9);
            }
        }

        static void CycleRows(TestContext t, JsonElement cycle)
        {
            var p = new DayEveningProfile();
            foreach (var row in cycle.GetProperty("rows").EnumerateArray())
            {
                double k = row.GetProperty("k").GetDouble();
                var g = row.GetProperty("sample");
                var s = p.Sample(k);
                var c = new Cmp(t, "cycle k=" + k);
                c.Num("k", s.K, g.GetProperty("k")); c.Num("evening", s.Evening, g.GetProperty("evening"));
                c.Vec("sun_dir", s.SunDir, g.GetProperty("sun_dir")); c.Vec("light_dir", s.LightDir, g.GetProperty("light_dir"));
                c.Color("sun_color", s.SunColor, g.GetProperty("sun_color")); c.Num("sun_energy", s.SunEnergy, g.GetProperty("sun_energy"));
                c.Color("ambient_color", s.AmbientColor, g.GetProperty("ambient_color")); c.Num("ambient_energy", s.AmbientEnergy, g.GetProperty("ambient_energy"));
                c.Color("fog_color", s.FogColor, g.GetProperty("fog_color")); c.Num("fog_density", s.FogDensity, g.GetProperty("fog_density"));
                c.Num("fog_sky", s.FogSky, g.GetProperty("fog_sky")); c.Num("vfog_density", s.VfogDensity, g.GetProperty("vfog_density"));
                c.Num("vfog_lift", s.VfogLift, g.GetProperty("vfog_lift")); c.Num("exposure", s.Exposure, g.GetProperty("exposure"));
                c.Num("contrast", s.Contrast, g.GetProperty("contrast")); c.Num("saturation", s.Saturation, g.GetProperty("saturation"));
                c.Num("sky_day", s.SkyDay, g.GetProperty("sky_day")); c.Num("sky_moon", s.SkyMoon, g.GetProperty("sky_moon"));
                c.Num("sky_glow", s.SkyGlow, g.GetProperty("sky_glow")); c.Num("sky_sun", s.SkySun, g.GetProperty("sky_sun"));
                c.Num("sky_bright", s.SkyBright, g.GetProperty("sky_bright")); c.Num("hdri_mix", s.HdriMix, g.GetProperty("hdri_mix"));
                c.Num("hdri_day_w", s.HdriDayW, g.GetProperty("hdri_day_w")); c.Num("flood_gain", s.FloodGain, g.GetProperty("flood_gain"));
            }
            int n = 0;
            foreach (var row in cycle.GetProperty("gains").EnumerateArray())
            {
                var c = new Cmp(t, "street_lamp_gain thr=" + row.GetProperty("thr") + " k=" + row.GetProperty("k"));
                c.Num("gain", p.StreetLampGain(row.GetProperty("k").GetDouble(), row.GetProperty("thr").GetDouble()), row.GetProperty("gain"));
                n++;
            }
            t.Check(n == 50, "50 значений яркости фонаря в эталоне, найдено " + n);
        }

        static void SkyRun(TestContext t, string name, JsonElement run, LookParams look, double brightness)
        {
            var m = new SkyCycleModel { Look = look, Brightness = brightness, HdriOk = run.GetProperty("hdri_ok").GetBoolean() };
            m.Start();
            t.Near(m.Minutes, run.GetProperty("minutes").GetDouble(), 1e-9, name + " минут цикла");
            var flood = new bool[12];
            for (int i = 10; i < 12; i++) flood[i] = true;
            m.RegisterLamps(flood);
            var thr = run.GetProperty("thresholds");
            for (int i = 0; i < 12; i++) new Cmp(t, name + " порог фонаря " + i).Num("thr", m.LampThresholds[i], thr[i]);
            foreach (var row in run.GetProperty("rows").EnumerateArray())
            {
                double k = row.GetProperty("set_k").GetDouble();
                m.SetTime(k);
                var g = row.GetProperty("state");
                var f = m.Frame;
                var c = new Cmp(t, name + " k=" + k);
                c.Num("k", m.K, g.GetProperty("k")); c.Num("time", m.Time, g.GetProperty("time"));
                c.Num("rain", f.Rain, g.GetProperty("rain_k"));
                c.Color("light_color", f.LightColor, g.GetProperty("light_color")); c.Num("light_energy", f.LightEnergy, g.GetProperty("light_energy"));
                // луч света идёт из LightDir: узел смотрит в -LightDir (с гистерезисом 0,005, как в Godot)
                var fw = g.GetProperty("light_forward");
                c.Num("light_forward.x", -f.AppliedLightDir.X, fw[0]); c.Num("light_forward.y", -f.AppliedLightDir.Y, fw[1]); c.Num("light_forward.z", -f.AppliedLightDir.Z, fw[2]);
                c.Color("ambient_color", f.AmbientColor, g.GetProperty("ambient_color")); c.Num("ambient_energy", f.AmbientEnergy, g.GetProperty("ambient_energy"));
                c.Color("fog_color", f.FogColor, g.GetProperty("fog_color")); c.Num("fog_density", f.FogDensity, g.GetProperty("fog_density"));
                c.Num("fog_sky_affect", f.FogSkyAffect, g.GetProperty("fog_sky_affect"));
                c.Num("vfog_density", f.VfogDensity, g.GetProperty("vfog_density")); c.Color("vfog_albedo", f.VfogAlbedo, g.GetProperty("vfog_albedo"));
                c.Num("tonemap_mode", f.TonemapMode, g.GetProperty("tonemap_mode")); c.Num("tonemap_white", f.TonemapWhite, g.GetProperty("tonemap_white"));
                c.Num("tonemap_exposure", f.TonemapExposure, g.GetProperty("tonemap_exposure"));
                c.Num("contrast", f.Contrast, g.GetProperty("contrast")); c.Num("saturation", f.Saturation, g.GetProperty("saturation"));
                var ds = g.GetProperty("dawn_s");
                c.Num("dawn_s.x", f.SkyDay, ds[0]); c.Num("dawn_s.y", f.SkyMoon, ds[1]); c.Num("dawn_s.z", f.SkyGlow, ds[2]); c.Num("dawn_s.w", f.SkySun, ds[3]);
                c.Vec("sun_dir", f.SunDir, g.GetProperty("sun_dir")); c.Vec("moon_dir", f.MoonDir, g.GetProperty("moon_dir"));
                var ft = g.GetProperty("fog_tint");
                c.Num("fog_tint.r", f.FogTint.R, ft[0]); c.Num("fog_tint.g", f.FogTint.G, ft[1]); c.Num("fog_tint.b", f.FogTint.B, ft[2]);
                c.Num("sky_brightness", f.SkyBrightness, g.GetProperty("sky_brightness"));
                c.Num("hdri_mix", f.HdriMix, g.GetProperty("hdri_mix")); c.Num("hdri_day_w", f.HdriDayW, g.GetProperty("hdri_day_w"));
                var lamps = g.GetProperty("lamps");
                double[][] energies = { new[] { 4.0, 2.0 }, new[] { 6.0 } };
                for (int i = 0; i < 12; i++)
                {
                    var gl = lamps[i];
                    t.Check(m.LampPowered[i] == gl.GetProperty("powered").GetBoolean(), name + " k=" + k + " фонарь " + i + " включён");
                    var en = i < 10 ? energies[0] : energies[1];
                    var ge = gl.GetProperty("energies");
                    for (int j = 0; j < en.Length; j++)
                    {
                        // фонарь не горит: Godot энергию не трогает (остаётся исходной), поэтому сравниваем только горящие
                        if (!m.LampPowered[i]) continue;
                        c.Num("энергия фонаря " + i + "/" + j, en[j] * m.LampGain[i], ge[j]);
                    }
                }
                t.Checks++;
                if (c.Bad > 0) t.Check(false, name + " k=" + k + ": расхождений " + c.Bad);
            }
            // ход времени: 100 шагов по 1 с, заморозка, потолок
            var st = run.GetProperty("stepping");
            m.SetTime(0.0);
            for (int i = 0; i < 100; i++)
            {
                m.Tick(1.0);
                for (int s = 0; s < 4; s++)
                {
                    var e = st[s];
                    if (e.GetProperty("step").GetInt32() == i + 1)
                    {
                        t.Near(m.K, e.GetProperty("k").GetDouble(), 1e-9, name + " шаг " + (i + 1) + " k");
                        t.Near(m.Time, e.GetProperty("time").GetDouble(), 1e-9, name + " шаг " + (i + 1) + " время");
                    }
                }
            }
            m.Freeze = true;
            m.Tick(5.0);
            t.Near(m.K, st[4].GetProperty("frozen_k").GetDouble(), 1e-9, name + " заморозка держит k");
            m.Freeze = false;
            for (int i = 0; i < 300; i++) m.Tick(1.0);
            t.Near(m.K, st[5].GetProperty("clamped_k").GetDouble(), 1e-9, name + " потолок k = 1");
            t.Near(m.Time, st[5].GetProperty("time").GetDouble(), 1e-9, name + " потолок времени 360 с");
        }
    }
}
