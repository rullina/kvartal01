using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kvartal.Contracts;
using Vec3 = Kvartal.Contracts.Vec3;
using Kvartal.Core.State;
using Xunit;

namespace Kvartal.Core.Controls.Tests
{
    public class ContractTests
    {
        sealed class FakeTime : ITimeScale { public float Scale { get; set; } = 1f; }
        sealed class FakeCursor : ICursor { public bool Captured { get; set; } = true; }
        sealed class FakeUi : IMenuUi
        {
            public bool InGame { get; set; } = true;
            public bool Loading { get; set; }
            public bool DemoPanelOpen { get; set; }
            public bool CanRetry { get; set; } = true;
            public void BuildScreen(MenuScreen s) { }
            public void HideObjectives() { }
            public void ShowObjectives() { }
            public void Retry() { }
        }

        [Fact]
        public void BindToSettings_wires_live_ActionState_into_ISettingsService_Held()
        {
            var settings = new Settings();
            var actions = new ActionState(settings);
            actions.BindToSettings();

            ISettingsService svc = actions.SettingsService;
            Assert.False(svc.Held(K.W));

            actions.OnKey(K.W, true);
            Assert.True(svc.Held(K.W));

            // Перепривязка на лету отражается в ISettingsService.Held
            Assert.True(settings.BindKey(K.W, K.X));
            Assert.False(svc.Held(K.W));
            actions.OnKey(K.X, true);
            Assert.True(svc.Held(K.W));

            // Пауза / ReleaseAll сбрасывает Held
            actions.ReleaseAll();
            Assert.False(svc.Held(K.W));

            actions.UnbindFromSettings();
            actions.OnKey(K.X, true);
            Assert.False(svc.Held(K.W));
        }

        [Fact]
        public void Services_Settings_Held_reflects_InputRouter_and_FocusLost()
        {
            var settings = new Settings();
            var actions = new ActionState(settings);
            actions.BindToSettings();
            var menu = new MenuFlow(new PauseHost(new FakeUi(), new TimeScaleGate(new FakeTime()), new FakeCursor(), actions), settings);
            var router = new InputRouter(menu, actions);

            try
            {
                Services.Install((ISettingsService)settings);
                router.Feed(K.W, true);
                Assert.True(Services.Settings.Held(K.W));

                router.Feed(K.Escape, true); // пауза отпускает все действия
                Assert.False(Services.Settings.Held(K.W));

                router.Feed(K.Escape, false);
                router.Feed(K.Escape, true); // снятие паузы
                router.Feed(K.Shift, true);
                Assert.True(Services.Settings.Held(K.Shift));

                router.FocusLost();
                Assert.False(Services.Settings.Held(K.Shift));
            }
            finally
            {
                Services.Reset();
            }
        }

        [Fact]
        public void MoveInputContract_uses_core_Godot_axes()
        {
            var settings = new Settings();
            var actions = new ActionState(settings);

            Assert.Equal(Vec3.Zero, actions.MoveInputContract());

            actions.OnKey(K.W, true);
            Assert.Equal(new Vec3(0f, 0f, -1f), actions.MoveInputContract());

            actions.OnKey(K.D, true);
            Assert.Equal(new Vec3(1f, 0f, -1f), actions.MoveInputContract());

            actions.OnKey(K.A, true); // A + D = 0
            Assert.Equal(new Vec3(0f, 0f, -1f), actions.MoveInputContract());

            actions.OnKey(K.W, false);
            actions.OnKey(K.S, true);
            Assert.Equal(new Vec3(0f, 0f, 1f), actions.MoveInputContract());
        }

        [Fact]
        public void ShouldShowObjectives_matches_menu_gd_non_empty_goal_rule()
        {
            IObjectivesService objectives = new Objectives();
            Assert.False(PauseHost.ShouldShowObjectives(objectives));

            objectives.Set(new ObjectiveGoal("Добраться до школы"));
            Assert.True(PauseHost.ShouldShowObjectives(objectives));

            try
            {
                Services.Install((IObjectivesService)objectives);
                Assert.True(PauseHost.ShouldShowObjectives());

                objectives.Clear();
                Assert.False(PauseHost.ShouldShowObjectives());
            }
            finally
            {
                Services.Reset();
            }

            Assert.False(PauseHost.ShouldShowObjectives(null));
        }

        [Fact]
        public void PhysicalKeys_covers_all_ACTIONS_and_RESERVED_from_settings_gd()
        {
            string root = FindRepoRoot();
            Assert.NotNull(root);
            string gd = File.ReadAllText(Path.Combine(root, "tests", "reference", "scripts", "core", "settings.gd.txt"));

            var actionsMatch = Regex.Match(gd, @"const ACTIONS := \{([\s\S]*?)\}");
            var reservedMatch = Regex.Match(gd, @"const RESERVED := \[([\s\S]*?)\]");
            Assert.True(actionsMatch.Success, "settings.gd: ACTIONS found");
            Assert.True(reservedMatch.Success, "settings.gd: RESERVED found");

            var gdActions = Regex.Matches(actionsMatch.Groups[1].Value, @"KEY_([A-Z0-9_]+)").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            var gdReserved = Regex.Matches(reservedMatch.Groups[1].Value, @"KEY_([A-Z0-9_]+)").Cast<Match>().Select(m => m.Groups[1].Value).ToList();

            int ResolveGodotKey(string name) => name switch
            {
                "SHIFT" => K.Shift, "SPACE" => K.Space, "CTRL" => K.Ctrl, "ESCAPE" => K.Escape,
                "ENTER" => K.Enter, "KP_ENTER" => K.KpEnter, "TAB" => K.Tab, "META" => K.Meta, "ALT" => K.Alt,
                "UP" => K.Up, "DOWN" => K.Down, "LEFT" => K.Left, "RIGHT" => K.Right,
                _ when name.Length == 1 && name[0] >= 'A' && name[0] <= 'Z' => name[0],
                _ when name.Length == 1 && name[0] >= '0' && name[0] <= '9' => name[0],
                _ => throw new InvalidDataException("Unknown KEY_" + name)
            };

            var gdActionCodes = gdActions.Select(ResolveGodotKey).ToHashSet();
            var gdReservedCodes = gdReserved.Select(ResolveGodotKey).ToHashSet();
            Assert.Equal(Settings.Actions.Select(a => a.Key).ToHashSet(), gdActionCodes);
            Assert.Equal(Settings.Reserved.ToHashSet(), gdReservedCodes);

            var reachable = new HashSet<int>(PhysicalKeys.Names.Select(PhysicalKeys.FromName));
            foreach (var code in gdActionCodes)
                Assert.Contains(code, reachable);
            foreach (var code in gdReservedCodes)
                Assert.Contains(code, reachable);
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 12 && dir != null; i++, dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "tests", "reference", "scripts", "core", "settings.gd.txt")))
                    return dir.FullName;
            return null;
        }
    }
}
