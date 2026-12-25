using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using System.Text.Json;
using Xunit;

namespace Kvartal.SoundDsp.Tests
{
    /// <summary>Compare heli_audio.gd, weather.gd, footsteps.gd, hit_cues.gd and the random number generator with Godot.</summary>
    public class WorldTests
    {
        [Fact]
        public void RngMatchesGodot()
        {
            JsonElement rng = Vectors.Doc.GetProperty("rng");
            var a = new GodotRandom(7UL);
            int i = 0;
            foreach (JsonElement e in rng.GetProperty("seed7_range").EnumerateArray())
                Vectors.Near(e.GetDouble(), a.RandfRange(-1.0f, 1.0f), "seed 7 randf_range #" + i++, 1e-12);
            var b = new GodotRandom(1724UL);
            i = 0;
            foreach (JsonElement e in rng.GetProperty("seed1724_randf").EnumerateArray())
                Vectors.Near(e.GetDouble(), b.Randf(), "seed 1724 randf #" + i++, 1e-12);
            var c = new GodotRandom(4242UL);
            i = 0;
            foreach (JsonElement e in rng.GetProperty("seed4242_randi").EnumerateArray())
                Assert.Equal(e.GetDouble(), (double)c.Randi());
            var g = new GodotRandom(99UL);
            i = 0;
            foreach (JsonElement e in rng.GetProperty("global_seed99_range").EnumerateArray())
                Vectors.Near(e.GetDouble(), g.RandfRangeGlobal(0.08, 0.3), "global randf_range #" + i++, 1e-12);
        }

        [Fact]
        public void HeliMatchesGodot()
        {
            foreach (JsonElement run in Vectors.Doc.GetProperty("heli").EnumerateArray())
            {
                var h = new HeliAudio { Kind = run.GetProperty("kind").GetString() };
                int n = 0;
                foreach (JsonElement s in run.GetProperty("steps").EnumerateArray())
                {
                    h.Rpm = s.GetProperty("rpm").GetDouble();
                    h.Damage = s.GetProperty("damage").GetDouble();
                    h.Process(s.GetProperty("dt").GetDouble());
                    string ctx = h.Kind + " step " + n++;
                    Vectors.Near(s.GetProperty("rotor_pitch").GetDouble(), h.RotorPitch, ctx + " rotor_pitch", 1e-6);
                    Vectors.Near(s.GetProperty("rotor_db").GetDouble(), h.RotorDb, ctx + " rotor_db", 1e-6);
                    Vectors.Near(s.GetProperty("turbine_pitch").GetDouble(), h.TurbinePitch, ctx + " turbine_pitch", 1e-6);
                    Vectors.Near(s.GetProperty("turbine_db").GetDouble(), h.TurbineDb, ctx + " turbine_db", 1e-6);
                }
            }
        }

        sealed class Node : ISurfaceNode
        {
            public string Name { get; set; }
            public string SurfaceMeta { get; set; }
            public bool IsVehicle => Groups.Contains("vehicle");
            public HashSet<string> Groups = new HashSet<string>();
            public ISurfaceNode Parent { get; set; }
            public bool IsInGroup(string group) { return Groups.Contains(group); }
        }

        [Fact]
        public void SurfaceOfMatchesGodot()
        {
            foreach (JsonElement p in Vectors.Doc.GetProperty("weather").GetProperty("surface_of").EnumerateArray())
            {
                string name = p[0].GetString();
                ISurfaceNode node;
                if (name == "meta:water")
                    node = new Node { Name = "x", SurfaceMeta = "water" };
                else if (name == "parent:Roof/child")
                    node = new Node { Name = "child", Parent = new Node { Name = "Roof" } };
                else
                    node = new Node { Name = name };
                Assert.Equal(p[1].GetString(), SurfaceTables.SurfaceOf(node));
            }
        }

        [Fact]
        public void SurfaceGroupAndConcrete()
        {
            var n = new Node { Name = "wall" };
            n.Groups.Add("surface_concrete");
            Assert.Equal("asphalt", SurfaceTables.SurfaceOf(n));
            n.Groups.Clear();
            n.Groups.Add("surface_grass");
            Assert.Equal("grass", SurfaceTables.SurfaceOf(n));
            Assert.Equal("asphalt", SurfaceTables.SurfaceOf(null));
        }

