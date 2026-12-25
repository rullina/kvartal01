using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

namespace Kvartal.Fx.Tests
{
    /// <summary>
    /// Godot comparison. tests/fx_trace.gd records tests/golden/fx_trace.json using the real Explosion, VehBurner,
    /// VehDebris, CamShake, SoftDust and VehFx. Record all particle, light and layer parameters and their evolution
    /// at manual 1/60 s steps. Use 2e-5 relative tolerance for the engine's many float32 fields.
    /// Check random debris trajectories against ranges.
    /// </summary>
    public static class GoldenTests
    {
        private static readonly Vector3 Center = new Vector3(2, 3, -4);
        private const double Ground = 2.0;            // In an empty world the ground is at y - 1.

        public static void Run(TestContext t, string[] args)
        {
            string path = Find(args);
            if (path == null) { t.Check(false, "golden: tests/golden/fx_trace.json not found (capture with godot tests/fx_trace.tscn)"); return; }
            using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
            {
                var root = doc.RootElement;
                foreach (var e in root.GetProperty("explosions").EnumerateArray()) Explosion(t, e);
                int bi = 0;
                foreach (var b in root.GetProperty("burners").EnumerateArray()) Burner(t, b, bi++);
                int di = 0;
                foreach (var d in root.GetProperty("debris").EnumerateArray()) Debris(t, d, di++);
                Shake(t, root.GetProperty("shake"));
                Lib(t, root.GetProperty("lib"));
            }
        }

        private static string Find(string[] args)
        {
            foreach (var a in args)
                if (a.StartsWith("--golden=")) return Path.Combine(a.Substring("--golden=".Length), "fx_trace.json");
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
            {
                string probe = Path.Combine(dir.FullName, "tests", "golden", "fx_trace.json");
                if (File.Exists(probe)) return probe;
            }
            return null;
        }

        // ---- JSON input ----
        private static double D(JsonElement e, string k) { return e.GetProperty(k).GetDouble(); }
        private static bool B(JsonElement e, string k) { return e.GetProperty(k).GetBoolean(); }
        private static int I(JsonElement e, string k) { return e.GetProperty(k).GetInt32(); }
        private static string S(JsonElement e, string k) { return e.GetProperty(k).GetString(); }
        private static Vector3 V(JsonElement e) { return new Vector3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble()); }
        private static Vector3 V(JsonElement e, string k) { return V(e.GetProperty(k)); }

        private static void Vec(TestContext t, Vector3 a, JsonElement e, string label)
        {
            t.Close(a.X, e[0].GetDouble(), label + ".x");
            t.Close(a.Y, e[1].GetDouble(), label + ".y");
            t.Close(a.Z, e[2].GetDouble(), label + ".z");
        }

        private static void Col(TestContext t, Rgba c, JsonElement e, string label)
        {
            t.Close(c.R, e[0].GetDouble(), label + ".r");
            t.Close(c.G, e[1].GetDouble(), label + ".g");
            t.Close(c.B, e[2].GetDouble(), label + ".b");
            t.Close(c.A, e[3].GetDouble(), label + ".a");
        }

        private static void Ramp(TestContext t, ColorRamp r, JsonElement e, string label)
        {
            var offs = e.GetProperty("offsets");
            var cols = e.GetProperty("colors");
            t.Check(offs.GetArrayLength() == r.Offsets.Length, label + ": stop count");
            for (int i = 0; i < Math.Min(r.Offsets.Length, offs.GetArrayLength()); i++)
            {
                t.Close(r.Offsets[i], offs[i].GetDouble(), label + ": offset " + i);
                Col(t, r.Colors[i], cols[i], label + ": colour " + i);
            }
        }

        private static void Curve(TestContext t, FxCurve c, JsonElement e, string label)
        {
            var xs = e.GetProperty("xs");
            var ys = e.GetProperty("sample");
            var bs = e.GetProperty("baked");
            for (int i = 0; i < xs.GetArrayLength(); i++)
            {
                double x = xs[i].GetDouble();
                t.Near(c.Sample(x), ys[i].GetDouble(), 2e-6, label + ": sample at " + x);
                t.Near(c.SampleBaked(x), bs[i].GetDouble(), 2e-3, label + ": baked at " + x);
            }
        }

