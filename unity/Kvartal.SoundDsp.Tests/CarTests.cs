using Kvartal.Contracts;
using System.Collections.Generic;
using System.Text.Json;
using Xunit;

namespace Kvartal.SoundDsp.Tests
{
    /// <summary>Compare with Godot's engine.gd, brakes.gd, road.gd, mechanics.gd, contact.gd and audio.gd (route, arrival, drive).</summary>
    public class CarTests
    {
        [Fact]
        public void EngineMatchesGodot()
        {
            foreach (JsonElement run in Vectors.Doc.GetProperty("engine").EnumerateArray())
            {
                string kind = run.GetProperty("kind").GetString();
                var e = new EngineMix();
                var rec = new Vectors.Rec();
                int n = 0;
                foreach (JsonElement s in run.GetProperty("steps").EnumerateArray())
                {
                    e.Mix(rec, kind, s.GetProperty("dt").GetDouble(), s.GetProperty("target").GetDouble(), s.GetProperty("gas").GetDouble(),
                        s.GetProperty("shift").GetDouble(), s.GetProperty("gain").GetDouble());
                    string ctx = kind + " step " + n++;
                    Vectors.Near(s.GetProperty("rpm").GetDouble(), e.Rpm, ctx + " rpm");
                    Vectors.Near(s.GetProperty("load").GetDouble(), e.LoadFactor, ctx + " load");
                    Vectors.Near(s.GetProperty("cut_time").GetDouble(), e.CutTime, ctx + " cut_time");
                    rec.CompareWith(s.GetProperty("calls"), ctx);
                }
            }
        }

        [Fact]
        public void BrakesMatchGodot()
        {
            var b = new BrakeMix();
            var rec = new Vectors.Rec();
            int n = 0;
            foreach (JsonElement s in Vectors.Doc.GetProperty("brakes").EnumerateArray())
            {
                b.Mix(rec, s.GetProperty("dt").GetDouble(), s.GetProperty("speed").GetDouble(), s.GetProperty("pressure").GetDouble(),
                    s.GetProperty("side").GetDouble(), s.GetProperty("lock").GetDouble());
                string ctx = "brake step " + n++;
                Vectors.Near(s.GetProperty("pads").GetDouble(), b.Pads, ctx + " pads");
                Vectors.Near(s.GetProperty("corner").GetDouble(), b.Corner, ctx + " corner");
                Vectors.Near(s.GetProperty("skid").GetDouble(), b.Skid, ctx + " skid");
                rec.CompareWith(s.GetProperty("calls"), ctx);
            }
        }

        [Fact]
        public void RoadMatchesGodot()
        {
            var r = new RoadMix();
            var rec = new Vectors.Rec();
            int n = 0;
            foreach (JsonElement s in Vectors.Doc.GetProperty("road").EnumerateArray())
            {
                var w = s.GetProperty("weights");
                r.Mix(rec, s.GetProperty("dt").GetDouble(), s.GetProperty("speed").GetDouble(),
                    new Vec4((float)w[0].GetDouble(), (float)w[1].GetDouble(), (float)w[2].GetDouble(), (float)w[3].GetDouble()));
                string ctx = "road step " + n++;
                var g = s.GetProperty("gain");
                for (int i = 0; i < 4; i++)
                    Vectors.Near(g[i].GetDouble(), r.Gain[i], ctx + " gain " + i);
                rec.CompareWith(s.GetProperty("calls"), ctx);
            }
        }

        [Fact]
        public void RouteMatchesGodot()
        {
            foreach (JsonElement run in Vectors.Doc.GetProperty("route").EnumerateArray())
            {
                var car = new CarAudio();
                car.Start(run.GetProperty("kind").GetString());
                var rec = new Vectors.Rec();
                int n = 0;
                foreach (JsonElement s in run.GetProperty("steps").EnumerateArray())
                {
                    car.Route(rec, s.GetProperty("speed").GetDouble(), s.GetProperty("dt").GetDouble(), s.GetProperty("level").GetDouble(), s.GetProperty("gain").GetDouble());
                    rec.CompareWith(s.GetProperty("calls"), car.Kind + " route step " + n++);
                }
            }
        }