        [Fact]
        public void SurfaceTablesMatchGodot()
        {
            JsonElement w = Vectors.Doc.GetProperty("weather");
            foreach (JsonProperty p in w.GetProperty("surf_db").EnumerateObject())
                Vectors.Near(p.Value.GetDouble(), SurfaceTables.SurfDb[p.Name], "SURF_DB " + p.Name);
            foreach (JsonProperty p in w.GetProperty("surf_pitch").EnumerateObject())
                Vectors.Near(p.Value.GetDouble(), SurfaceTables.SurfPitch[p.Name], "SURF_PITCH " + p.Name);
        }

        [Fact]
        public void WeatherMatchesGodot()
        {
            JsonElement w = Vectors.Doc.GetProperty("weather");
            var mix = new WeatherMix();
            mix.SetRain(0.8);
            mix.SetWind(0.6);
            mix.SpotSurface = new[] { "asphalt", "metal", "water", "leaves" };
            var rng = new GodotRandom(1724UL);   // export_vectors.gd calls seed(1724). Nothing else has used the global RNG yet.
            int n = 0;
            foreach (JsonElement s in w.GetProperty("steps").EnumerateArray())
            {
                mix.Process(s.GetProperty("dt").GetDouble(), (float)s.GetProperty("listener_y").GetDouble(), s.GetProperty("covered").GetBoolean(), rng);
                string ctx = "weather step " + n++;
                Vectors.Near(s.GetProperty("rain_db").GetDouble(), mix.BedRainDb, ctx + " rain_db", 1e-5);
                Vectors.Near(s.GetProperty("rain_pitch").GetDouble(), mix.BedRainPitch, ctx + " rain_pitch", 1e-6);
                Assert.Equal(s.GetProperty("rain_bus").GetString(), mix.BedRainBus);
                JsonElement sdb = s.GetProperty("spots_db"), sp = s.GetProperty("spots_pitch");
                for (int i = 0; i < 4; i++)
                {
                    Vectors.Near(sdb[i].GetDouble(), mix.SpotDb[i], ctx + " spot_db " + i, 1e-5);
                    Vectors.Near(sp[i].GetDouble(), mix.SpotPitch[i], ctx + " spot_pitch " + i, 1e-6);
                }
                Vectors.Near(s.GetProperty("puddle_db").GetDouble(), mix.PuddleDb, ctx + " puddle_db", 1e-5);
                Vectors.Near(s.GetProperty("wind_db").GetDouble(), mix.BedWindDb, ctx + " wind_db", 1e-5);
                Vectors.Near(s.GetProperty("wind_pitch").GetDouble(), mix.BedWindPitch, ctx + " wind_pitch", 1e-6);
                Vectors.Near(s.GetProperty("gust").GetDouble(), mix.Gust, ctx + " gust", 1e-9);
            }
        }

        [Theory]
        [InlineData("wood", -21f, 0.95f)]
        [InlineData("glass", -18f, 1.15f)]
        [InlineData("gravel", -23f, 0.96f)]
        public void WeatherMatchesGodotOnExtendedSurfaces(string surface, float expectedDb, float expectedPitch)
        {
            var mix = new WeatherMix();
            mix.SetRain(1.0);
            mix.SpotSurface[0] = surface;
            mix.Process(0.25, 2f, false, new GodotRandom(1724UL));

            Assert.Equal(expectedDb, mix.SpotDb[0]);
            Assert.Equal(expectedPitch, mix.SpotPitch[0]);
        }

        [Fact]
        public void FootstepsMatchGodot()
        {
            JsonElement f = Vectors.Doc.GetProperty("footsteps");
            foreach (JsonProperty p in f.GetProperty("kind_of").EnumerateObject())
                Assert.Equal(p.Value.GetString(), FootstepsMix.KindOf(p.Name));
            foreach (JsonElement v in f.GetProperty("volume_db").EnumerateArray())
                Vectors.Near(v[3].GetDouble(), FootstepsMix.VolumeDb(v[0].GetBoolean(), v[1].GetDouble(), v[2].GetDouble()), "volume_db");
            var steps = new FootstepsMix();
            var rng = new GodotRandom((ulong)f.GetProperty("clips_seed").GetInt64());
            int n = 0;
            foreach (JsonElement c in f.GetProperty("clips").EnumerateArray())
                Assert.True(c[1].GetString() == steps.Clip(c[0].GetString(), rng), "footstep clip #" + n++);
        }