        private static void Light(TestContext t, LightSpec l, JsonElement e, string label)
        {
            Col(t, l.Color, e.GetProperty("color"), label + " colour");
            t.Close(l.Range, D(e, "range"), label + " range");
            t.Close(l.Attenuation, D(e, "attenuation"), label + " attenuation");
            Vec(t, l.Offset, e.GetProperty("pos"), label + " pos");
            t.Check(l.Shadow == B(e, "shadow"), label + " shadow");
            t.Close(l.FogEnergy, D(e, "fog"), label + " fog");
        }

        /// <summary>Shared particle fields plus a burst or continuous emitter.</summary>
        private static void Particles(TestContext t, JsonElement p, string label, int amount, double life, double rand,
            double explosiveness, double randomness, bool oneShot, Vector3 dir, double spread, double flatness,
            double velMin, double velMax, Vector3 gravity, double dampMin, double dampMax, double spin,
            EmissionShape shape, double sphere, double ringR, double ringIn, double ringH, bool local,
            double quad, FxMat mat, FxCurve curve, ColorRamp ramp, bool checkScale, double scaleMin, double scaleMax)
        {
            t.Check(I(p, "amount") == amount, label + ": amount " + I(p, "amount") + " vs " + amount);
            t.Close(life, D(p, "lifetime"), label + ": lifetime");
            t.Close(rand, D(p, "rand"), label + ": lifetime randomness");
            t.Close(explosiveness, D(p, "explosiveness"), label + ": explosiveness");
            t.Close(randomness, D(p, "randomness"), label + ": randomness");
            t.Check(B(p, "one_shot") == oneShot, label + ": one_shot");
            Vec(t, dir, p.GetProperty("direction"), label + ": direction");
            t.Close(spread, D(p, "spread"), label + ": spread");
            t.Close(flatness, D(p, "flatness"), label + ": flatness");
            t.Close(velMin, D(p, "vel_min"), label + ": vel min");
            t.Close(velMax, D(p, "vel_max"), label + ": vel max");
            Vec(t, gravity, p.GetProperty("gravity"), label + ": gravity");
            t.Close(dampMin, D(p, "damp_min"), label + ": damping min");
            t.Close(dampMax, D(p, "damp_max"), label + ": damping max");
            t.Close(-180.0, D(p, "angle_min"), label + ": angle min");
            t.Close(180.0, D(p, "angle_max"), label + ": angle max");
            if (!double.IsNaN(spin))
            {
                t.Close(-spin, D(p, "spin_min"), label + ": spin min");
                t.Close(spin, D(p, "spin_max"), label + ": spin max");
            }
            t.Check(I(p, "shape") == (int)shape, label + ": emission shape " + I(p, "shape") + " vs " + (int)shape);
            if (shape == EmissionShape.Sphere) t.Close(sphere, D(p, "sphere_radius"), label + ": sphere radius");
            if (shape == EmissionShape.Ring)
            {
                t.Close(ringR, D(p, "ring_radius"), label + ": ring radius");
                t.Close(ringIn, D(p, "ring_inner"), label + ": ring inner");
                t.Close(ringH, D(p, "ring_height"), label + ": ring height");
                Vec(t, Vector3.UnitY, p.GetProperty("ring_axis"), label + ": ring axis");
            }
            t.Check(B(p, "local") == local, label + ": local coords");
            t.Check(I(p, "shadow") == 0, label + ": no shadows");
            t.Close(quad, p.GetProperty("quad")[0].GetDouble(), label + ": quad size");
            t.Check(S(p, "mat") == mat.ToString().ToLowerInvariant(), label + ": material " + S(p, "mat"));
            if (curve != null) Curve(t, curve, p.GetProperty("curve"), label + " scale curve");
            if (ramp != null) Ramp(t, ramp, p.GetProperty("ramp"), label + " ramp");
            if (checkScale)
            {
                t.Close(scaleMin, D(p, "scale_min"), label + ": scale min");
                t.Close(scaleMax, D(p, "scale_max"), label + ": scale max");
            }
        }

