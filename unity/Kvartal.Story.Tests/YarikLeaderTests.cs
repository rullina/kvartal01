using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using System.Linq;
using Kvartal.Story;
using Kvartal.Story.Yarik;
using Xunit;

namespace Kvartal.Story.Tests
{
    /// <summary>Leader behavior beyond the golden trace covers obstacle avoidance, acceleration, waiting and windows, as in parts of tests/yarik_school.gd.</summary>
    public class YarikLeaderTests
    {
        const double Dt = 1.0 / 60.0;
        static readonly Vec3[] Straight = { new Vec3(0, 4.35f, 3.5f), new Vec3(40, 4.35f, 3.5f) };

        sealed class Rig
        {
            public FakeYarik Y = new FakeYarik();
            public FakePlayer P = new FakePlayer();
            public FakeWorld W = new FakeWorld { Floor = 4.35f };
            public FakeGun Gun = new FakeGun();
            public FakeThreats Threats = new FakeThreats();
            public YarikLeader L;
            public Rig(IRandom rng = null, bool withGun = true)
            {
                L = new YarikLeader(Y, P, W, rng ?? new FakeRandom(), withGun ? Gun : null, Threats);
                L.SetPath(Straight);
                P.Position = Straight[0];
            }
            public void Run(double seconds, Action each = null)
            {
                int n = (int)Math.Round(seconds * 60);
                for (int i = 0; i < n; i++) { L.Tick(Dt); each?.Invoke(); }
            }
        }

        [Fact]
        public void Idle_leader_does_nothing_until_Go()
        {
            var r = new Rig();
            r.L.Tick(Dt);
            Assert.Equal(0.0, r.L.S);
            r.L.Go();
            Assert.Equal(LeaderState.Run, r.L.State);
            Assert.Equal(1, r.Y.LookCleared);
            r.L.Tick(Dt);
            Assert.True(r.L.S > 0);
        }

        [Fact]
        public void Go_without_a_path_stays_idle()
        {
            var r = new Rig();
            r.L.SetPath(new[] { new Vec3(0, 0, 0) });
            r.L.Go();
            Assert.Equal(LeaderState.Idle, r.L.State);
        }

        [Fact]
        public void Waits_and_calls_when_the_player_stays_behind()
        {
            var r = new Rig();
            int waiting = 0;
            r.L.WaitingForPlayer += () => waiting++;
            r.L.Go();
            r.Run(6);
            Assert.Equal(1, waiting);                                // yarik_school: «yarik waits when the player stays behind»
            double lead = r.L.S - r.L.PlayerS;
            Assert.True(lead <= YarikLeader.LeadMax + 2.5 && lead > 2.0, "distance " + lead);
            Assert.NotEmpty(r.Y.Says);
            Assert.All(r.Y.Says, s => Assert.Contains(s.text, YarikLeader.Calls));
            Assert.All(r.Y.Says, s => Assert.Equal("", s.voice));    // no voice recording, so subtitles remain
        }

        [Fact]
        public void Calls_can_be_turned_off()
        {
            var r = new Rig();
            r.L.CallsEnabled = false;
            r.L.Go();
            r.Run(8);
            Assert.Empty(r.Y.Says);
        }

        [Fact]
        public void Speeds_up_when_the_player_is_too_close_and_resumes_after_waiting()
        {
            var r = new Rig();
            r.L.Go();
            r.Run(0.6);
            Assert.True(r.L.CurrentSpeed > YarikLeader.Speed, "runs faster than usual when the player is near");
            Assert.True(r.L.CurrentSpeed <= YarikLeader.SpeedFast + 1e-6);
            // when the player catches up, lead < LeadResume switches from waiting back to running
            r.Run(3);
            Assert.Equal(LeaderState.Wait, r.L.State);
            r.P.Position = r.L.Sample(r.L.S - 4.0);
            r.Run(0.1);
            Assert.Equal(LeaderState.Run, r.L.State);
        }

        [Fact]
        public void Duck_slows_down_and_crouches()
        {
            var r = new Rig();
            r.L.Go();
            r.P.Position = Straight[0];
            r.Run(0.5);
            r.L.Duck(1.0f);
            double sBefore = r.L.S;
            r.Run(0.5);
            Assert.True(r.Y.Crouch > 0.4f, "crouch: " + r.Y.Crouch);
            r.Run(2.0);
            Assert.Equal(0f, r.Y.Crouch, 2);
        }

        [Fact]
        public void Dodges_sideways_around_an_obstacle()
        {
            var r = new Rig();
            // overturned desk on the route axis blocks movement when Z is close to the axis
            r.W.BlockedFn = (from, dir) => from.X > 10f && from.X < 12f && Math.Abs(from.Z - 3.5f) < 0.3f;
            r.L.Go();
            double maxLat = 0;
            for (int i = 0; i < 60 * 8; i++)
            {
                r.L.Tick(Dt);
                r.P.Position = r.L.Sample(Math.Max(0, r.L.S - 5));
                maxLat = Math.Max(maxLat, Math.Abs(r.L.Lateral));
                if (r.L.S > 14) break;
            }
            Assert.True(r.L.S > 14, "went around obstacle, s=" + r.L.S);
            Assert.True(maxLat >= 0.29 && maxLat <= 1.1, "lateral offset " + maxLat);
        }

