using System;
using System.Collections.Generic;
using Kvartal.Core.State;
using Xunit;

namespace Kvartal.Core.State.Tests
{
    sealed class FakeTarget : IGoalTarget
    {
        public bool IsValid { get; set; } = true;
        public Vec3 Position { get; set; }
    }

    sealed class FakeCamera : IMarkerCamera
    {
        public Vec3 Position { get; set; }
        public bool Behind;
        public Vec2 Screen;
        public Vec3 Local;
        public bool IsBehind(Vec3 world) => Behind;
        public Vec2 Unproject(Vec3 world) => Screen;
        public Vec3 ToLocal(Vec3 world) => Local;
    }

    public class ObjectivesTests
    {
        [Fact]
        public void Set_updates_caption_visibility_and_fires_once_for_equal_goal()
        {
            var o = new Objectives();
            var texts = new List<string>();
            o.Changed += texts.Add;
            Assert.False(o.Visible);
            o.Set(new Goal("Find the entrance", Route.Stairs));
            o.Set(new Goal("Find the entrance", Route.Stairs));           // unchanged objective emits no event
            Assert.Equal(new[] { "Find the entrance" }, texts);
            Assert.True(o.Visible); Assert.Equal("Find the entrance", o.Caption); Assert.Equal(30, o.PanelTop);
            o.Set(new Goal("Frame", null, true));
            Assert.Equal(78, o.PanelTop);
            o.Clear();
            Assert.False(o.Visible);
            o.Clear();                                                // clearing an empty objective does nothing
            Assert.Equal(3, texts.Count);
        }

        [Fact]
        public void Menu_hides_goal_and_resume_restores_it_only_if_goal_exists()
        {
            var o = new Objectives();
            o.Set(new Goal("Objective"));
            o.Hide();
            Assert.False(o.Visible);                                  // pause hides the marker
            o.Show();
            Assert.True(o.Visible);                                   // objective returns after pause
            o.Clear(); o.Hide(); o.Show();
            Assert.False(o.Visible);
        }

        [Fact]
        public void Moving_target_goals_compare_by_reference()
        {
            var o = new Objectives();
            int n = 0; o.Changed += _ => n++;
            var a = new FakeTarget(); var b = new FakeTarget();
            o.Set(new Goal("Take", a)); o.Set(new Goal("Take", a)); o.Set(new Goal("Take", b));
            Assert.Equal(2, n);
        }

        static readonly Vec2 Area = new Vec2(1600, 900);

        [Fact]
        public void Marker_diamond_when_target_is_inside_safe_area()
        {
            var cam = new FakeCamera { Position = Vec3.Zero, Screen = new Vec2(800, 400) };
            var goal = new Goal("x", new Vec3(0, 0, 10));
            var m = ObjectiveMarker.Compute(goal, cam, Area, true);
            Assert.False(m.OnEdge);
            Assert.Equal(new Vec2(800, 400), m.Point);
            Assert.Equal(5, m.Outline.Length);
            Assert.Equal(new Vec2(800, 388), m.Outline[0]);          // diamond tip, 12 up
            Assert.Equal("10 m", m.Label);
        }

        [Fact]
        public void Marker_arrow_on_edge_when_target_is_off_screen()
        {
            var cam = new FakeCamera { Position = Vec3.Zero, Screen = new Vec2(5000, 450) };
            var m = ObjectiveMarker.Compute(new Goal("x", new Vec3(100, 0, 0)), cam, Area, true);
            Assert.True(m.OnEdge);
            Assert.Equal(1f, m.Direction.X, 3);
            Assert.Equal(1600 - 62f, m.Point.X, 2);                   // right edge of safe area
            Assert.Equal(Area.Y * 0.5f - 15f, m.Point.Y, 2);          // vertical center of safe area = 116 + (900 - 262)/2 = 435
        }

        [Fact]
        public void Marker_behind_uses_camera_local_side_and_clamped_tilt()
        {
            var cam = new FakeCamera { Position = Vec3.Zero, Behind = true, Local = new Vec3(-3f, 40f, 5f) };
            var m = ObjectiveMarker.Compute(new Goal("x", new Vec3(0, 0, -10)), cam, Area, true);
            Assert.True(m.OnEdge);
            Assert.True(m.Direction.X < 0);                           // target behind and to the left
            Assert.True(m.Direction.Y < 0);                           // up on screen (positive camera y maps to negative screen y)
            Assert.Equal(1f, m.Direction.Length, 3);
        }

        [Fact]
        public void Marker_off_when_disabled_close_invalid_or_no_target()
        {
            var cam = new FakeCamera { Position = Vec3.Zero, Screen = new Vec2(800, 400) };
            Assert.Null(ObjectiveMarker.Compute(new Goal("x", new Vec3(0, 0, 10)), cam, Area, false));
            Assert.Null(ObjectiveMarker.Compute(new Goal("x", new Vec3(0, 0, 0.3f)), cam, Area, true));
            Assert.Null(ObjectiveMarker.Compute(new Goal("x"), cam, Area, true));
            Assert.Null(ObjectiveMarker.Compute(new Goal("x", new FakeTarget { IsValid = false }), cam, Area, true));
            Assert.Null(ObjectiveMarker.Compute(new Goal("x", new Vec3(float.NaN, 0, 0)), cam, Area, true));
            var moving = new FakeTarget { Position = new Vec3(0, 0, 7) };
            Assert.Equal("7 m", ObjectiveMarker.Compute(new Goal("x", moving), cam, Area, true).Label);
        }
    }