        [Fact]
        public void ArrivalMatchesGodot()
        {
            var car = new CarAudio();
            car.Start("niva");
            var rec = new Vectors.Rec();
            int n = 0;
            foreach (JsonElement s in Vectors.Doc.GetProperty("arrival").EnumerateArray())
            {
                car.Arrival(rec, s.GetProperty("u").GetDouble(), s.GetProperty("dt").GetDouble(), s.GetProperty("pressure").GetDouble());
                rec.CompareWith(s.GetProperty("calls"), "arrival step " + n++);
            }
        }

        [Fact]
        public void ImpactDbMatchesGodot()
        {
            foreach (JsonElement p in Vectors.Doc.GetProperty("contact").GetProperty("impact_db").EnumerateArray())
                Vectors.Near(p[1].GetDouble(), ContactMix.ImpactDb(p[0].GetDouble()), "impact_db(" + p[0].GetDouble() + ")");
        }

        [Fact]
        public void ContactHitsMatchGodot()
        {
            var c = new ContactMix();
            var rec = new Vectors.Rec();
            int n = 0;
            foreach (JsonElement h in Vectors.Doc.GetProperty("contact").GetProperty("hits").EnumerateArray())
            {
                c.Hit(rec, V3(h.GetProperty("at")), V3(h.GetProperty("normal")), h.GetProperty("dv").GetDouble(),
                    h.GetProperty("slide").GetDouble(), h.GetProperty("inside").GetBoolean());
                string ctx = "impact " + n++;
                Vectors.Near(h.GetProperty("hold").GetDouble(), c.Hold, ctx + " hold");
                Vectors.Near(h.GetProperty("speed").GetDouble(), c.Speed, ctx + " speed");
                Assert.Equal(h.GetProperty("broken").GetInt32(), c.Broken);
                Assert.Equal(h.GetProperty("variant").GetInt32(), c.Variant);
                rec.CompareWith(h.GetProperty("calls"), ctx);
            }
        }

        [Fact]
        public void ContactScrapeMatchesGodot()
        {
            var c = new ContactMix();
            var rec = new Vectors.Rec();
            c.Hit(rec, new Vec3(0.7f, 0.8f, 0f), new Vec3(1f, 0f, 0f), 0.5, 8.0, false);
            rec.Calls.Clear();
            int n = 0;
            foreach (JsonElement s in Vectors.Doc.GetProperty("contact").GetProperty("update").EnumerateArray())
            {
                c.Update(rec, s.GetProperty("dt").GetDouble());
                string ctx = "scrape step " + n++;
                Vectors.Near(s.GetProperty("gain").GetDouble(), c.Gain, ctx + " gain");
                Vectors.Near(s.GetProperty("hold").GetDouble(), c.Hold, ctx + " hold");
                rec.CompareWith(s.GetProperty("calls"), ctx);
            }
        }

        [Fact]
        public void MechanicsMatchGodot()
        {
            JsonElement all = Vectors.Doc.GetProperty("mechanics");
            var m = new MechanicsMix();
            var rec = new Vectors.Rec();
            int n = 0;
            foreach (JsonElement s in all[0].EnumerateArray())
            {
                double gain = m.Drive(rec, s.GetProperty("gear").GetInt32(), s.GetProperty("dt").GetDouble());
                string ctx = "gear step " + n++;
                Vectors.Near(s.GetProperty("gain").GetDouble(), gain, ctx + " gain");
                Assert.Equal(s.GetProperty("state_gear").GetInt32(), m.Gear);
                rec.CompareWith(s.GetProperty("calls"), ctx);
            }
            m.Crank = 1.68;
            foreach (JsonElement s in all[1].EnumerateArray())
            {
                double gain = m.Drive(rec, 1, s.GetProperty("dt").GetDouble());
                Vectors.Near(s.GetProperty("gain").GetDouble(), gain, "starter gain");
                Vectors.Near(s.GetProperty("crank").GetDouble(), m.Crank, "starter crank");
            }
        }

