using System;

namespace Kvartal.World.Light.Tests
{
    public static class ProfileTests
    {
        public static void Run(TestContext t)
        {
            Keyframes(t);
            Lamps(t);
            SkyModel(t);
        }

        static void Keyframes(TestContext t)
        {
            var p = new DayEveningProfile();
            // Keyframes use exact table values without blending.
            double[] ks = { 0.0, 0.35, 0.68, 1.0 };
            double[] sunE = { 1.75, 1.48, 1.02, 0.52 };
            double[] expo = { 1.00, 1.04, 1.12, 1.20 };
            for (int i = 0; i < 4; i++)
            {
                var s = p.Sample(ks[i]);
                t.Near(s.SunEnergy, sunE[i], 1e-9, "sun energy at k=" + ks[i]);
                t.Near(s.Exposure, expo[i], 1e-9, "exposure at k=" + ks[i]);
            }
            var s0 = p.Sample(0.0);
            t.Check(Math.Abs(s0.SunColor.R - 1.0f) < 1e-6 && Math.Abs(s0.SunColor.G - 0xf4 / 255f) < 1e-6, "daytime sun color fff4e4");
            t.Near(s0.Evening, 0.0, 1e-12, "evening = 0 until k = 0.35");
            t.Near(p.Sample(1.0).Evening, 1.0, 1e-12, "evening = 1 at k = 1");
            t.Near(s0.FloodGain, 0.25, 1e-12, "stadium floodlights at 25% by day");
            t.Near(p.Sample(1.0).FloodGain, 1.0, 1e-12, "full power by evening");
            // clamp k to range
            t.Near(p.Sample(-3.0).K, 0.0, 0, "k < 0 -> 0");
            t.Near(p.Sample(9.0).SunEnergy, 0.52, 1e-9, "k > 1 -> 1");
            // Sun elevation goes from about 35° (sin 0.62) to the horizon. Keep light elevation at least 0.22 rad.
            t.Near(s0.SunDir.Y, Math.Sin(0.62), 1e-5, "daytime sun elevation 0.62 rad");
            var ev = p.Sample(1.0);
            t.Near(ev.SunDir.Y, Math.Sin(-0.03), 1e-5, "evening sun below horizon");
            t.Near(ev.LightDir.Y, Math.Sin(0.22), 1e-5, "directional light at least 0.22 rad for stable shadows");
            t.Check(Math.Abs(Math.Sqrt(ev.SunDir.X * ev.SunDir.X + ev.SunDir.Y * ev.SunDir.Y + ev.SunDir.Z * ev.SunDir.Z) - 1.0) < 1e-5, "normalized direction");
            // No jumps at segment boundaries.
            double prev = p.Sample(0.0).SunEnergy;
            double worst = 0;
            for (int i = 1; i <= 1000; i++)
            {
                double cur = p.Sample(i / 1000.0).SunEnergy;
                worst = Math.Max(worst, Math.Abs(cur - prev));
                prev = cur;
            }
            t.Check(worst < 0.02, "sun energy changes smoothly (max step " + worst.ToString("0.0000") + ")");
        }

