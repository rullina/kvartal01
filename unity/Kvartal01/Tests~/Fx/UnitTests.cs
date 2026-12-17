using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Fx.Tests
{
    public static class UnitTests
    {
        public static void Run(TestContext t)
        {
            Random(t);
            Curves(t);
            Bursts(t);
            ExplosionPlan(t);
            Playback(t);
            Burner(t);
            Debris(t);
            Shake(t);
            Lib(t);
        }

        private static void Random(TestContext t)
        {
            var a = new SeededRandom(7);
            var b = new SeededRandom(7);
            bool same = true, inRange = true;
            for (int i = 0; i < 1000; i++)
            {
                double x = a.Next();
                if (x != b.Next()) same = false;
                if (x < 0 || x >= 1) inRange = false;
            }
            t.Check(same, "random: same seed repeats");
            t.Check(inRange, "random: values in [0,1)");
            t.Check(Math.Abs(new SeededRandom(1).Range(5, 6) - 5.5) <= 0.5, "random: Range inside bounds");
        }

        private static void Curves(TestContext t)
        {
            var c = new FxCurve((0.0, 0.5), (0.3, 1.0), (1.0, 0.2));
            t.Near(c.Sample(0.0), 0.5, 1e-12, "curve: first point");
            t.Near(c.Sample(0.3), 1.0, 1e-12, "curve: middle point");
            t.Near(c.Sample(1.0), 0.2, 1e-12, "curve: last point");
            t.Near(c.Sample(0.15), 0.75, 1e-12, "curve: smoothstep midpoint");
            t.Near(c.Sample(-1), 0.5, 1e-12, "curve: left of range");
            t.Near(c.Sample(2), 0.2, 1e-12, "curve: right of range");
            t.Near(c.SampleBaked(0.0), 0.5, 1e-12, "curve: baked first");
            t.Near(c.SampleBaked(1.0), 0.2, 1e-12, "curve: baked last");
            var ramp = ColorRamp.Of((0f, new Rgba(0, 0, 0, 0)), (1f, new Rgba(1, 1, 1, 1)));
            t.Near(ramp.Sample(0.25).R, 0.25, 1e-6, "ramp: linear");
            t.Near(ramp.Sample(-3).A, 0.0, 1e-9, "ramp: clamps left");
            t.Near(ramp.Sample(9).A, 1.0, 1e-9, "ramp: clamps right");
        }

        private static void Bursts(TestContext t)
        {
            var d = new BurstSpec();
            t.Check(d.Amount == 10 && d.Shape == EmissionShape.Point && d.StartsEmitting, "burst: defaults");
            t.Near(d.FreeAfter, 1.0 * 1.4 + 0.5, 1e-12, "burst: free time");
            t.Check(new BurstSpec { AmountF = 0.4 }.Amount == 1, "burst: at least one particle");
            t.Check(new BurstSpec { AmountF = 45.9 }.Amount == 45, "burst: amount truncates");
            var ring = new BurstSpec { Ring = 2.0, Box = 1.0 };
            t.Check(ring.Shape == EmissionShape.Ring, "burst: ring wins over box");
            t.Near(ring.RingInner, 1.2, 1e-12, "burst: ring inner is 60%");
            var delayed = new BurstSpec { Delay = 0.1, Life = 8, Rand = 0.4 };
            t.Check(!delayed.StartsEmitting, "burst: delay holds emission");
            t.Near(delayed.FreeAfter, 0.1 + 8 * 1.4 + 0.5, 1e-12, "burst: free time with delay");
            var grow = new BurstSpec { GrowA = 1.0, GrowB = 5.0, Size = 2.0 };
            t.Near(grow.QuadSize, 10.0, 1e-12, "burst: quad scaled to max growth");
            t.Near(grow.ScaleCurve.Sample(1.0), 1.0, 1e-12, "burst: scale ends at 1");
            t.Near(grow.ScaleCurve.Sample(0.0), 0.2, 1e-12, "burst: scale starts at a/top");
        }

        private static void ExplosionPlan(TestContext t)
        {
            var counts = new Dictionary<double, int> { { 0.5, 18 }, { 1.0, 22 }, { 1.35, 25 }, { 2.6, 35 } };
            foreach (var kv in counts)
            {
                var s = ExplosionSpec.Build(kv.Key);
                t.Check(s.DebrisCount == kv.Value, "explosion: debris count at power " + kv.Key + " (" + s.DebrisCount + ")");
                t.Check(s.Bursts.Count == 5 && s.Layers.Count == 6, "explosion: 5 bursts, 6 layers");
                t.Near(s.BlastRadius, 14.5 * kv.Key + 2.0, 1e-12, "explosion: blast radius");
                t.Near(s.LampRadius, 21.5 * kv.Key, 1e-12, "explosion: lamp radius");
            }
            var spec = ExplosionSpec.Build(1.0);
            var plan = spec.PlanDebris(new SeededRandom(3));
            var again = spec.PlanDebris(new SeededRandom(3));
            bool equal = plan.Count == again.Count;
            for (int i = 0; equal && i < plan.Count; i++) equal = plan[i].Velocity == again[i].Velocity && plan[i].Life == again[i].Life;
            t.Check(equal, "explosion: debris plan repeats for one seed");
            for (int i = 0; i < plan.Count; i++)
            {
                var d = plan[i];
                string err = DebrisBounds.Check(i, d.Size, d.Offset, d.Velocity, d.AngularVelocity, d.Life, d.Burn, d.Ember);
                t.Check(err == null, "explosion: debris " + i + " bounds " + err);
            }
            t.Check(ExplosionSpec.ScorchYaw(new SeededRandom(1)) < 2 * Math.PI, "explosion: scorch yaw below TAU");
            t.Near(FxLib.ExplosionShake(1.0, 30.0), 0.5, 1e-12, "shake: power 1 at 30 m");
            t.Near(FxLib.ExplosionShake(2.6, 0.0), 1.0, 1e-12, "shake: clamped to 1");
            t.Near(FxLib.ExplosionShake(-1.0, 0.0), 0.0, 1e-12, "shake: clamped to 0");
        }

        private static void Playback(TestContext t)
        {
            var p = new ExplosionPlayback(ExplosionSpec.Build(1.0));
            t.Check(!p.Finished && p.FlashVisible && p.Layers[0].Visible, "playback: starts visible");
            p.Step(0.0166667);
            t.Check(p.FlashEnergy > 20 && p.FlashEnergy < 30, "playback: flash starts near 30");
            for (int i = 0; i < 200; i++) p.Step(1.0 / 60.0);       // 3,3 с
            t.Check(!p.FlashVisible && !p.CoreVisible, "playback: lights off after 3 s");
            t.Check(!p.Layers[0].Visible && !p.Layers[5].Visible, "playback: layers off after their life");
            t.Check(!p.Finished, "playback: alive at 3,3 s");
            for (int i = 0; i < 560; i++) p.Step(1.0 / 60.0);       // ~12,6 с
            t.Check(p.Finished, "playback: freed after 12 s");
            var q = new ExplosionPlayback(ExplosionSpec.Build(2.0));
            q.Step(0.05);
            double ratio = q.FlashEnergy / new ExplosionPlayback(ExplosionSpec.Build(1.0)).also(x => x.Step(0.05)).FlashEnergy;
            t.Near(ratio, 2.0, 1e-9, "playback: flash scales with power");
        }

        private static void Burner(TestContext t)
        {
            var m = new BurnerModel(new BurnerSettings { Smoke = 0.5, Fire = 0.0 });
            t.Check(m.SmokeEmitting && !m.FireEmitting, "burner: smoke on, fire off");
            t.Check(!m.LightVisible, "burner: no light unless asked");
            m.SetLevels(0.01, 0.01);
            t.Check(!m.SmokeEmitting && !m.FireEmitting, "burner: levels under 0.02 switch off");
            var f = new BurnerModel(new BurnerSettings { Smoke = 1, Fire = 1, WithLight = true, Duration = 20, FadeS = 12 });
            t.Check(f.LightVisible && f.Fade() == 1.0, "burner: starts at full fade");
            for (int i = 0; i < 60 * 9; i++) f.Step(1.0 / 60.0);
            t.Check(f.Fade() < 1.0 && f.Fade() > 0.0, "burner: fades in the last fade_s");
            for (int i = 0; i < 60 * 18; i++) f.Step(1.0 / 60.0);
            t.Check(f.Freed, "burner: freed 6 s after duration");
            t.Check(!f.SmokeEmitting && !f.FireEmitting, "burner: out after fade");
            var smoke = new BurnerModel(new BurnerSettings { Size = 2.0, SpreadRadius = 0.5 }).BuildSmoke();
            t.Near(smoke.QuadSize, 6.4, 1e-12, "burner: smoke quad 3.2 per size");
            t.Near(smoke.SphereRadius, 0.5, 1e-12, "burner: smoke radius from spread");
            var dark = new BurnerModel(new BurnerSettings { Smoke = 1, Dark = 1 });
            t.Near(dark.SmokeRamp.Colors[1].R, 0.11, 1e-6, "burner: dark smoke colour");
            var light = new BurnerModel(new BurnerSettings { Size = 3 }).BuildLight();
            t.Near(light.Range, 48.0, 1e-12, "burner: light range 16 per size");
        }

        private static void Debris(TestContext t)
        {
            t.Near(DebrisModel.Mass(new Vector3(0.3f, 0.1f, 0.4f)), 3.6, 1e-5, "debris: mass by volume");
            t.Near(DebrisModel.Mass(new Vector3(0.01f, 0.01f, 0.01f)), 2.0, 1e-12, "debris: mass floor 2");
            t.Near(DebrisModel.Mass(new Vector3(5, 5, 5)), 60.0, 1e-12, "debris: mass cap 60");
            t.Check(DebrisModel.ShapeSize(new Vector3(0.02f, 1, 0.5f)).X == 0.06f, "debris: box not thinner than 6 cm");
            t.Check(DebrisModel.CollisionMask == 5 && DebrisModel.CollisionLayer == 16, "debris: layers");
            var d = new DebrisState(life: 5, burn: 1);
            t.Check(d.HasFire && d.FireEmitting, "debris: burning at start");
            for (int i = 0; i < 70; i++) d.Step(1.0 / 60.0);
            t.Check(!d.HasFire && d.FireFreeAt > d.T, "debris: fire out, tail freed later");
            for (int i = 0; i < 60 * 5; i++) d.Step(1.0 / 60.0);
            t.Check(d.Scale < 1.0, "debris: shrinking after life");
            for (int i = 0; i < 60 * 2; i++) d.Step(1.0 / 60.0);
            t.Check(d.Freed && d.Scale == DebrisModel.MinScale, "debris: freed at minimum scale");
            t.Check(!new DebrisState(5, 0).HasFire, "debris: no fire when burn is 0");
        }

        private static void Shake(TestContext t)
        {
            var s = new CamShake();
            s.Add(0.9); s.Add(0.9);
            t.Near(s.Level, 1.2, 1e-12, "shake: level capped at 1.2");
            t.Check(!s.Step(0.016, true, false) && s.Level == 1.2, "shake: no camera keeps level");
            double before = s.Level;
            s.Step(1.0 / 60.0, true, true);
            t.Check(s.Level < before && s.Level > before * 0.9, "shake: decays");
            s.Step(1.0 / 60.0, false, true);
            t.Check(s.Level == 0 && s.HOffset == 0 && s.VOffset == 0, "shake: disabled clears");
            s.Add(0.001);
            s.Step(1.0 / 60.0, true, true);
            t.Check(s.Level == 0 && s.HOffset == 0, "shake: under cutoff clears");
        }

        private static void Lib(TestContext t)
        {
            t.Near(FxLib.GlowAlpha(0, 0), 0.0, 1e-12, "lib: glow corner is clear");
            t.Check(FxLib.GlowAlpha(32, 32) > 0.9, "lib: glow centre is bright");
            t.Near(FxLib.RingAlpha(0, 0), 0.0, 1e-12, "lib: ring corner is clear");
            t.Check(FxLib.RingAlpha(64 + 52, 64) > 0.5, "lib: ring peaks near 0.82 radius");
            t.Check(FxLib.PuffPixel(48, 48, 0).a > FxLib.PuffPixel(0, 0, 0).a, "lib: puff is denser in the centre");
            t.Check(FxLib.ScorchPixel(64, 64, 0).a > FxLib.ScorchPixel(0, 0, 0).a, "lib: scorch is darker in the centre");
            t.Check(FxLib.Material(FxMat.Spark).Additive && !FxLib.Material(FxMat.Smoke).Additive, "lib: additive materials");
        }

        private static T also<T>(this T x, Action<T> f) { f(x); return x; }
    }

    /// <summary>Границы случайных величин обломка взрыва: одни и те же для Godot-трассы и для C#.</summary>
    public static class DebrisBounds
    {
        public static string Check(int index, Vector3 size, Vector3 off, Vector3 vel, Vector3 ang, double life, double burn, bool ember)
        {
            if (size.X < 0.12f - 1e-5 || size.X > 0.44f + 1e-5) return "size.x";
            if (size.Y < 0.05f - 1e-5 || size.Y > 0.19f + 1e-5) return "size.y";
            if (size.Z < 0.14f - 1e-5 || size.Z > 0.52f + 1e-5) return "size.z";
            if (Math.Abs(off.X) > 0.9001 || Math.Abs(off.Z) > 0.9001 || off.Y < 0.2 - 1e-5 || off.Y > 1.2 + 1e-5) return "offset";
            var dir = Vector3.Normalize(off);
            double xz = Math.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
            double vxz = Math.Sqrt(vel.X * vel.X + vel.Z * vel.Z);
            double speed = xz > 1e-9 ? vxz / xz : 0.0;
            if (speed < 7.0 - 1e-3 || speed > 20.0 + 1e-3) return "speed " + speed;
            double up = vel.Y - dir.Y * speed;
            if (up < 6.0 - 1e-3 || up > 17.0 + 1e-3) return "lift " + up;
            if (Math.Abs(ang.X) > 16.0001 || Math.Abs(ang.Y) > 16.0001 || Math.Abs(ang.Z) > 16.0001) return "spin";
            if (life < 4.5 - 1e-6 || life > 8.0 + 1e-6) return "life";
            if (Math.Abs(burn - (index % 5 == 0 ? 1.6 : 0.0)) > 1e-9) return "burn";
            if (ember != (index % 4 == 0)) return "ember";
            return null;
        }
    }
}