        [Fact]
        public void Skips_forward_when_completely_stuck()
        {
            var r = new Rig();
            r.W.BlockedFn = (from, dir) => from.X > 10f && from.X < 11.5f;   // solid wall
            r.L.Go();
            r.P.Position = r.L.Sample(4);
            double stuckAt = -1, after = -1;
            for (int i = 0; i < 60 * 12; i++)
            {
                r.L.Tick(Dt);
                r.P.Position = r.L.Sample(Math.Max(0, r.L.S - 5));
                if (stuckAt < 0 && r.L.S > 9.0 && r.L.CurrentSpeed > 0 && r.Y.Position.X > 9.0f) stuckAt = i;
                if (r.L.S > 13) { after = i; break; }
            }
            Assert.True(after > 0, "jumped over obstacle, s=" + r.L.S);
        }

        [Fact]
        public void Finishes_and_reports_once()
        {
            var r = new Rig();
            int fin = 0;
            r.L.Finished += () => fin++;
            var wps = new List<int>();
            r.L.Waypoint += w => wps.Add(w);
            r.L.SetPath(new[] { new Vec3(0, 4.35f, 3.5f), new Vec3(6, 4.35f, 3.5f), new Vec3(12, 4.35f, 3.5f) });
            r.L.Go();
            for (int i = 0; i < 60 * 10 && r.L.State != LeaderState.Done; i++) { r.L.Tick(Dt); r.P.Position = r.L.Sample(Math.Max(0, r.L.S - 4.0)); }
            Assert.Equal(LeaderState.Done, r.L.State);
            Assert.Equal(1, fin);
            Assert.Equal(new[] { 1 }, wps);                          // finish (s >= length−0.05) precedes s >= the final waypoint
            Assert.Equal(0f, r.Y.ExtSpeed);
            r.L.Tick(Dt);
            Assert.Equal(1, fin);                                    // no repeat after "done"
        }

        [Fact]
        public void Halt_stops_him()
        {
            var r = new Rig();
            r.L.Go();
            r.Run(0.5);
            r.L.Halt();
            Assert.Equal(LeaderState.Idle, r.L.State);
            Assert.Equal(0f, r.Y.ExtSpeed);
            var pos = r.Y.Position;
            r.Run(1);
            Assert.Equal(pos, r.Y.Position);
        }

        // ---------------------------------------------------------------- windows

        static List<WindowInfo> OneWindow(FakeGlass glass) => new List<WindowInfo>
        {
            new WindowInfo { Pos = new Vec3(20f, 6.12f, 2.19f), Out = new Vec3(0, 0, -1), FloorY = 4.35f, Glass = glass },
        };

        [Fact]
        public void Window_stops_need_the_right_floor_distance_and_gap()
        {
            var r = new Rig();
            var wins = new List<WindowInfo>
            {
                new WindowInfo { Pos = new Vec3(20f, 6.12f, 2.19f), Out = new Vec3(0, 0, -1), FloorY = 4.35f },
                new WindowInfo { Pos = new Vec3(24f, 6.12f, 2.19f), Out = new Vec3(0, 0, -1), FloorY = 4.35f },   // reject if closer than 9 m
                new WindowInfo { Pos = new Vec3(30f, 6.12f, 2.19f), Out = new Vec3(0, 0, -1), FloorY = 0.6f },    // different floor
                new WindowInfo { Pos = new Vec3(2f, 6.12f, 2.19f), Out = new Vec3(0, 0, -1), FloorY = 4.35f },    // reject if s ≤ 4
                new WindowInfo { Pos = new Vec3(36f, 6.12f, 20f), Out = new Vec3(0, 0, 1), FloorY = 4.35f },      // more than 5 m from the route
                new WindowInfo { Pos = new Vec3(32f, 6.12f, 2.19f), Out = new Vec3(0, 0, -1), FloorY = 4.35f },
            };
            Assert.Equal(2, r.L.FindWindows(wins));
            Assert.Equal(new[] { 20.0, 32.0 }, r.L.Stops.Select(s => s.S).ToArray());
        }

        [Fact]
        public void Without_a_gun_or_targets_it_never_stops_at_windows()
        {
            var noGun = new Rig(new FakeRandom(0f), withGun: false);
            noGun.Threats.All.Add(new FakeThreat { Position = new Vec3(20, 0, -10) });
            noGun.L.WindowChance = 1f;
            noGun.L.FindWindows(OneWindow(new FakeGlass()));
            noGun.L.Go();
            for (int i = 0; i < 60 * 12; i++) { noGun.L.Tick(Dt); noGun.P.Position = noGun.L.Sample(Math.Max(0, noGun.L.S - 4)); }
            Assert.NotEqual(LeaderState.Window, noGun.L.State);

            var noTarget = new Rig(new FakeRandom(0f));
            noTarget.L.WindowChance = 1f;
            noTarget.Threats.All.Add(new FakeThreat { Position = new Vec3(20, 0, 10), Alive = true });      // wrong side
            noTarget.Threats.All.Add(new FakeThreat { Position = new Vec3(20, 0, -10), Alive = false });    // dead
            noTarget.Threats.All.Add(new FakeThreat { Position = new Vec3(20, 0, -100) });                  // farther than 80 m
            noTarget.L.FindWindows(OneWindow(new FakeGlass()));
            noTarget.L.Go();
            int stops = 0;
            noTarget.L.StoppedAtWindow += _ => stops++;
            for (int i = 0; i < 60 * 12; i++) { noTarget.L.Tick(Dt); noTarget.P.Position = noTarget.L.Sample(Math.Max(0, noTarget.L.S - 4)); }
            Assert.Equal(0, stops);
        }

