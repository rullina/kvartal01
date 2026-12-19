using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.SoundDsp.Tests
{
    public sealed class ContractParityTests
    {
        sealed class TestSurfaceNode : ISurfaceNode
        {
            public string Name { get; set; }
            public string SurfaceMeta { get; set; }
            public bool IsVehicle { get; set; }
            public HashSet<string> Groups = new HashSet<string>();
            public ISurfaceNode Parent { get; set; }
            public bool IsInGroup(string group) => Groups.Contains(group);
        }

        [Fact]
        public void DuplicateVec3IsRemovedFromSoundDspAssembly()
        {
            var dspTypes = typeof(CarAudio).Assembly.GetTypes();
            Assert.DoesNotContain(dspTypes, t => t.Namespace == "Kvartal.SoundDsp" && t.Name == "Vec3");
            Assert.Equal(typeof(Vec3), typeof(EngineMix).GetField("Bonnet").FieldType);
            Assert.Equal(typeof(Vec3), typeof(WheelState).GetField("Hub").FieldType);
        }

        [Fact]
        public void SurfaceNodeInheritsContractsISurfaceAndWorksWithForImpact()
        {
            Assert.True(typeof(ISurface).IsAssignableFrom(typeof(ISurfaceNode)));

            ISurfaceNode carNode = new TestSurfaceNode { Name = "uaz_body", IsVehicle = true };
            Assert.Equal(SurfaceKinds.Metal, SurfaceKinds.ForImpact(carNode));
            Assert.Equal(SurfaceKinds.Metal, SurfaceTables.SurfaceOf(carNode));

            ISurfaceNode metaNode = new TestSurfaceNode { Name = "asphalt_road", SurfaceMeta = SurfaceKinds.Water };
            Assert.Equal(SurfaceKinds.Water, SurfaceKinds.ForImpact(metaNode));
            Assert.Equal(SurfaceKinds.Water, SurfaceTables.SurfaceOf(metaNode));
            Assert.Equal("Rain_Water", SurfaceTables.RainBus(SurfaceTables.SurfaceOf(metaNode)));
            Assert.Equal(SurfaceKinds.Water, FootstepsMix.KindOf(SurfaceTables.SurfaceOf(metaNode)));
        }

        [Fact]
        public void WeatherSurfacesAlignWithContractsSurfaceKinds()
        {
            string[] expected =
            {
                SurfaceKinds.Asphalt,
                SurfaceKinds.Metal,
                SurfaceKinds.Leaves,
                SurfaceKinds.Grass,
                SurfaceKinds.Water,
                SurfaceKinds.Roof,
            };
            foreach (string s in expected)
            {
                Assert.True(SurfaceTables.SurfDb.ContainsKey(s), "SurfDb missing " + s);
                Assert.True(SurfaceTables.SurfPitch.ContainsKey(s), "SurfPitch missing " + s);
                Assert.StartsWith("Rain_", SurfaceTables.RainBus(s));
            }
        }

        [Fact]
        public void FootstepsNeverRepeatConsecutiveClipPerSurfaceKind()
        {
            var mix = new FootstepsMix();
            var rng = new GodotRandom(42);
            foreach (string kind in new[] { SurfaceKinds.Grass, SurfaceKinds.Metal, SurfaceKinds.Water, "tile" })
            {
                string prev = null;
                for (int i = 0; i < 40; i++)
                {
                    string clip = mix.Clip(kind, rng);
                    Assert.NotEqual(prev, clip);
                    prev = clip;
                }
            }
        }

        [Fact]
        public void FootstepsVolumeDbMatchesGodotStanceFormula()
        {
            // footsteps.gd: -10 + (run ? 3 : 0) - 5*clamp(crouch,0,1) - 6*clamp(prone,0,1)
            Assert.Equal(-10.0, FootstepsMix.VolumeDb(false, 0.0, 0.0), 9);
            Assert.Equal(-7.0, FootstepsMix.VolumeDb(true, 0.0, 0.0), 9);
            Assert.Equal(-15.0, FootstepsMix.VolumeDb(false, 1.0, 0.0), 9);
            Assert.Equal(-16.0, FootstepsMix.VolumeDb(false, 0.0, 1.0), 9);
            Assert.Equal(-21.0, FootstepsMix.VolumeDb(false, 2.0, 2.0), 9);
            Assert.Equal(-10.0, FootstepsMix.VolumeDb(false, -1.0, -1.0), 9);
        }

        [Fact]
        public void HitCuesBuildProducesValidDeterministicPcm16()
        {
            var a = HitCues.Build();
            var b = HitCues.Build();
            string[] keys = { "hit_tick", "hit_head", "hit_kill", "hurt_player" };
            Assert.Equal(keys.Length, a.Count);
            foreach (string k in keys)
            {
                Assert.True(a.ContainsKey(k), "missing " + k);
                WavData wa = a[k], wb = b[k];
                Assert.Equal(HitCues.Rate, wa.MixRate);
                Assert.True(wa.Data != null && wa.Data.Length >= 128 && (wa.Data.Length % 2) == 0);
                Assert.Equal(wa.Data, wb.Data);
                int peak = 0;
                for (int i = 0; i < wa.Data.Length; i += 2)
                {
                    short sample = (short)(wa.Data[i] | (wa.Data[i + 1] << 8));
                    int mag = sample == short.MinValue ? 32768 : System.Math.Abs((int)sample);
                    if (mag > peak) peak = mag;
                }
                Assert.True(peak > 1000 && peak <= 30000, k + " peak out of expected range: " + peak);
            }
        }
    }
}
