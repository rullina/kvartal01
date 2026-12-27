using System;
using Kvartal.Contracts;
using Xunit;
using CoreVec3 = Kvartal.Core.State.Vec3;

namespace Kvartal.Core.State.Tests
{
    /// <summary>Settings and Objectives as ISettingsService and IObjectivesService (Kvartal.Contracts).</summary>
    public class ContractsTests
    {
        sealed class Mover : IPositionSource
        {
            public Kvartal.Contracts.Vec3 Position { get; set; }
            public bool IsValid { get; set; } = true;
        }

        [Fact]
        public void SettingsWorksThroughContract()
        {
            var settings = new Settings();
            ISettingsService s = settings;
            Assert.Equal(94, s.Fov);
            Assert.True(s.Subtitles);                      // owner rule
            settings.Fov = 80;
            Assert.Equal(80, s.Fov);
            Assert.Equal(100.0, s.Volume("Music"));       // missing entry defaults to full volume
            settings.SetVolume("Music", 30);
            Assert.Equal(30.0, s.Volume("Music"));
            int fired = 0;
            s.Changed += () => fired++;
            settings.RaiseChanged();
            Assert.Equal(1, fired);
        }

        [Fact]
        public void HeldUsesBoundKeyAndInjectedInput()
        {
            var settings = new Settings();
            ISettingsService s = settings;
            Assert.False(s.Held(K.W));                     // input disconnected
            int asked = 0;
            settings.IsKeyDown = k => { asked = k; return true; };
            Assert.True(settings.BindKey(K.W, K.F));  // F is free (K.F has no Godot action)
            Assert.True(s.Held(K.W));
            Assert.Equal(K.F, asked);                      // queried the bound physical key instead of the original
        }

        [Fact]
        public void ObjectivesAcceptContractGoalWithPoint()
        {
            var objectives = new Objectives();
            IObjectivesService o = objectives;
            string last = null;
            o.Changed += t => last = t;
            o.Set(new ObjectiveGoal("Find the entrance", new Kvartal.Contracts.Vec3(1, 2, 3)));
            Assert.Equal("Find the entrance", last);
            Assert.Equal("Find the entrance", objectives.Caption);
            Assert.Equal(new CoreVec3(1, 2, 3), objectives.Current.Target);
            Assert.Equal(new Kvartal.Contracts.Vec3(1, 2, 3), o.Current.Point);
        }

        [Fact]
        public void SameMovingTargetDoesNotFireChangedTwice()
        {
            var objectives = new Objectives();
            IObjectivesService o = objectives;
            int n = 0;
            o.Changed += _ => n++;
            var mover = new Mover { Position = new Kvartal.Contracts.Vec3(5, 0, 5) };
            o.Set(new ObjectiveGoal("Follow Yarik", mover));
            o.Set(new ObjectiveGoal("Follow Yarik", mover));
            Assert.Equal(1, n);
            mover.IsValid = false;
            Assert.False(((IGoalTarget)objectives.Current.Target).IsValid);
            Assert.Same(mover, o.Current.Target);
        }

        [Fact]
        public void CoreGoalRoundTripsAndClearWorks()
        {
            var goal = new Goal("Go back", new CoreVec3(0, 1, 0), cinematic: true);
            var contract = Objectives.ToContract(goal);
            Assert.True(contract.Cinematic);
            Assert.True(goal.SameAs(Objectives.FromContract(contract)));
            IObjectivesService o = new Objectives();
            o.Set(contract);
            o.Clear();
            Assert.True(o.Current.IsEmpty);
        }
    }
}
