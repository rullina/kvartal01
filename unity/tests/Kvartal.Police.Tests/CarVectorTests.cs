using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Vehicles.Police.Tests
{
    /// <summary>Compare the car with tests/vectors/police.json captured from Godot's actual vehicle.gd.</summary>
    public class CarVectorTests
    {
        // path_len, positions and heading follow the baked curve. The tests below check tolerances.
        const double Tol = 2e-5;

        sealed class Seq : IRandom
        {
            public double Value = 0.5;
            public double Next() => Value;
        }

        [Theory]
        [InlineData("uaz_path")]
        [InlineData("swat_short")]
        [InlineData("uaz_s_curve")]
        public void CurveMatchesGodotBaked(string id)
        {
            var v = Vectors.Car(id);
            var pts = v.GetProperty("points").EnumerateArray().Select(Vectors.V).ToList();
            var path = new BezierPath(pts);
            Assert.Equal(v.GetProperty("path_len").GetDouble(), path.Length, 4);
            foreach (var s in v.GetProperty("samples").EnumerateArray())
            {
                var want = Vectors.V(s[1]);
                var got = path.Sample(s[0].GetDouble());
                Assert.True(got.DistanceTo(want) < Tol, $"{id} d={s[0].GetDouble()}: {got} != {want}");
            }
        }

        [Theory]
        [InlineData("uaz_path")]
        [InlineData("swat_short")]
        [InlineData("uaz_s_curve")]
        public void DriveMatchesGodot(string id)
        {
            var v = Vectors.Car(id);
            string kind = v.GetProperty("kind").GetString();
            var car = new PoliceCar(kind, new Seq());
            Assert.Equal(v.GetProperty("wheel_r").GetDouble(), car.Spec.WheelRadius, 6);
            Assert.Equal(v.GetProperty("door_open").GetDouble(), car.Spec.DoorOpen, 6);
            int arrivedTick = -1, tick = 0;
            car.Arrived += () => arrivedTick = tick;
            var pts = v.GetProperty("points").EnumerateArray().Select(Vectors.V).ToList();
            double cruise = v.GetProperty("cruise").GetDouble();
            car.DrivePath(pts, cruise);
            Assert.Equal(v.GetProperty("path_len").GetDouble(), car.PathLength, 4);
            Assert.Equal(v.GetProperty("cruise_after").GetDouble(), car.Cruise, 6);
            int stride = v.GetProperty("stride").GetInt32();
            var rows = v.GetProperty("rows").EnumerateArray().ToList();
            int ri = 0, after = 0;
            double worst = 0;
            while (true)
            {
                car.Step(Vectors.Dt);
                tick++;
                if (tick % stride == 0)
                {
                    var r = rows[ri++];
                    double[] got =
                    {
                        car.Dist, car.Speed, car.Yaw, car.Position.X, car.Position.Y, car.Position.Z, car.Pitch, car.PitchV,
                        car.WheelSpin, car.DoorAngle, car.Moving ? 1 : 0, car.Stopped ? 1 : 0,
                    };
                    for (int k = 0; k < got.Length; k++)
                    {
                        double d = Math.Abs(got[k] - r[k].GetDouble());
                        worst = Math.Max(worst, d);
                        Assert.True(d <= Tol, $"{id} tick {tick} field {k}: {got[k]} != {r[k].GetDouble()}");
                    }
                }
                if (car.Stopped) after++;
                if (after > 120) break;
                Assert.True(tick < 4000);
            }
            Assert.Equal(v.GetProperty("ticks").GetInt32(), tick);
            Assert.Equal(v.GetProperty("arrived_tick").GetInt32(), arrivedTick);
            Assert.Equal(rows.Count, ri);
        }

        static BulletHitInfo Info(string source, int shape) => new BulletHitInfo { Source = source, ShapeIndex = shape, Damage = 10 };

        static int ShapeFor(PoliceCar car, string zone) => Array.IndexOf(car.Spec.ShapeZones, zone);

        [Theory]
        [InlineData("uaz_rifle")]
        [InlineData("uaz_mg")]
        [InlineData("swat_rifle")]
        public void HitsMatchGodot(string id)
        {
            var v = Vectors.CarHit(id);
            var car = new PoliceCar(v.GetProperty("kind").GetString(), new Seq());
            Assert.Equal(v.GetProperty("armored").GetBoolean(), car.Armored);
            int damaged = 0, exploded = 0;
            car.EngineDamaged += (c, h) => damaged++;
            car.Exploded += c => exploded++;
            foreach (var s in v.GetProperty("steps").EnumerateArray())
            {
                var info = Info(s.GetProperty("source").GetString(), ShapeFor(car, s.GetProperty("zone").GetString()));
                Assert.Equal(s.GetProperty("was_exploded").GetBoolean(), car.IsExploded);
                bool ret = car.BulletHit(info);
                Assert.Equal(s.GetProperty("returns").GetBoolean(), ret);
                if (s.GetProperty("was_exploded").GetBoolean())
                    Assert.Null(info.Zone);   // an exploded vehicle records no zone
                else
                    Assert.Equal(s.GetProperty("zone_out").GetString(), info.Zone);
                Assert.Equal(s.GetProperty("is_target").GetBoolean(), info.IsTarget);
                Assert.Equal(s.GetProperty("engine_hits").GetDouble(), car.EngineHits, 6);
                Assert.Equal(s.GetProperty("exploded").GetBoolean(), car.IsExploded);
                Assert.Equal(s.GetProperty("engine_damaged").GetInt32(), damaged);
                Assert.Equal(s.GetProperty("exploded_signals").GetInt32(), exploded);
            }
            if (v.TryGetProperty("wreck_hops", out var hops))
            {
                int i = 0;
                var want = hops.EnumerateArray().ToList();
                for (int t = 1; t <= 90; t++)
                {
                    car.Step(Vectors.Dt);
                    if (t % 5 == 0) Assert.Equal(want[i++].GetDouble(), car.SwayY, 4);
                }
                Assert.Equal(want.Count, i);
            }
        }

        [Fact]
        public void ArmoredNeedsForceToExplode()
        {
            var v = Vectors.CarHit("swat_force");
            var car = new PoliceCar("swat", new Seq());
            car.Explode();
            Assert.Equal(v.GetProperty("ignored_without_force").GetBoolean(), !car.IsExploded);
            car.Explode(true);
            Assert.Equal(v.GetProperty("exploded_after_force").GetBoolean(), car.IsExploded);
        }

        [Fact]
        public void WreckTiltComesFromRandomRange()
        {
            var car = new PoliceCar("uaz", new Seq { Value = 0.0 });
            car.Explode();
            Assert.Equal(-0.11, car.WreckPitch, 9);
            Assert.Equal(-0.12, car.WreckRoll, 9);
            var car2 = new PoliceCar("uaz", new Seq { Value = 1.0 });
            car2.Explode();
            Assert.Equal(0.11, car2.WreckPitch, 9);
            Assert.Equal(0.12, car2.WreckRoll, 9);
        }

        [Fact]
        public void NpcBulletsDoNotHarmEngine()
        {
            var car = new PoliceCar("uaz", new Seq());
            Assert.False(car.BulletHit(Info("police", 0)));
            Assert.Equal(0.0, car.EngineHits);
        }
    }
}
