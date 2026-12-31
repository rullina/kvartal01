using System;
using NUnit.Framework;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardMenuActionsTests
    {
        [Test]
        public void DistrictHelpMatchesInstalledActions()
        {
            string district = CourtyardPauseMenu.WeaponHelp(true, true) +
                CourtyardPauseMenu.ExtraHelp(true, true, "Bandage");
            foreach (string key in new[] { "F5", "F6", "F7", "Restart Tavda", "Crossbow" })
                StringAssert.Contains(key, district);
            foreach (string key in new[] { "Lead", "Follow", "Cover", "Skip", "Bandage", "B   Restart" })
                StringAssert.DoesNotContain(key, district);
            string yard = CourtyardPauseMenu.WeaponHelp(false, false) +
                CourtyardPauseMenu.ExtraHelp(false, true, "Bandage");
            foreach (string key in new[] { "B   Restart", "Lead", "Follow", "Cover", "Skip", "Bandage" })
                StringAssert.Contains(key, yard);
            foreach (string key in new[] { "F5", "F6", "Tavda", "Crossbow" })
                StringAssert.DoesNotContain(key, yard);
        }

        [Test]
        public void OnlyExplicitRoutesAndPlayerReplaysSkipConfirmation()
        {
            const string flag = "-kvGameReplay";
            Assert.IsTrue(CourtyardMenuActions.ScriptedRestart(true, false, null));
            Assert.IsTrue(CourtyardMenuActions.ScriptedRestart(false, false, new[] { "game", flag, "play" }));
            Assert.IsTrue(CourtyardMenuActions.ScriptedRestart(false, false, new[] { flag, "resume", "-logFile" }));
            Assert.IsFalse(CourtyardMenuActions.ScriptedRestart(false, true, new[] { flag, "play" }));
            foreach (var args in new[] { null, Array.Empty<string>(), new[] { flag }, new[] { "play" },
                         new[] { flag, "PLAY" }, new[] { "-kvBench" }, new[] { flag, "play", flag, "resume" } })
                Assert.IsFalse(CourtyardMenuActions.ScriptedRestart(false, false, args));
        }

        [TestCase(true, false, true, false)]
        [TestCase(false, true, true, false)]
        [TestCase(false, false, false, false)]
        [TestCase(false, false, true, true)]
        public void ConfirmationRechecksDeathCinematicAndSceneState(
            bool downed, bool cinematic, bool available, bool expected)
        {
            int calls = 0;
            var actions = new CourtyardMenuActions { Restart = () => ++calls == 1 };
            Assert.IsFalse(actions.CanPromptRestart);
            actions.AllowRestartPrompt = () => true;
            Assert.IsTrue(actions.CanPromptRestart);
            actions.Downed = () => downed;
            actions.InCutscene = () => cinematic;
            actions.AllowRestartPrompt = () => available;
            Assert.AreEqual(expected, actions.CanPromptRestart);
            Assert.AreEqual(expected, actions.TryConfirmedRestart());
            Assert.AreEqual(expected ? 1 : 0, calls);
        }

        [Test]
        public void DetachedOrRejectedCheckpointCannotStartAnotherReload()
        {
            bool pending = false;
            var actions = new CourtyardMenuActions { AllowRestartPrompt = () => true };
            Assert.IsFalse(actions.TryConfirmedRestart());
            actions.Restart = () => false;
            Assert.IsFalse(CourtyardMenuActions.BeginReload(ref pending, actions.TryConfirmedRestart));
            Assert.IsFalse(pending);
            actions.Restart = () => true;
            Assert.IsTrue(CourtyardMenuActions.BeginReload(ref pending, actions.TryConfirmedRestart));
            Assert.IsFalse(CourtyardMenuActions.BeginReload(ref pending, actions.TryConfirmedRestart));
        }

        [TestCase(false, false, true)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, true, false)]
        public void SaveAndHudRespectGameplay(bool downed, bool cutscene, bool allowed)
        {
            int writes = 0;
            var actions = new CourtyardMenuActions
            {
                Downed = () => downed,
                InCutscene = () => cutscene,
                Save = () => ++writes == 1
            };
            Assert.AreEqual(!allowed, actions.HideGameplay);
            Assert.AreEqual(allowed, actions.TrySave());
            Assert.AreEqual(allowed ? 1 : 0, writes);
        }

        [Test]
        public void LoadRevalidatesTheSlotAndPropagatesFailure()
        {
            int calls = 0;
            bool valid = true;
            var actions = new CourtyardMenuActions();
            Assert.IsFalse(actions.TrySave());
            Assert.IsFalse(actions.TryLoad());
            actions.Load = () => ++calls == 2;
            Assert.IsFalse(actions.TryLoad());
            actions.CanLoad = () => valid;
            Assert.IsTrue(actions.MayLoad);
            valid = false;
            Assert.IsFalse(actions.TryLoad());
            Assert.AreEqual(0, calls);
            valid = true;
            Assert.IsFalse(actions.TryLoad());
            Assert.IsTrue(actions.TryLoad());
            Assert.AreEqual(2, calls);
        }

        [Test]
        public void ReloadAllowsRetryThenRejectsReentryAndDuplicateRequests()
        {
            bool pending = false;
            int calls = 0;
            bool Request()
            {
                calls++;
                Assert.IsTrue(pending);
                Assert.IsFalse(CourtyardMenuActions.BeginReload(ref pending, () => true));
                return calls == 2;
            }
            Assert.Throws<InvalidOperationException>(() =>
                CourtyardMenuActions.BeginReload(ref pending, () => throw new InvalidOperationException()));
            Assert.IsFalse(pending);
            Assert.IsFalse(CourtyardMenuActions.BeginReload(ref pending, Request));
            Assert.IsFalse(pending);
            Assert.IsTrue(CourtyardMenuActions.BeginReload(ref pending, Request));
            Assert.IsTrue(pending);
            Assert.IsFalse(CourtyardMenuActions.BeginReload(ref pending, Request));
            Assert.AreEqual(2, calls);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ToggleVerifiesTheLiveState(bool initial)
        {
            bool setting = initial;
            Assert.IsFalse(CourtyardMenuActions.Toggle(null, value => setting = value));
            Assert.IsFalse(CourtyardMenuActions.Toggle(() => setting, null));
            Assert.IsFalse(CourtyardMenuActions.Toggle(() => setting, _ => { }));
            Assert.IsTrue(CourtyardMenuActions.Toggle(() => setting, value => setting = value));
            Assert.AreEqual(!initial, setting);
        }

        [Test]
        public void BloodStainsCycleThroughOffHalfFullAndReadBack()
        {
            float value = 1;
            var actions = new CourtyardMenuActions { StainIntensity = () => value };
            Assert.IsFalse(actions.CycleStains());
            actions.SetStainIntensity = _ => { };
            Assert.IsFalse(actions.CycleStains());
            actions.SetStainIntensity = target => value = target;
            foreach (float expected in new[] { 0f, .5f, 1f })
            {
                Assert.IsTrue(actions.CycleStains());
                Assert.AreEqual(expected, value);
            }
        }
    }
}