        private static void Burst(TestContext t, PlacedBurst pb, JsonElement p, string label)
        {
            var b = pb.Spec;
            Particles(t, p, label, b.Amount, b.Life, b.Rand, b.Explode, BurstSpec.Randomness, true, b.Dir, b.Spread, b.Flatness,
                b.VelMin, b.VelMax, b.Gravity, b.DampMin, b.DampMax, b.Spin, b.Shape, b.SphereRadius, b.RingRadius, b.RingInner,
                BurstSpec.RingHeight, b.Local, b.QuadSize, b.Mat, b.ScaleCurve, b.Ramp, true, b.ScaleMin, BurstSpec.ScaleMax);
            t.Check(B(p, "emitting") == b.StartsEmitting, label + ": emitting at start");
            Vec(t, pb.Position(Center, Ground), p.GetProperty("global"), label + ": position");
        }

        // ---- explosions ----
        private static void Explosion(TestContext t, JsonElement e)
        {
            double P = D(e, "power");
            string L = "explosion " + P;
            var spec = ExplosionSpec.Build(P);
            t.Close(Ground, D(e, "ground"), L + ": ground fallback");
            Light(t, spec.Flash, e.GetProperty("flash"), L + " flash");
            Light(t, spec.Core, e.GetProperty("core"), L + " core");
            var layers = e.GetProperty("layers");
            t.Check(layers.GetArrayLength() == spec.Layers.Count, L + ": layer count");
            for (int i = 0; i < Math.Min(layers.GetArrayLength(), spec.Layers.Count); i++)
            {
                var a = spec.Layers[i];
                var j = layers[i];
                string l = L + " layer " + i;
                t.Check(S(j, "kind") == a.Kind.ToString().ToLowerInvariant(), l + ": kind " + S(j, "kind"));
                t.Close(a.R0, D(j, "r0"), l + ": r0");
                t.Close(a.R1, D(j, "r1"), l + ": r1");
                t.Close(a.Life, D(j, "life"), l + ": life");
                t.Close(a.A0, D(j, "a0"), l + ": a0");
                Col(t, a.Color, j.GetProperty("c"), l + " colour");
                t.Close(a.WorldY(Center.Y, Ground), D(j, "world_y"), l + ": world y");
                t.Check(I(j, "blend") == 1 && I(j, "shading") == 0 && I(j, "cull") == 2, l + ": additive, unshaded, double-sided");
                t.Check(I(j, "billboard") == (a.Kind == BlastLayerKind.Flare ? 1 : 0), l + ": billboard only for flares");
            }
            var parts = e.GetProperty("particles");
            t.Check(parts.GetArrayLength() == spec.Bursts.Count, L + ": burst count");
            for (int i = 0; i < Math.Min(parts.GetArrayLength(), spec.Bursts.Count); i++)
                Burst(t, spec.Bursts[i], parts[i], L + " burst " + i);
            // debris
            var deb = e.GetProperty("debris");
            t.Check(deb.GetArrayLength() == spec.DebrisCount, L + ": debris count " + deb.GetArrayLength() + " vs " + spec.DebrisCount);
            int n = 0;
            foreach (var d in deb.EnumerateArray())
            {
                var size = V(d, "mesh");
                var pos = V(d, "pos");
                string err = DebrisBounds.Check(n, size, pos - Center, V(d, "vel"), V(d, "ang"), D(d, "life"), D(d, "burn"), B(d, "ember"));
                t.Check(err == null, L + " debris " + n + ": " + err);
                t.Close(DebrisModel.Mass(size), D(d, "mass"), L + " debris " + n + ": mass");
                Vec(t, DebrisModel.ShapeSize(size), d.GetProperty("shape"), L + " debris " + n + ": shape");
                t.Check(I(d, "layer") == DebrisModel.CollisionLayer && I(d, "mask") == DebrisModel.CollisionMask && B(d, "ccd"), L + ": debris layers");
                t.Close(DebrisModel.Bounce, D(d, "bounce"), L + ": debris bounce");
                t.Close(DebrisModel.Friction, D(d, "friction"), L + ": debris friction");
                n++;
            }
            // scorch mark and shake
            var decal = e.GetProperty("decal");
            Vec(t, new Vector3((float)spec.ScorchSize, 3f, (float)spec.ScorchSize), decal.GetProperty("size"), L + " scorch size");
            Vec(t, new Vector3(Center.X, (float)Ground, Center.Z), decal.GetProperty("pos"), L + " scorch position");
            t.Close(spec.ShakeAmount(FxLib.NoCameraDistance), D(e, "shake"), L + ": camera shake");
            // 1/60 s steps as in the trace
            var series = e.GetProperty("series");
            var pb = new ExplosionPlayback(spec);
            double tt = 0.0, dt = 1.0 / 60.0;
            int next = 0;
            var times = new[] { 0.0, 0.05, 0.1, 0.14, 0.2, 0.3, 0.45, 0.7, 1.0, 1.6, 2.5, 3.0, 3.1, 4.5, 8.0, 12.0, 12.2 };
            while (next < times.Length)
            {
                if (tt + 1e-9 >= times[next])
                {
                    var s = series[next];
                    string l = L + " t=" + times[next];
                    t.Near(pb.T, D(s, "t"), 1e-9, l + ": time");
                    t.Close(pb.FlashEnergy, D(s, "flash"), l + ": flash energy");
                    t.Close(pb.CoreEnergy, D(s, "core"), l + ": core energy");
                    t.Check(pb.FlashVisible == B(s, "flash_visible") && pb.CoreVisible == B(s, "core_visible"), l + ": light visibility");
                    var ls = s.GetProperty("layers");
                    for (int i = 0; i < ls.GetArrayLength(); i++)
                    {
                        t.Check(pb.Layers[i].Visible == ls[i][0].GetBoolean(), l + " layer " + i + ": visible");
                        t.Close(pb.Layers[i].Scale, ls[i][1].GetDouble(), l + " layer " + i + ": scale");
                        t.Near(pb.Layers[i].Alpha, ls[i][2].GetDouble(), 2e-6, l + " layer " + i + ": alpha");
                    }
                    t.Check(pb.Finished == B(s, "freed"), l + ": freed");
                    next++;
                    continue;
                }
                pb.Step(dt);
                tt += dt;
            }
        }