        static void Lamps(TestContext t)
        {
            var p = new DayEveningProfile();
            t.Near(p.StreetLampGain(0.49, 0.5), 0.0, 0, "lamp off before threshold");
            t.Near(p.StreetLampGain(0.5, 0.5), 0.001, 1e-12, "switches on at threshold with minimum 0.001");
            t.Near(p.StreetLampGain(0.5 + 0.18, 0.5), 1.0, 1e-12, "full brightness after 0.18 of cycle");
            t.Near(p.StreetLampGain(0.6, 0.5), Mathd.Smooth(0.5, 0.68, 0.6), 1e-12, "smoothstep ramp");
            t.Near(p.StreetLampGain(1.0, 0.95), 1.0, 1e-12, "Cap denominator at 1.0 near cycle end.");
            // near cycle end, range shrinks to min(thr + ramp, 1)
            var m = new SkyCycleModel();
            m.Start();
            var flood = new bool[40];
            flood[39] = true;
            m.RegisterLamps(flood);
            bool inRange = true;
            for (int i = 0; i < 39; i++) if (m.LampThresholds[i] < 0.5 || m.LampThresholds[i] > 0.72) inRange = false;
            t.Check(inRange, "streetlight thresholds in 0.50–0.72");
            t.Near(m.LampThresholds[39], -1.0, 0, "stadium floodlight threshold −1, always on");
            m.SetTime(0.0);
            t.Check(!m.LampPowered[0] && m.LampPowered[39], "streetlights off and floodlights on by day");
            t.Near(m.LampGain[39], 0.25, 1e-9, "daytime floodlight at 25%");
            m.SetTime(1.0);
            bool allOn = true;
            for (int i = 0; i < 40; i++) if (!m.LampPowered[i] || Math.Abs(m.LampGain[i] - 1.0) > 1e-9) allOn = false;
            t.Check(allOn, "all at full power in the evening");
            // Lamps turn on in stages.
            m.SetTime(0.6);
            int on = 0;
            for (int i = 0; i < 39; i++) if (m.LampPowered[i]) on++;
            t.Check(on > 0 && on < 39, "some streetlights on at k = 0.6 (" + on + " of 39)");
            // seed 7 reproduces first random values
            var m2 = new SkyCycleModel();
            m2.Start();
            m2.RegisterLamps(new[] { false, false });
            uint s = 7;
            s = unchecked(s * 1664525u + 1013904223u);
            t.Near(m2.LampThresholds[0], 0.5 + 0.22 * (s / 4294967296.0), 1e-12, "first LCG threshold for seed 7");
        }

        static void SkyModel(TestContext t)
        {
            var m = new SkyCycleModel();
            m.Start();
            t.Near(m.Minutes, 6.0, 0, "default transition lasts 6 minutes");
            t.Near(m.K, 0.0, 0, "starts in daylight");
            m.Tick(180.0);
            t.Near(m.K, 0.5, 1e-12, "k = 0.5 after 3 minutes");
            m.Tick(1000.0);
            t.Near(m.K, 1.0, 0, "time stops at the end");
            m.Freeze = true;
            m.SetTime(0.3);
            m.Tick(100.0);
            t.Near(m.K, 0.3, 1e-12, "freeze stops time but allows SetTime");
            // Light direction hysteresis ignores small changes and responds to large ones.
            m.SetTime(0.5);
            var d1 = m.Frame.AppliedLightDir;
            m.SetTime(0.5001);
            t.Check(m.Frame.AppliedLightDir.Equals(d1), "changes below 0.005 leave light orientation unchanged");
            m.SetTime(0.9);
            t.Check(!m.Frame.AppliedLightDir.Equals(d1), "large change rotates light");
            // Disable HDRI blending without textures.
            m.SetTime(0.0);
            t.Near(m.Frame.HdriMix, 0.0, 0, "hdri_mix = 0 without HDRI");
            m.HdriOk = true;
            m.SetTime(0.0);
            t.Near(m.Frame.HdriMix, 0.85, 1e-9, "daytime hdri_mix = 0.85 with HDRI");
            t.Near(SkyCycleModel.HdriEnergy(1.26), 0.55 / 1.26, 1e-12, "HDRI energy normalizes mean brightness to 0.55");
            t.Near(SkyCycleModel.HdriEnergy(0.0), 55.0, 1e-9, "mean brightness floor 0.01");
            // moon elevation rises from −0.08 to 0.34 rad by evening
            m.SetTime(0.0);
            t.Near(m.Frame.MoonDir.Y, Math.Sin(-0.08), 1e-5, "daytime moon below horizon");
            m.SetTime(1.0);
            t.Near(m.Frame.MoonDir.Y, Math.Sin(0.34), 1e-5, "evening moon elevation 0.34 rad");
            // rain intensifies toward evening from 0.35 to 0.75
            m.SetTime(0.0); t.Near(m.Frame.Rain, 0.35, 1e-9, "daytime rain 0.35");
            m.SetTime(1.0); t.Near(m.Frame.Rain, 0.75, 1e-9, "evening rain 0.75");
            m.SetTime(0.0); t.Near(m.Frame.Wet, 0.70, 1e-9, "daytime wetness 0.70");
            m.SetTime(1.0); t.Near(m.Frame.Wet, 0.95, 1e-9, "evening wetness 0.95");
            t.Near(m.Frame.LitWindows, 0.34, 1e-9, "evening windows lit at 0.34");
            m.SetTime(0.0); t.Near(m.Frame.LitWindows, 0.0, 1e-9, "windows unlit by day");
        }
    }
}