    public class RouteTests
    {
        readonly Objectives _goals = new Objectives();
        readonly Route _route;
        readonly List<string> _reached = new List<string>();
        bool _restoring;

        public RouteTests()
        {
            _route = new Route(_goals);
            _route.Restoring = () => _restoring;
            _route.Reached += (id, wave) => _reached.Add(id + ":" + wave);
        }

        static RouteInput Free(Vec3 p, string room = "", bool onFloor = true) => new RouteInput
        {
            Mode = RouteMode.FreeRoam, Walking = true, PlayerPos = p, Room = room, OnFloor = onFloor,
        };

        [Theory]
        [InlineData("stairs")]
        [InlineData("лестница")]
        public void Stairs_room_triggers_once_even_away_from_the_marker(string room)
        {
            _route.Tick(Free(Route.Room103, "103"));
            _route.Tick(Free(Vec3.Zero, "hall"));
            Assert.Empty(_reached);
            _route.Tick(Free(Vec3.Zero, room));
            _route.Tick(Free(Vec3.Zero, room));
            Assert.Equal(new[] { "stairs:0" }, _reached);
        }

        [Fact]
        public void Free_route_walks_from_car_to_203_and_saves_stairs_once()
        {
            _route.Tick(new RouteInput { Mode = RouteMode.FreeRoam, Walking = false });
            Assert.Equal("Reach Block A", _goals.Caption);
            Assert.Null(_goals.Current.Target);
            _route.Tick(Free(new Vec3(14, 1, 12)));
            Assert.Equal(Route.Entrance, _goals.Current.Target);
            _route.Tick(Free(new Vec3(14, 1, 12), room: ""));
            Assert.Equal("Enter Block A", _goals.Caption);

            _route.Tick(Free(new Vec3(1.5f, 0.9f, 5.6f), "103 classroom"));       // as in chapter_flow step_to
            Assert.True(_route.Passed103);
            Assert.Equal(Route.Stairs, _goals.Current.Target);
            Assert.Empty(_reached);

            _route.Tick(Free(new Vec3(10.05f, 0.9f, 5.7f), "stairs"));
            _route.Tick(Free(new Vec3(10.05f, 0.9f, 5.7f), "stairs"));
            Assert.Equal(new[] { "stairs:0" }, _reached);                        // checkpoint fires once

            _route.Tick(Free(new Vec3(9, 1.5f, 11), "stairs"));
            Assert.Equal("Go up to the landing", _goals.Caption);
            _route.Tick(Free(new Vec3(9, 3.0f, 11), "hall"));
            Assert.Equal("Go up to the second floor", _goals.Caption);
            _route.Tick(Free(new Vec3(8, 5.6f, 6), "corridor"));
            Assert.Equal("Enter Room 203", _goals.Caption);
            _route.Tick(Free(new Vec3(1.5f, 5.6f, 6.5f), "203 classroom"));
            Assert.Contains("Roll Call", _goals.Caption);
            Assert.True(Route.CanStartRollcall(Free(new Vec3(1.5f, 5.6f, 6.5f), "203 classroom")));
        }

        [Fact]
        public void Rollcall_not_available_when_driving_downed_in_hatch_or_wrong_room()
        {
            var s = Free(Vec3.Zero, "203 classroom");
            Assert.True(Route.CanStartRollcall(s));
            s.Driving = true; Assert.False(Route.CanStartRollcall(s)); s.Driving = false;
            s.Downed = true; Assert.False(Route.CanStartRollcall(s)); s.Downed = false;
            s.InHatch = true; Assert.False(Route.CanStartRollcall(s)); s.InHatch = false;
            s.ControlsEnabled = false; Assert.False(Route.CanStartRollcall(s)); s.ControlsEnabled = true;
            s.Changing = true; Assert.False(Route.CanStartRollcall(s)); s.Changing = false;
            s.Room = "103"; Assert.False(Route.CanStartRollcall(s));
            s.Mode = RouteMode.Scenario; s.Room = "203"; Assert.False(Route.CanStartRollcall(s));
        }

        [Fact]
        public void Not_on_floor_or_in_hatch_does_not_trigger_stairs_point()
        {
            _route.Passed103 = true;
            _route.Tick(Free(new Vec3(10, 1.9f, 6), "stairs", onFloor: false));
            var inHatch = Free(new Vec3(10, 1.9f, 6), "stairs"); inHatch.InHatch = true;
            _route.Tick(inHatch);
            Assert.Empty(_reached);
        }

        [Fact]
        public void Paused_loading_or_changing_freezes_goals()
        {
            var s = Free(new Vec3(14, 1, 12)); s.Paused = true;
            _route.Tick(s);
            Assert.False(_goals.Visible);
            s.Paused = false; s.Loading = true; _route.Tick(s); Assert.False(_goals.Visible);
            s.Loading = false; s.Changing = true; _route.Tick(s); Assert.False(_goals.Visible);
        }