        // ---- burner ----
        private static void Burner(TestContext t, JsonElement b, int index)
        {
            string L = "burner " + index;
            var cfg = b.GetProperty("cfg");
            var s = new BurnerSettings();
            foreach (var p in cfg.EnumerateObject())
            {
                double v = p.Value.ValueKind == JsonValueKind.True ? 1 : (p.Value.ValueKind == JsonValueKind.False ? 0 : p.Value.GetDouble());
                switch (p.Name)
                {
                    case "smoke": s.Smoke = v; break;
                    case "fire": s.Fire = v; break;
                    case "dark": s.Dark = v; break;
                    case "size": s.Size = v; break;
                    case "duration": s.Duration = v; break;
                    case "fade_s": s.FadeS = v; break;
                    case "with_light": s.WithLight = v != 0; break;
                    case "spread_radius": s.SpreadRadius = v; break;
                }
            }
            var m = new BurnerModel(s);
            var lv = b.GetProperty("levels");
            if (lv.GetArrayLength() > 0) m.SetLevels(lv[0].GetDouble(), lv[1].GetDouble(), lv[2].GetDouble());
            var sm = m.BuildSmoke();
            var fi = m.BuildFire();
            Emitter(t, b.GetProperty("smoke"), L + " smoke", sm, m.SmokeEmitting, m.SmokeScaleMin, m.SmokeScaleMax, m.SmokeRamp);
            Emitter(t, b.GetProperty("fire"), L + " fire", fi, m.FireEmitting, m.FireScaleMin, m.FireScaleMax, null);
            if (s.WithLight)
            {
                var ls = m.BuildLight();
                var lj = b.GetProperty("light");
                t.Close(ls.Range, D(lj, "range"), L + " light range");
                Vec(t, ls.Offset, lj.GetProperty("pos"), L + " light pos");
                Col(t, ls.Color, lj.GetProperty("color"), L + " light colour");
                t.Check(ls.Shadow == B(lj, "shadow"), L + " light shadow");
                t.Check(m.LightVisible == B(lj, "visible"), L + " light visible at start");
            }
            else t.Check(b.TryGetProperty("light", out _) == false, L + ": no light node");
            var series = b.GetProperty("series");
            var times = new[] { 0.0, 0.5, 1.0, 3.0, 7.9, 8.1, 10.0, 15.0, 19.0, 19.9, 20.1, 25.0, 25.9, 26.1 };
            double dt = 1.0 / 60.0;
            var m2 = new BurnerModel(Clone(s, cfg, lv));
            if (lv.GetArrayLength() > 0) m2.SetLevels(lv[0].GetDouble(), lv[1].GetDouble(), lv[2].GetDouble());
            int next = 0, guard = 0, got = 0;
            while (next < times.Length && guard < 5000)
            {
                guard++;
                if (m2.T + 1e-9 >= times[next])
                {
                    if (got >= series.GetArrayLength()) { t.Check(false, L + ": series shorter than expected at t=" + times[next]); break; }
                    var j = series[got++];
                    string l = L + " t=" + times[next];
                    t.Near(m2.T, D(j, "t"), 1e-9, l + ": time");
                    t.Close(m2.Fade(), D(j, "fade"), l + ": fade");
                    t.Check(m2.SmokeEmitting == B(j, "smoke_emitting") && m2.FireEmitting == B(j, "fire_emitting"), l + ": emitting");
                    t.Close(m2.SmokeScaleMin, j.GetProperty("smoke_scale")[0].GetDouble(), l + ": smoke scale min");
                    t.Close(m2.SmokeScaleMax, j.GetProperty("smoke_scale")[1].GetDouble(), l + ": smoke scale max");
                    t.Close(m2.FireScaleMin, j.GetProperty("fire_scale")[0].GetDouble(), l + ": fire scale min");
                    t.Close(m2.FireScaleMax, j.GetProperty("fire_scale")[1].GetDouble(), l + ": fire scale max");
                    Ramp(t, m2.SmokeRamp, j.GetProperty("smoke_ramp"), l + " smoke ramp");
                    t.Check(m2.Freed == B(j, "freed"), l + ": freed");
                    if (s.WithLight)
                    {
                        t.Check(m2.LightVisible == B(j, "light_visible"), l + ": light visible");
                        t.Close(m2.LightEnergy, D(j, "light_energy"), l + ": light energy");
                    }
                    next++;
                    continue;
                }
                if (m2.Freed) break;
                m2.Step(dt);
            }
            t.Check(got == series.GetArrayLength(), L + ": series length " + got + " vs " + series.GetArrayLength());
        }

