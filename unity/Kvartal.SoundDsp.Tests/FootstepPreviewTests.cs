using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kvartal.Sound.FootstepPreview;
using Kvartal.SoundDsp;
using Xunit;

namespace Kvartal.SoundDsp.Tests
{
    public sealed class FootstepPreviewTests
    {
        sealed class Surface : ISurfaceNode
        {
            public Surface(string name) => Name = name;
            public string Name { get; }
            public string SurfaceMeta => null;
            public bool IsVehicle => false;
            public ISurfaceNode Parent => null;
            public bool IsInGroup(string group) => false;
        }

        [Fact]
        public void AllSurfaceSelectionsResolveToTrackedNonemptyDistinctWavs()
        {
            var bank = FootstepPreviewSamples.ClipNames().ToHashSet();
            Assert.Equal(12, bank.Count);
            Assert.Equal(new[] { "grass", "metal", "gravel" }, FootstepPreviewSamples.Surfaces);
            var hashes = new HashSet<string>();
            foreach (string name in bank)
            {
                var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "footstep-preview", name + ".wav"));
                Assert.True(bytes.Length > 44);
                Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
                Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
                Assert.True(hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))));
            }
            var rng = new GodotRandom(7);
            var mix = new FootstepsMix();
            foreach (string name in FootstepPreviewSamples.Surfaces)
            {
                string kind = FootstepsMix.KindOf(SurfaceTables.SurfaceOf(new Surface(name)));
                Assert.Equal(name, kind);
                var heard = new HashSet<string>();
                for (int i = 0; i < 64; i++)
                {
                    string selected = mix.Clip(kind, rng);
                    Assert.Contains(selected, bank);
                    Assert.StartsWith("step_" + name, selected);
                    heard.Add(selected);
                }
                Assert.Equal(4, heard.Count);
            }
        }

        [Theory]
        [InlineData(false, 0, 0.31622777)]
        [InlineData(true, 0, 0.44668359)]
        [InlineData(false, 1, 0.17782794)]
        public void WalkingRunningAndCrouchUseTheExpectedGain(bool running, double crouch, double gain) =>
            Assert.Equal(gain, FootstepPreviewSamples.Gain((float)FootstepsMix.VolumeDb(running, crouch, 0)), 6);
    }
}
