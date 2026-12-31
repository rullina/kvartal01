using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Story.Cutscenes.Tests
{
    [Collection("story-unity-statics")]
    public sealed class ObjectiveSequenceTests
    {
        sealed class Host : ITimelineHost
        {
            public int Starts, Ends;
            object _snapshot;

            public object Begin()
            {
                Starts++;
                return _snapshot = new object();
            }

            public void End(object snapshot)
            {
                Assert.Same(_snapshot, snapshot);
                Ends++;
            }

            public void SetCamera(Vec3 eye, Vec3 focus, float fov) =>
                throw new InvalidOperationException("Only the sample callback should move the camera.");
        }

        const string Label = "  A1\nB2  ";
        readonly Host _host = new Host();
        readonly ObjectiveSequence _sequence;
        float _travel, _marker;

        public ObjectiveSequenceTests()
        {
            _sequence = new ObjectiveSequence(new Timeline(_host, null, new SpeechService(null)), (travel, marker) =>
            {
                Assert.InRange(travel, 0f, 1f);
                Assert.InRange(marker, 0f, 1f);
                (_travel, _marker) = (travel, marker);
            });
        }

        void AssertRestored(int count)
        {
            Assert.False(_sequence.Active);
            Assert.Empty(_sequence.Subtitle);
            Assert.Equal(0f, _sequence.SkipProgress);
            Assert.Equal(count, _host.Starts);
            Assert.Equal(count, _host.Ends);
        }

        [Fact]
        public void Silent_caption_and_marker_follow_the_camera_out_and_back()
        {
            var spoken = new List<Spoken>();
            using var subscription = GameEvents.Subscribe<Spoken>(spoken.Add);
            _sequence.Play(Label);
            Assert.Equal(Label, _sequence.Subtitle);
            Assert.Equal((0f, 0f), (_travel, _marker));

            _sequence.Tick(0.5f, false);
            Assert.InRange(_travel, 0.4f, 0.5f);
            Assert.InRange(_marker, 0.01f, 0.1f);
            _sequence.Tick(0.8125f, false);
            Assert.Equal(1f, _travel);
            Assert.InRange(_marker, 0.67f, 0.69f);
            _sequence.Tick(0.4375f, false);
            Assert.Equal(1f, _travel);
            Assert.InRange(_marker, 0.99f, 1f);
            _sequence.Tick(1.25f, false);
            Assert.InRange(_travel, 0.4f, 0.5f);
            Assert.InRange(_marker, 0.01f, 0.1f);
            Assert.Equal(Label, _sequence.Subtitle);

            _sequence.Tick(1f, false);
            Assert.Equal((0f, 0f), (_travel, _marker));
            AssertRestored(1);
            Assert.Empty(spoken);
        }

        [Fact]
        public void Skip_needs_a_fresh_uninterrupted_hold_on_every_play()
        {
            var events = new List<TimelineFinished>();
            using var subscription = GameEvents.Subscribe<TimelineFinished>(events.Add);
            _sequence.Play(Label);
            _sequence.Tick(1f, true);
            Assert.True(_sequence.Active);
            Assert.Equal(0f, _sequence.SkipProgress);
            _sequence.Tick(0f, false);
            _sequence.Tick(SkipHold.HoldSeconds / 2f, true);
            Assert.Equal(0.5f, _sequence.SkipProgress);
            _sequence.Tick(0.01f, false);
            Assert.Equal(0f, _sequence.SkipProgress);
            _sequence.Tick(SkipHold.HoldSeconds / 2f, true);
            Assert.True(_sequence.Active);
            _sequence.Tick(SkipHold.HoldSeconds / 2f, true);
            AssertRestored(1);
            Assert.True(Assert.Single(events).Skipped);

            _sequence.Play(Label);
            _sequence.Tick(1f, true);
            Assert.True(_sequence.Active);
            _sequence.Tick(2.5f, true);
            AssertRestored(2);
            Assert.Equal(2, events.Count);
            Assert.False(events[1].Skipped);
        }

        [Fact]
        public void Cancel_clears_partial_hold_and_duplicate_requests_do_not_nest()
        {
            var events = new List<TimelineFinished>();
            using var subscription = GameEvents.Subscribe<TimelineFinished>(events.Add);
            _sequence.Play(" ");
            AssertRestored(0);
            _sequence.Play(Label);
            _sequence.Tick(0.5f, false);
            _sequence.Tick(0.5f, true);
            _sequence.Play("B");
            Assert.Equal(Label, _sequence.Subtitle);
            _sequence.Cancel();
            _sequence.Cancel();
            _sequence.Tick(10f, true);
            AssertRestored(1);
            Assert.Empty(events);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Presentation_error_releases_the_snapshot(bool firstSample)
        {
            var sequence = new ObjectiveSequence(new Timeline(_host, null, new SpeechService(null)), (travel, _) =>
            {
                if (firstSample || travel > 0f) throw new InvalidOperationException();
            });
            Assert.Throws<InvalidOperationException>(() =>
            {
                sequence.Play(Label);
                sequence.Tick(1f, false);
            });
            Assert.False(sequence.Active);
            Assert.Empty(sequence.Subtitle);
            Assert.Equal(1, _host.Ends);
        }
    }
}