        private static BurnerSettings Clone(BurnerSettings s, JsonElement cfg, JsonElement levels)
        {
            // Read initial settings from cfg again before set_levels.
            var c = new BurnerSettings();
            foreach (var p in cfg.EnumerateObject())
            {
                double v = p.Value.ValueKind == JsonValueKind.True ? 1 : (p.Value.ValueKind == JsonValueKind.False ? 0 : p.Value.GetDouble());
                switch (p.Name)
                {
                    case "smoke": c.Smoke = v; break;
                    case "fire": c.Fire = v; break;
                    case "dark": c.Dark = v; break;
                    case "size": c.Size = v; break;
                    case "duration": c.Duration = v; break;
                    case "fade_s": c.FadeS = v; break;
                    case "with_light": c.WithLight = v != 0; break;
                    case "spread_radius": c.SpreadRadius = v; break;
                }
            }
            return c;
        }

        private static void Emitter(TestContext t, JsonElement p, string label, EmitterSpec e, bool emitting, double smin, double smax, ColorRamp dynamicRamp)
        {
            Particles(t, p, label, e.Amount, e.Lifetime, e.Rand, 0.0, 0.0, false, e.Direction, e.Spread, 0.0, e.VelMin, e.VelMax,
                e.Gravity, e.DampMin, e.DampMax, double.NaN, e.Shape, e.SphereRadius, 0, 0, 0, e.Local, e.QuadSize, e.Mat, e.ScaleCurve, e.Ramp, false, 0, 0);
            // The burner specifies angular velocity as a range without assuming symmetry.
            t.Close(e.SpinMin, D(p, "spin_min"), label + ": spin min (range)");
            t.Close(e.SpinMax, D(p, "spin_max"), label + ": spin max (range)");
            t.Check(B(p, "emitting") == emitting, label + ": emitting");
            t.Close(smin, D(p, "scale_min"), label + ": scale min");
            t.Close(smax, D(p, "scale_max"), label + ": scale max");
            if (dynamicRamp != null) Ramp(t, dynamicRamp, p.GetProperty("ramp"), label + " dynamic ramp");
        }

