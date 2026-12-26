using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.SoundDsp.Tests
{
    public sealed class FootstepSequenceTests
    {
        [Fact]
        public void InterleavedKindsKeepTheirClipFamiliesAndReplayWithoutRepeats()
        {
            var families = new (string Kind, string[] Clips)[]
            {
                (SurfaceKinds.Grass, new[] { "step_grass0", "step_grass1", "step_grass2", "step_grass3" }),
                (SurfaceKinds.Water, new[] { "step_water0", "step_water1", "step_water2" }),
                ("unknown", new[] { "boot0", "boot1" }),
            };
            var sequence = Enumerable.Range(0, 12).SelectMany(_ => families).ToArray();

            string[] SelectClips()
            {
                var mix = new FootstepsMix();
                var random = new GodotRandom(7UL);
                return sequence.Select(step => mix.Clip(step.Kind, random)).ToArray();
            }

            string[] clips = SelectClips();
            var previousByKind = new Dictionary<string, string>();
            for (int i = 0; i < sequence.Length; i++)
            {
                var (kind, allowedClips) = sequence[i];
                string clip = clips[i];
                Assert.Contains(clip, allowedClips);
                if (previousByKind.TryGetValue(kind, out string previous))
                    Assert.NotEqual(previous, clip);
                previousByKind[kind] = clip;
            }

            Assert.Equal(clips, SelectClips());
        }

        [Theory]
        [InlineData(-0.5, 0.25, -11.5)]
        [InlineData(1.5, 0.25, -16.5)]
        [InlineData(0.25, -0.5, -11.25)]
        [InlineData(0.25, 1.5, -17.25)]
        public void VolumeDbClampsEachStanceAndPreservesRunningOffset(double crouch, double prone,
            double expectedWalkingDb)
        {
            double walkingDb = FootstepsMix.VolumeDb(false, crouch, prone);
            double runningDb = FootstepsMix.VolumeDb(true, crouch, prone);

            Assert.Equal(expectedWalkingDb, walkingDb);
            Assert.Equal(3.0, runningDb - walkingDb);
        }
    }
}