        [Fact]
        public void ExtendedSurfacesAndFootstepsMatchGodot()
        {
            Assert.Equal("wood", SurfaceTables.SurfaceOf(new Node { Name = "ParquetFloor" }));
            Assert.Equal("wood", SurfaceTables.SurfaceOf(new Node { Name = "доски_коридора" }));
            Assert.Equal("glass", SurfaceTables.SurfaceOf(new Node { Name = "broken_glass" }));
            Assert.Equal("glass", SurfaceTables.SurfaceOf(new Node { Name = "осколки_окна" }));
            Assert.Equal("gravel", SurfaceTables.SurfaceOf(new Node { Name = "gravel_path" }));
            Assert.Equal("gravel", SurfaceTables.SurfaceOf(new Node { Name = "земля_двора" }));

            var g = new Node { Name = "floor" };
            g.Groups.Add("surface_parquet");
            Assert.Equal("wood", SurfaceTables.SurfaceOf(g));
            g.Groups.Clear();
            g.Groups.Add("surface_dirt");
            Assert.Equal("gravel", SurfaceTables.SurfaceOf(g));
            g.Groups.Clear();
            g.Groups.Add("surface_glass");
            Assert.Equal("glass", SurfaceTables.SurfaceOf(g));

            Assert.Equal("wood", FootstepsMix.KindOf("wood"));
            Assert.Equal("wood", FootstepsMix.KindOf("parquet"));
            Assert.Equal("glass", FootstepsMix.KindOf("glass"));
            Assert.Equal("glass", FootstepsMix.KindOf("shards"));
            Assert.Equal("gravel", FootstepsMix.KindOf("gravel"));
            Assert.Equal("gravel", FootstepsMix.KindOf("dirt"));
            Assert.Equal("gravel", FootstepsMix.KindOf("soil"));

            var steps = new FootstepsMix();
            var rng = new GodotRandom(42UL);
            foreach (string kind in new[] { "wood", "glass", "gravel" })
            {
                string prev = null;
                var seen = new HashSet<string>();
                for (int i = 0; i < 12; i++)
                {
                    string clip = steps.Clip(kind, rng);
                    Assert.StartsWith("step_" + kind, clip);
                    Assert.NotEqual(prev, clip);
                    prev = clip;
                    seen.Add(clip);
                }
                Assert.True(seen.Count >= 3, kind + ": several variants must alternate");
            }
        }

        [Fact]
        public void HitCuesMatchGodot()
        {
            var built = HitCues.Build();
            foreach (JsonProperty p in Vectors.Doc.GetProperty("hit_cues").EnumerateObject())
            {
                byte[] expected = Convert.FromBase64String(p.Value.GetProperty("data_b64").GetString());
                WavData got = built[p.Name];
                Assert.Equal(p.Value.GetProperty("mix_rate").GetInt32(), got.MixRate);
                Assert.Equal(expected.Length, got.Data.Length);
                int off = 0, maxDiff = 0;
                for (int i = 0; i + 1 < expected.Length; i += 2)
                {
                    int e = (short)(expected[i] | (expected[i + 1] << 8));
                    int a = (short)(got.Data[i] | (got.Data[i + 1] << 8));
                    int d = Math.Abs(e - a);
                    if (d > 0)
                        off++;
                    if (d > maxDiff)
                        maxDiff = d;
                }
                Assert.True(maxDiff <= 1, p.Name + ": max difference " + maxDiff + " LSB, differing samples: " + off + " total");
            }
        }

        [Fact]
        public void HitCuesAreNotEmptyAndNotClipped()
        {
            foreach (var kv in HitCues.Build())
            {
                int peak = 0;
                for (int i = 0; i + 1 < kv.Value.Data.Length; i += 2)
                    peak = Math.Max(peak, Math.Abs((short)(kv.Value.Data[i] | (kv.Value.Data[i + 1] << 8))));
                Assert.InRange(peak, 3000, 30000);
            }
        }
    }
}