        // ---- fragment ----
        private static void Debris(TestContext t, JsonElement d, int index)
        {
            string L = "debris " + index;
            var size = V(d, "size");
            double life = D(d, "life"), burn = D(d, "burn");
            t.Close(DebrisModel.Mass(size), D(d, "mass"), L + ": mass");
            Vec(t, DebrisModel.ShapeSize(size), d.GetProperty("shape"), L + ": shape");
            t.Check((burn > 0.0) == B(d, "has_fire"), L + ": fire present");
            if (burn > 0.0)
            {
                var f = DebrisModel.FireEmitter();
                var p = d.GetProperty("fire");
                Particles(t, p, L + " fire", f.Amount, f.Lifetime, f.Rand, 0.0, 0.0, false, f.Direction, f.Spread, 0.0, f.VelMin, f.VelMax,
                    f.Gravity, f.DampMin, f.DampMax, 0.0, f.Shape, 0, 0, 0, 0, f.Local, f.QuadSize, f.Mat, f.ScaleCurve, f.Ramp, false, 0, 0);
                t.Close(0.0, D(p, "spin_min"), L + " fire: no spin");
                t.Check(B(p, "emitting"), L + " fire: emitting");
            }
            var st = new DebrisState(life, burn);
            var series = d.GetProperty("series");
            var times = new List<double> { 0.0, 0.5, burn - 0.05, burn + 0.05, life - 0.05, life + 0.3, life + 0.9, life + 1.4, life + 1.6 };
            times.Sort();
            double dt = 1.0 / 60.0;
            int next = 0, guard = 0;
            while (next < times.Count && guard < 5000)
            {
                guard++;
                if (st.T + 1e-9 >= times[next])
                {
                    var j = series[next];
                    string l = L + " t=" + times[next].ToString("0.00");
                    t.Near(st.T, D(j, "t"), 1e-9, l + ": time");
                    t.Close(st.Scale, D(j, "scale"), l + ": scale");
                    t.Check(st.FireEmitting == B(j, "fire_emitting"), l + ": fire emitting");
                    t.Check(!st.HasFire == B(j, "fire_null"), l + ": fire node gone");
                    t.Check(st.Freed == B(j, "freed"), l + ": freed");
                    next++;
                    continue;
                }
                st.Step(dt);
            }
            t.Check(next == series.GetArrayLength(), L + ": series length");
        }