        [Fact]
        public void Prologue_goals_follow_beats_and_are_cinematic()
        {
            _route.Tick(new RouteInput { Mode = RouteMode.Prologue, PrologueRunning = true, BeatState = 3 });
            Assert.Equal("Carry the cases to Room 203", _goals.Caption);
            Assert.Equal(78, _goals.PanelTop);
            Assert.Equal(12, Route.Beats.Length);
            _route.Tick(new RouteInput { Mode = RouteMode.Prologue, PrologueRunning = false, BeatState = 4 });
            Assert.Equal("Carry the cases to Room 203", _goals.Caption);   // objective stays unchanged while idle
        }

        [Fact]
        public void Story_phases_choose_goals()
        {
            var rifle = new object();
            var s = new RouteInput { StoryPhase = "intro", RifleItem = rifle };
            _route.Tick(s);
            Assert.Equal("Go to Yarik for the rifle", _goals.Caption);
            Assert.Same(rifle, _goals.Current.Target);
            foreach (var (phase, text) in new[] {
                ("choice", "Take the call from the stadium"), ("play", "Wait for the stadium to reply"),
                ("wave1", "Hold the roof   ·   1 / 2"), ("wave2", "Hold the roof   ·   2 / 2"),
                ("gap", "Reach the hatch"), ("heli2", "Go down through the hatch") })
            {
                s.StoryPhase = phase; _route.Tick(s);
                Assert.Equal(text, _goals.Caption);
            }
            s.StoryPhase = "heli1";
            s.CrateState = "none"; _route.Tick(s); Assert.Equal("Wait for Yarik on the roof", _goals.Caption);
            var crate = new object(); var heli = new object(); s.Crate = crate; s.Heli1 = heli;
            s.CrateState = "landed"; _route.Tick(s); Assert.Equal("Collect Yarik's gear", _goals.Caption);
            s.CrateState = "taken"; _route.Tick(s); Assert.Equal("Stop the helicopter", _goals.Caption);
            s.StoryPhase = "school"; _route.Tick(s);
            Assert.False(_goals.Visible);                                    // school phase clears the objective
        }

        [Fact]
        public void School_stage_goals_and_defense_wave_counter()
        {
            var s = new RouteInput { Stage = "descent" };
            _route.Tick(s); Assert.Equal("Follow Yarik down", _goals.Caption);
            s.Stage = "run"; s.PlayerPos = new Vec3(-10, 5.6f, 1.0f); _route.Tick(s);
            Assert.Equal("Leave the library for the corridor", _goals.Caption);
            s.PlayerPos = new Vec3(-5, 5.6f, 3f); _route.Tick(s);
            Assert.Equal("Follow the corridor to the stairs", _goals.Caption);
            s.Stage = "defense"; s.HasDefense = false; _route.Tick(s);
            Assert.Equal("Go into Room 203", _goals.Caption);
            s.HasDefense = true; s.DefenseWave = 2; _route.Tick(s);
            Assert.Equal("Hold Room 203   ·   2 / 3", _goals.Caption);
            s.Stage = "other"; _route.Tick(s);
            Assert.False(_goals.Visible);
        }

        [Fact]
        public void Reached_events_follow_phases_stages_and_waves_unless_restoring()
        {
            _route.OnFoot(); _route.RoofReady();
            _route.OnPhase("wave1"); _route.OnPhase("heli1"); _route.OnPhase("heli2"); _route.OnPhase("intro");
            Assert.True(_route.OnStage("run")); Assert.False(_route.OnStage("corridor"));
            _route.ConfirmRun("run"); _route.ConfirmRun("none");
            _route.OnWave(2);
            Assert.Equal(new[] { "yard:0", "roof:0", "call:0", "heli:0", "hatch:0", "run:0", "defense:2" }, _reached);

            _reached.Clear(); _restoring = true;
            _route.OnPhase("wave1"); _route.OnWave(1);
            Assert.False(_route.OnStage("run"));
            Assert.Empty(_reached);
        }

        [Fact]
        public void Restore_walk_marks_passed_103_for_stairs_point_only()
        {
            Assert.True(_route.RestoreWalk("stairs")); Assert.True(_route.Passed103);
            Assert.False(_route.RestoreWalk("yard")); Assert.False(_route.Passed103);
            _route.RestoreWalk("stairs");
            _route.Tick(Free(new Vec3(10, 1.9f, 6.5f), "stairs"));
            Assert.Empty(_reached);                                          // stairs already reached, no duplicate record
        }

        [Fact]
        public void Same_text_and_target_do_not_reset_goal_and_dispose_clears_it()
        {
            int n = 0; _goals.Changed += _ => n++;
            var s = Free(new Vec3(14, 1, 12));
            _route.Tick(s); _route.Tick(s); _route.Tick(s);
            Assert.Equal(1, n);
            _route.Dispose();
            Assert.False(_goals.Visible);
        }
    }
}