        [Fact]
        public void Window_stop_breaks_the_glass_fires_and_goes_back_to_running()
        {
            var rng = new FakeRandom(0.2f);                           // 0,2 < window_chance 0,55
            var r = new Rig(rng);
            r.Threats.All.Add(new FakeThreat { Position = new Vec3(20, 0, -10) });
            var glass = new FakeGlass();
            r.L.FindWindows(OneWindow(glass));
            r.L.WindowTimeMin = 2.4f; r.L.WindowTimeMax = 2.4f;
            r.Gun.HasTarget = true;
            r.L.Go();
            var phases = new List<WindowPhase>();
            WindowStop stop = null;
            r.L.StoppedAtWindow += st => stop = st;
            bool sawWindow = false;
            for (int i = 0; i < 60 * 20 && r.L.State != LeaderState.Done; i++)
            {
                r.L.Tick(Dt);
                r.P.Position = r.L.Sample(Math.Max(0, r.L.S - 4));
                if (r.L.State == LeaderState.Window)
                {
                    sawWindow = true;
                    var ph = r.L.Stops[r.L.CurrentStop].Phase;
                    if (phases.Count == 0 || phases[phases.Count - 1] != ph) phases.Add(ph);
                    Assert.True(r.Y.YawLock);
                    Assert.Equal(new[] { "swat", "police", "heli" }, r.Gun.Groups);
                    Assert.False(r.Gun.NeedsLos);
                    Assert.Equal(0.45f, r.Gun.PauseScale);
                }
            }
            Assert.True(sawWindow);
            Assert.NotNull(stop);
            Assert.Equal(new[] { WindowPhase.Approach, WindowPhase.HopUp, WindowPhase.Fire, WindowPhase.HopDown }, phases);
            Assert.True(glass.Broken);
            Assert.Equal(new Vec3(0, 0, -4), glass.Impulse);          // out · 4
            Assert.Equal(new[] { "swat", "police" }, r.Gun.Groups);   // restore the original targets after leaving the window
            Assert.True(r.Gun.NeedsLos); Assert.Equal(1f, r.Gun.PauseScale); Assert.False(r.Gun.BodyTurn);
            Assert.True(r.Gun.Lowered > 0);
            Assert.Equal(LeaderState.Done, r.L.State);
            // sill 0.8 m above the floor, so the jump point is at window height
            Assert.Equal(6.12f - 1.94f * 0.5f + 0.05f, stop.SillPt.Y, 3);
        }

        [Fact]
        public void Does_not_break_already_broken_glass_and_dice_come_first()
        {
            // roll before checking for a target. A failed roll skips both the check and the stop.
            var rng = new FakeRandom(0.9f);                           // 0,9 ≥ 0,55
            var r = new Rig(rng);
            r.Threats.All.Add(new FakeThreat { Position = new Vec3(20, 0, -10) });
            r.L.FindWindows(OneWindow(new FakeGlass()));
            r.L.Go();
            for (int i = 0; i < 60 * 12; i++) { r.L.Tick(Dt); r.P.Position = r.L.Sample(Math.Max(0, r.L.S - 4)); }
            Assert.NotEqual(LeaderState.Window, r.L.State);
            Assert.True(r.L.Stops[0].Used);                           // window marked as used
        }

        // ---------------------------------------------------------------- route

        [Fact]
        public void Corridor_path_points_in_both_directions()
        {
            var east = YarikLeader.CorridorPath(4.35f, new Vec3(-19.45f, 4.35f, -1.65f), 0f);
            Assert.Equal(new Vec3(-19.45f, 4.35f, -1.65f), east[0]);
            Assert.Equal(new Vec3(-19.45f, 4.35f, 2.0f), east[1]);
            Assert.Equal(3.5f, east[2].Z);
            Assert.Equal(0f, east[east.Count - 1].X);
            var west = YarikLeader.CorridorPath(4.35f, new Vec3(-19.45f, 4.35f, -1.65f), -30f);
            Assert.True(west[west.Count - 1].X == -30f && west[3].X < west[2].X);
        }

        [Fact]
        public void Sample_clamps_and_tangent_points_along_the_route()
        {
            var r = new Rig();
            Assert.Equal(Straight[1], r.L.Sample(1000));
            Assert.Equal(Straight[0], r.L.Sample(-5));
            Assert.Equal(new Vec3(1, 0, 0), r.L.Tangent(10));
            Assert.Equal(40.0, r.L.Length);
        }
    }
}