        // ---- shake ----
        private static void Shake(TestContext t, JsonElement j)
        {
            var rows = j.GetProperty("rows");
            var s = new CamShake();
            double dt = 1.0 / 60.0;
            int r = 0;
            s.Add(0.5);
            for (int i = 0; i < 240; i++)
            {
                s.Step(dt, true, true);
                if (i % 6 == 0) Row(t, s, rows[r++], i);
            }
            s.Add(0.9); s.Add(0.9);
            t.Close(s.Level, D(j, "clamp"), "shake: clamp");
            for (int i = 0; i < 120; i++)
            {
                s.Step(dt, true, true);
                if (i % 6 == 0) Row(t, s, rows[r++], 1000 + i);
            }
            t.Check(r == rows.GetArrayLength(), "shake: row count " + r + " vs " + rows.GetArrayLength());
            s.Add(0.4);
            s.Step(dt, false, true);
            var off = j.GetProperty("off");
            t.Close(s.Level, off[0].GetDouble(), "shake: off level");
            t.Close(s.HOffset, off[1].GetDouble(), "shake: off h");
            t.Close(s.VOffset, off[2].GetDouble(), "shake: off v");
            s.Add(0.0001);
            s.Step(dt, true, true);
            var tiny = j.GetProperty("tiny");
            t.Close(s.Level, tiny[0].GetDouble(), "shake: tiny level");
            t.Close(s.HOffset, tiny[1].GetDouble(), "shake: tiny h");
        }

        private static void Row(TestContext t, CamShake s, JsonElement row, int i)
        {
            t.Near(s.T, row[0].GetDouble(), 1e-9, "shake " + i + ": time");
            t.Close(s.Level, row[1].GetDouble(), "shake " + i + ": level");
            t.Near(s.HOffset, row[2].GetDouble(), 2e-6, "shake " + i + ": h offset");
            t.Near(s.VOffset, row[3].GetDouble(), 2e-6, "shake " + i + ": v offset");
        }

        // ---- shared resources ----
        private static void Lib(TestContext t, JsonElement lib)
        {
            var mats = lib.GetProperty("mats");
            foreach (FxMat k in Enum.GetValues(typeof(FxMat)))
            {
                var j = mats.GetProperty(k.ToString().ToLowerInvariant());
                var m = FxLib.Material(k);
                string l = "material " + k;
                t.Check((I(j, "blend") == 1) == m.Additive, l + ": blend");
                t.Check((I(j, "shading") == 0) == m.Unshaded, l + ": unshaded");
                t.Check(I(j, "billboard") == m.Billboard, l + ": billboard");
                Col(t, m.Albedo, j.GetProperty("albedo"), l + " albedo");
                t.Check(I(j, "transparency") == 1 && I(j, "cull") == 2 && B(j, "vertex_color") && B(j, "tex"), l + ": alpha, double-sided, vertex colour, textured");
            }
            foreach (var pair in new[] { ("glow", FxLib.GlowSize), ("ring", FxLib.RingSize) })
            {
                var px = lib.GetProperty("pixels").GetProperty(pair.Item1);
                t.Check(I(px, "w") == pair.Item2, "texture " + pair.Item1 + ": size");
                foreach (var row in px.GetProperty("rows").EnumerateArray())
                {
                    int x = row[0].GetInt32(), y = row[1].GetInt32();
                    double a = pair.Item1 == "glow" ? FxLib.GlowAlpha(x, y) : FxLib.RingAlpha(x, y);
                    t.Near(Math.Floor(a * 255.0 + 1e-6) / 255.0, row[2].GetDouble(), 1e-6, "texture " + pair.Item1 + " pixel " + x + "," + y);
                }
            }
            t.Check(I(lib, "puff_size") == FxLib.PuffSize && I(lib, "scorch_size") == FxLib.ScorchSize, "texture sizes puff and scorch");
            var sd = lib.GetProperty("soft_dust");
            Ramp(t, SoftDust.Ramp, sd.GetProperty("ramp"), "soft dust ramp");
            t.Check(I(sd, "w") == SoftDust.Size && I(sd, "h") == SoftDust.Size, "soft dust: size");
            t.Close(SoftDust.FillFrom.X, sd.GetProperty("from")[0].GetDouble(), "soft dust: from x");
            t.Close(SoftDust.FillTo.X, sd.GetProperty("to")[0].GetDouble(), "soft dust: to x");
            t.Check(I(sd.GetProperty("mat"), "billboard") == SoftDust.Billboard, "soft dust: billboard");
            var layers = lib.GetProperty("layers");
            t.Check(layers[0].GetInt32() == FxLib.LayerWorld && layers[1].GetInt32() == FxLib.LayerVehicle && layers[2].GetInt32() == FxLib.LayerDebris, "fx layers");
        }
    }
}
