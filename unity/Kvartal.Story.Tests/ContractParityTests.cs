using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Story;
using Kvartal.Story.Yarik;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Kvartal.Story.Tests
{
    public sealed class ContractParityTests
    {
        sealed class TestPivot : ILidPivot
        {
            public float RotationZ { get; set; }
        }

        [Fact]
        public void DuplicateContractTypesAreRemovedFromStoryAssembly()
        {
            var storyTypes = typeof(Timeline).Assembly.GetTypes();
            Assert.DoesNotContain(storyTypes, t => t.Namespace == "Kvartal.Story" && t.Name == "Vec3");
            Assert.DoesNotContain(storyTypes, t => t.Namespace == "Kvartal.Story" && t.Name == "ISfx");
            Assert.DoesNotContain(storyTypes, t => t.Namespace == "Kvartal.Story" && t.Name == "ISoundHandle");
            Assert.DoesNotContain(storyTypes, t => t.Namespace == "Kvartal.Story.Yarik" && t.Name == "BulletHit");
        }

        [Fact]
        public void TimelinePublishesTimelineFinishedToGameEventsOnEndAndSkipButNotCancel()
        {
            GameEvents.Reset();
            var received = new List<TimelineFinished>();
            using var sub = GameEvents.Subscribe<TimelineFinished>(e => received.Add(e));

            // 1. Natural completion
            var r1 = new Rig();
            r1.Film.Play("intro_test", 0.5f, onEnd: () => { });
            r1.Frames(40);
            Assert.Single(received);
            Assert.Equal("intro_test", received[0].Id);
            Assert.False(received[0].Skipped);

            // 2. Hold Space to skip. The original note said 0.8 s. SkipHold.HoldSeconds is 0.85 s.
            var r2 = new Rig();
            r2.Film.Play("skip_test", 5.0f, onEnd: () => { });
            r2.Key(StoryKey.Space, pressed: true);
            r2.Frames(60);
            Assert.Equal(2, received.Count);
            Assert.Equal("skip_test", received[1].Id);
            Assert.True(received[1].Skipped);

            // 3. Cancel() does not publish TimelineFinished.
            var r3 = new Rig();
            r3.Film.Play("cancel_test", 5.0f, onEnd: () => { });
            r3.Film.Cancel();
            Assert.Equal(2, received.Count);

            GameEvents.Reset();
        }

        [Fact]
        public void SpeechServicePublishesSpokenToGameEventsWithoutSyntheticVoice()
        {
            GameEvents.Reset();
            var received = new List<Spoken>();
            using var sub = GameEvents.Subscribe<Spoken>(e => received.Add(e));

            var voice = new FakeVoice(); // empty means no recordings
            var speech = new SpeechService(voice);
            float len = speech.Say("missing_clip", "Держись за мной!", 0f);

            Assert.Empty(voice.Played);
            Assert.Single(received);
            Assert.Equal("Ярик", received[0].Speaker);
            Assert.Equal("Держись за мной!", received[0].Text);
            Assert.Equal(len, received[0].Seconds, 4);

            GameEvents.Reset();
        }

        [Fact]
        public void TimelineSoundRoutes2DAnd3DThroughISfxService()
        {
            var r = new Rig();
            var pos3d = new Vec3(1.5f, 2.0f, -3.5f);
            r.Film.Sound(0.05f, "door", -6f);
            r.Film.Sound(0.10f, "metal", -8f, pos3d);
            r.Film.Play("sfx_route", 1.0f, onEnd: () => { });
            r.Frames(10);

            Assert.Equal(2, r.Sfx.Calls.Count);
            Assert.Equal(("door", -6f, (Vec3?)null), r.Sfx.Calls[0]);
            Assert.Equal(("metal", -8f, (Vec3?)pos3d), r.Sfx.Calls[1]);

            // Cancellation stops active ISoundHandle instances.
            r.Film.Cancel();
            Assert.All(r.Sfx.Played, s => Assert.True(s.Stopped));
        }

        [Fact]
        public void LidShieldImplementsIBulletTargetAndISurfaceWithGodotParity()
        {
            var pivot = new TestPivot { RotationZ = 0.2f };
            var sfx = new FakeSfx();
            var fallback = new Vec3(-18.4f, 9.1f, -1.65f);
            var shield = new LidShield(pivot, sfx, fallback);

            // Kvartal.Contracts interfaces
            IBulletTarget target = shield;
            ISurface surface = shield;
            Assert.Equal(SurfaceKinds.Metal, SurfaceKinds.ForImpact(surface));
            Assert.False(surface.IsVehicle);

            // A hit returns false so Ballistics draws the hole and sparks. ISfxService.PlayAt plays the metallic ring.
            var hitPos = new Vec3(-18.2f, 9.2f, -1.5f);
            BulletHitInfo struck = null;
            shield.Struck += h => struck = h;
            bool consumed = target.BulletHit(new BulletHitInfo { Position = hitPos, Damage = 25 });

            Assert.False(consumed);
            Assert.Equal(1, shield.Hits);
            Assert.NotNull(struck);
            Assert.Equal(hitPos, struck.Position);
            Assert.Equal(0.9f, shield.Kick, 4);
            Assert.Single(sfx.Calls);
            Assert.Equal((SurfaceKinds.Metal, -8.0f, (Vec3?)hitPos), sfx.Calls[0]);

            // Repeated hits cap kick at 1.6 (yarik_lid.gd).
            target.BulletHit(null);
            Assert.Equal(1.6f, shield.Kick, 4);
            Assert.Equal((SurfaceKinds.Metal, -8.0f, (Vec3?)fallback), sfx.Calls[1]);

            // Decay and return to _base.
            shield.Tick(0.1f, 100.0);
            Assert.Equal(1.1f, shield.Kick, 4);
            float expectedZ = 0.2f + 0.025f * 1.1f * (float)Math.Sin(100.0 * 0.06);
            Assert.Equal(expectedZ, pivot.RotationZ, 5);

            shield.Tick(1.0f, 200.0);
            Assert.Equal(0f, shield.Kick, 5);
            Assert.Equal(0.2f, pivot.RotationZ, 5);
        }
    }
}