        sealed class FakeCar : ICarTelemetry
        {
            public int Gear { get; set; }
            public double Rpm { get; set; }
            public double Gas { get; set; }
            public double Shift { get; set; }
            public bool Hand { get; set; }
            public double Brake { get; set; }
            public bool Contacts { get; set; } = true;
            public double Mass { get; set; }
            public double GroundSpeed { get; set; }
            public List<WheelState> WheelList = new List<WheelState>();
            public IReadOnlyList<WheelState> Wheels { get { return WheelList; } }
        }

        [Fact]
        public void DriveMatchesGodot()
        {
            var audio = new CarAudio();
            audio.Start("niva");
            var rec = new Vectors.Rec();
            var car = new FakeCar();
            int n = 0;
            foreach (JsonElement s in Vectors.Doc.GetProperty("drive").EnumerateArray())
            {
                car.Gear = s.GetProperty("gear").GetInt32();
                car.Rpm = s.GetProperty("rpm").GetDouble();
                car.Gas = s.GetProperty("gas").GetDouble();
                car.Shift = s.GetProperty("shift").GetDouble();
                car.Hand = s.GetProperty("hand").GetBoolean();
                car.Brake = s.GetProperty("brake").GetDouble();
                car.Mass = s.GetProperty("mass").GetDouble();
                car.GroundSpeed = s.GetProperty("speed").GetDouble();
                car.WheelList.Clear();
                foreach (JsonElement w in s.GetProperty("wheels").EnumerateArray())
                    car.WheelList.Add(new WheelState
                    {
                        Touching = w[0].GetBoolean(), Surface = w[1].GetInt32(), LoadN = w[2].GetDouble(), SlipAngle = w[3].GetDouble(),
                        Slip = w[4].GetDouble(), SlipRatio = w[5].GetDouble(),
                        Hub = new Vec3((float)w[6].GetDouble(), (float)w[7].GetDouble(), (float)w[8].GetDouble()), Travel = w[9].GetDouble(),
                    });
                audio.Drive(rec, car, s.GetProperty("inside").GetBoolean(), s.GetProperty("dt").GetDouble());
                string ctx = "drive step " + n++;
                Vectors.Near(s.GetProperty("cabin").GetDouble(), audio.Cabin, ctx + " cabin");
                rec.CompareWith(s.GetProperty("calls"), ctx);
            }
        }

        static Vec3 V3(JsonElement a) { return new Vec3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble()); }

        [Fact]
        public void CabinMixFormulas()
        {
            // Derived by hand because Godot evaluates _cabin_mix on AudioServer buses. These values were not exported from Godot.
            var inside = new CabinMix(1.0);
            Vectors.Near(1800.0, inside.CarsCutoffHz, "cutoff Cars");
            Vectors.Near(-5.5, inside.CarsVolumeDb, "volume Cars");
            Vectors.Near(5600.0, inside.ImpactsCutoffHz, "cutoff CarImpacts");
            Vectors.Near(-2.0, inside.ImpactsVolumeDb, "volume CarImpacts");
            Assert.True(inside.Enabled);
            var outside = new CabinMix(0.0);
            Vectors.Near(20000.0, outside.CarsCutoffHz, "outside cutoff");
            Assert.False(outside.Enabled);
        }

        [Fact]
        public void LayerPitchIsClamped()
        {
            Assert.Equal(0.62, CarAudio.ClampLayerPitch(0.1));
            Assert.Equal(1.65, CarAudio.ClampLayerPitch(9.0));
            Assert.Equal(1.0, CarAudio.ClampLayerPitch(1.0));
        }
    }
}
