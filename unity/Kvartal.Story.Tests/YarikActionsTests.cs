using Kvartal.Contracts;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kvartal.Story;
using Kvartal.Story.Yarik;
using Xunit;

namespace Kvartal.Story.Tests
{
    /// <summary>Port tests/handover.gd and tests/yarik_school.gd (part 4) using fakes. Also test coroutines.</summary>
    public class CoroutineTests
    {
        [Fact]
        public void Yield_null_waits_one_tick_and_wait_waits_seconds()
        {
            var log = new List<string>();
            IEnumerator Body()
            {
                log.Add("a");
                yield return null;
                log.Add("b");
                yield return new Wait(0.1f);
                log.Add("c");
            }
            var c = new Coroutine(Body());
            c.Tick(0.016f);
            Assert.Equal(new[] { "a" }, log);
            c.Tick(0.016f);
            Assert.Equal(new[] { "a", "b" }, log);
            for (int i = 0; i < 5; i++) c.Tick(0.016f);   // 0.08 s is too soon
            Assert.Equal(2, log.Count);
            c.Tick(0.016f);                                // 0.096
            c.Tick(0.016f);                                // 0.112 is long enough
            Assert.Equal(new[] { "a", "b", "c" }, log);
            Assert.True(c.Done);
        }

        [Fact]
        public void Nested_routine_runs_in_same_tick_and_parent_resumes_after()
        {
            var log = new List<string>();
            IEnumerator Child() { log.Add("c1"); yield return null; log.Add("c2"); }
            IEnumerator Parent() { log.Add("p1"); yield return Child(); log.Add("p2"); }
            var c = new Coroutine(Parent());
            c.Tick(0.1f);
            Assert.Equal(new[] { "p1", "c1" }, log);
            c.Tick(0.1f);
            Assert.Equal(new[] { "p1", "c1", "c2", "p2" }, log);
            Assert.True(c.Done);
        }

        [Fact]
        public void Tween_is_linear_and_ends_exactly_on_target()
        {
            float v = 0f;
            var c = new Coroutine(Tweens.Property(() => v, x => v = x, 1.0f, 0.5f, () => 0.1f));
            c.Tick(0.1f);
            Assert.Equal(0f, v);
            c.Tick(0.1f); Assert.Equal(0.2f, v, 5);
            c.Tick(0.1f); c.Tick(0.1f);
            Assert.Equal(0.6f, v, 5);
            while (!c.Done) c.Tick(0.1f);
            Assert.Equal(1.0f, v);
        }

        [Fact]
        public void Unknown_yield_is_an_error()
        {
            IEnumerator Bad() { yield return 5; }
            Assert.Throws<InvalidOperationException>(() => new Coroutine(Bad()).Tick(0.1f));
        }
    }

    public class YarikActionsTests
    {
        const float Dt = 1f / 60f;

        sealed class Rig
        {
            public FakeYarik Y = new FakeYarik();
            public FakePlayer Player = new FakePlayer { Position = new Vec3(-10f, 4.4f, 3.5f), CameraPosition = new Vec3(-10f, 5.9f, 3.5f) };
            public FakeWorld World = new FakeWorld { Floor = 4.35f };
            public FakeGun Gun = new FakeGun();
            public FakeSfx Sfx = new FakeSfx();
            public YarikActions A;
            public List<string> Done = new List<string>();
            public int Frames;

            public Rig()
            {
                Y.Position = new Vec3(-4f, 4.35f, 3.5f);
                A = new YarikActions(Y, Player, World, Sfx, Gun);
                A.ActionDone += n => Done.Add(n);
            }

            public void Run(float seconds, Action each = null)
            {
                int n = (int)Math.Round(seconds * 60);
                for (int i = 0; i < n; i++) { Frames++; Y.Step = Frames; A.Tick(Dt); each?.Invoke(); }
            }

            public bool RunUntilIdle(float maxSeconds, Action each = null)
            {
                int n = (int)Math.Round(maxSeconds * 60);
                for (int i = 0; i < n && A.Busy != ""; i++) { Frames++; A.Tick(Dt); each?.Invoke(); }
                return A.Busy == "";
            }
        }

        [Fact]
        public void RunTo_arrives_and_reports_done()
        {
            var r = new Rig();
            var target = new Vec3(4f, 4.35f, 3.5f);
            r.A.RunTo(target, 5.6f);
            Assert.Equal("run_to", r.A.Busy);
            Assert.True(r.RunUntilIdle(4));
            Assert.True(r.Y.Position.DistanceTo(target) <= 0.12f + 1e-3f);
            Assert.Equal(new[] { "run_to" }, r.Done);
            Assert.Equal(0f, r.Y.ExtSpeed);
            // 8 m at 5.6 m/s takes about 1.4 s
            Assert.InRange(r.Frames, 80, 95);
        }

        [Fact]
        public void New_action_interrupts_the_previous_one()
        {
            var r = new Rig();
            r.A.RunTo(new Vec3(40f, 4.35f, 3.5f));
            r.Run(0.5f);
            r.A.RunTo(new Vec3(-4f, 4.35f, 8f));
            Assert.True(r.RunUntilIdle(6));
            Assert.Equal(new[] { "run_to" }, r.Done);           // the first action is still running
            Assert.True(r.Y.Position.X < 0f);
        }

        [Fact]
        public void Cancel_stops_everything_and_resets_poses()
        {
            var r = new Rig();
            r.A.CoverBehind(new FakeCover { Position = new Vec3(0f, 4.35f, 3.5f) }, new Vec3(10f, 4.35f, 3.5f), 4.0f);
            r.Run(2.0f);
            Assert.True(r.Y.Crouch > 0.5f);
            r.Y.PoseLK = 0.7f; r.Y.YawLock = true; r.Y.ExtSpeed = 3f;
            r.A.Cancel();
            Assert.Equal("", r.A.Busy);
            Assert.Equal(0f, r.Y.Crouch); Assert.Equal(0f, r.Y.PoseLK); Assert.Equal(0f, r.Y.PoseRK);
            Assert.False(r.Y.YawLock); Assert.Equal(0f, r.Y.ExtSpeed);
            var pos = r.Y.Position;
            r.Run(1.0f);
            Assert.Equal(pos, r.Y.Position);                    // the coroutine does not resume
            Assert.Empty(r.Done);
        }

        [Fact]
        public void HandOver_carries_the_prop_then_grants_and_hides_it()
        {
            var r = new Rig();
            var prop = new FakeProp { Position = new Vec3(-20f, 9.4f, -4.5f) };
            int granted = 0;
            var order = new List<string>();
            r.A.Handed += n => order.Add("handed:" + n);
            r.A.ActionDone += n => order.Add("done:" + n);
            bool seenInHand = false;
            r.A.HandOver(prop, "rifle", () => { granted++; order.Add("grant"); });
            Assert.Equal(1, prop.Attached);
            Assert.True(prop.Visible);
            Assert.Equal(YarikActions.CarryTransform(), prop.Carry);
            Assert.True(r.RunUntilIdle(15, () => { if (prop.Visible && prop.Attached == 1 && r.A.Busy != "") seenInHand = true; }));
            Assert.True(seenInHand);                              // rifle visible in the wing
            Assert.Equal(1, granted);
            Assert.False(prop.Visible);                           // item disappeared after handover
            Assert.Equal(new[] { "grant", "handed:rifle", "done:hand_over" }, order);
            Assert.Equal(0f, r.Y.PoseLK);                        // wing lowered
            // player received the item in reasonable time (handover.gd waits up to 15 s)
            Assert.True(r.Frames < 60 * 12, "frames elapsed: " + r.Frames);
            // exactly one «Держи!» line with the original Godot text and no voice recording
            Assert.Single(r.Y.Says);
            Assert.Equal(("", "Держи!", 1.0f), (r.Y.Says[0].voice, r.Y.Says[0].text, r.Y.Says[0].sec));
            // stopped 1.1 m from the player
            Assert.InRange(r.Y.Position.WithY(0).DistanceTo(r.Player.Position.WithY(0)), 1.0f, 1.2f);
            // item reached the player's camera
            Assert.True(prop.Position.DistanceTo(r.Player.CameraPosition + new Vec3(0, -0.25f, 0)) < 1e-4f);
        }

        [Fact]
        public void HandOver_stays_silent_when_yarik_is_already_talking()
        {
            var r = new Rig();
            r.Y.Talking = 99f;
            r.A.HandOver(new FakeProp(), "rifle");
            Assert.True(r.RunUntilIdle(15));
            Assert.Empty(r.Y.Says);
        }

        [Fact]
        public void OpenHatch_opens_the_lid_after_pulling_with_both_wings()
        {
            var r = new Rig();
            var hatch = new FakeHatch();
            r.Y.Position = hatch.TopPoint + new Vec3(-1.5f, 0f, -3f);
            r.A.OpenHatch(hatch);
            float maxL = 0, maxR = 0;
            Assert.True(r.RunUntilIdle(8, () => { maxL = Math.Max(maxL, r.Y.PoseLK); maxR = Math.Max(maxR, r.Y.PoseRK); }));
            Assert.True(hatch.IsOpen);
            Assert.Equal(new[] { 0.9f }, hatch.Opens);
            Assert.Equal(1f, maxL); Assert.Equal(1f, maxR);
            Assert.Equal(0f, r.Y.PoseLK);
            Assert.Equal(new[] { "open_hatch" }, r.Done);
            Assert.False(r.Gun.Enabled);
        }

        [Fact]
        public void CoverBehindHatch_crouches_behind_the_lid_and_then_stands_up()
        {
            var r = new Rig();
            var hatch = new FakeHatch();
            r.Y.Position = hatch.TopPoint;
            r.A.CoverBehindHatch(hatch, hatch.LidPivotPosition + new Vec3(10f, 3f, 0f), 2.5f);
            Assert.Equal(1, hatch.Installs);
            Assert.True(hatch.IsOpen);
            Assert.Equal(new[] { 0.6f }, hatch.Opens);            // first opens the lid if closed
            r.Run(2.0f);
            Assert.True(r.Y.Crouch > 0.5f, "crouch behind lid: " + r.Y.Crouch);
            Assert.Equal(YarikActions.LidCoverPoint(hatch).X, r.Y.Position.X, 1);
            Assert.True(r.RunUntilIdle(6));
            Assert.Equal(0f, r.Y.Crouch);
            Assert.Equal(new[] { "cover_hatch" }, r.Done);
        }

        [Fact]
        public void DescendHatch_follows_the_path_and_lands_on_the_second_floor()
        {
            var r = new Rig();
            var hatch = new FakeHatch();
            r.A.DescendHatch(hatch, 1.46f);
            Assert.Equal(hatch.Path[0], r.Y.Position);
            Assert.True(r.RunUntilIdle(8));
            Assert.Equal(hatch.Path[hatch.Path.Count - 1], r.Y.Position);
            Assert.True(Math.Abs(r.Y.Position.Y - 4.35f) < 0.4f);
            // duration close to the requested value
            Assert.InRange(r.Frames, (int)(1.46f * 60) - 3, (int)(1.46f * 60) + 3);
            Assert.Equal(new[] { "descend" }, r.Done);
        }

        [Fact]
        public void PushDesk_moves_the_desk_the_requested_distance()
        {
            var r = new Rig();
            var desk = new FakeDesk { Position = new Vec3(-4f, 4.35f, 5.0f) };
            var start = desk.Position;
            var dir = new Vec3(0, 0, -1);
            r.Y.Position = start + new Vec3(0, 0, 1.6f);
            r.A.PushDesk(desk, dir, 1.0f);
            Assert.True(r.RunUntilIdle(12, () => desk.Step(Dt)));
            float moved = (desk.Position - start).Dot(dir);
            Assert.True(moved > 0.6f, "distance moved: " + moved);
            Assert.False(desk.Frozen);                            // unfrozen
            Assert.Equal(Vec3.Zero, desk.LinearVelocity);
            Assert.Equal(new[] { "push_desk" }, r.Done);
            Assert.NotEmpty(r.Sfx.Played);                        // desk creak
        }

        [Fact]
        public void PushDesk_gives_up_when_the_desk_hits_a_wall()
        {
            var r = new Rig();
            var desk = new FakeDesk { Position = new Vec3(-4f, 4.35f, 5.0f), WallZ = 4.9f };
            r.Y.Position = desk.Position + new Vec3(0, 0, 1.6f);
            r.A.PushDesk(desk, new Vec3(0, 0, -1), 1.5f);
            Assert.True(r.RunUntilIdle(12, () => desk.Step(Dt)));
            Assert.True(r.Frames < 60 * 8, "frames to stall and leave: " + r.Frames);   // each stall lasts 1.5 s instead of 10 s
            Assert.Equal(new[] { "push_desk" }, r.Done);
        }

        [Fact]
        public void CoverBehind_squats_on_the_far_side_and_shoots_when_there_is_a_target()
        {
            var r = new Rig();
            var cover = new FakeCover { Position = new Vec3(0f, 4.35f, 3.5f) };
            var threat = new Vec3(10f, 4.35f, 3.5f);
            r.Gun.Enabled = false;
            r.A.CoverBehind(cover, threat, 4.0f, true);
            Assert.False(r.Gun.Enabled);                           // pistol inactive while running to cover
            r.Run(1.5f);
            Assert.True(r.Gun.Enabled);
            Assert.True(r.Gun.BodyTurn);
            Assert.InRange(r.Y.Position.X, -0.75f, -0.65f);        // on the side away from the threat, radius 0.7
            Assert.Equal(0.85f, r.Y.Crouch, 2);                    // crouched with no target
            r.Gun.HasTarget = true;
            r.Run(0.1f);                                           // t falls in the first second of the 3.2 s cycle, so Yarik pops up
            Assert.True(r.Y.Crouch < 0.85f);
            r.Gun.HasTarget = false;
            Assert.True(r.RunUntilIdle(6));
            Assert.Equal(0f, r.Y.Crouch);
            Assert.True(r.Gun.Lowered > 0);
        }

        [Fact]
        public void Lead_needs_a_leader_and_takes_over_the_job()
        {
            var r = new Rig();
            Assert.Throws<InvalidOperationException>(() => r.A.Lead(new[] { new Vec3(0, 0, 0), new Vec3(5, 0, 0) }));
            var leader = new YarikLeader(r.Y, r.Player, r.World, new FakeRandom(), r.Gun, new FakeThreats());
            r.A.Leader = leader;
            r.Gun.Enabled = false;
            r.A.Lead(new[] { new Vec3(0, 4.35f, 0), new Vec3(10, 4.35f, 0) });
            Assert.Equal("lead", r.A.Busy);
            Assert.Equal(LeaderState.Run, leader.State);
            Assert.True(r.Gun.Enabled);
            // the next action stops the leader
            r.A.RunTo(new Vec3(-4f, 4.35f, 3.5f));
            Assert.Equal(LeaderState.Idle, leader.State);
        }

        [Fact]
        public void Flinch_ducks_the_leader_and_crouches_then_stands()
        {
            var r = new Rig();
            var leader = new YarikLeader(r.Y, r.Player, r.World, new FakeRandom(), r.Gun, new FakeThreats());
            r.A.Leader = leader;
            leader.SetPath(new[] { new Vec3(0, 4.35f, 0), new Vec3(30, 4.35f, 0) });
            r.A.Flinch(0.8f);
            float max = 0;
            r.Run(2.0f, () => max = Math.Max(max, r.Y.Crouch));
            Assert.Equal(0.7f, max, 3);
            Assert.Equal(0f, r.Y.Crouch);
            Assert.Equal("", r.A.Busy);                            // flinch leaves the busy flag clear
        }

        [Fact]
        public void Carry_transform_default_has_barrel_basis()
        {
            var t = YarikActions.CarryTransform();
            // Euler(−π/2, 0, π) basis with X → −X, Y → +Z, Z → +Y and origin = −(B · grip)
            Assert.Equal(-1f, t[3], 5); Assert.Equal(1f, t[8], 5); Assert.Equal(1f, t[10], 5);
            Assert.Equal(0.3f, t[1], 5);
        }
    }

    public class LidShieldTests
    {
        [Fact]
        public void Bullets_make_the_lid_shake_and_settle_back()
        {
            var lid = new FakeLid { RotationZ = 1.83f };
            var sfx = new FakeSfx();
            var shield = new LidShield(lid, sfx, Vec3.Zero);
            int struck = 0;
            shield.Struck += _ => struck++;
            Assert.False(shield.BulletHit(new BulletHitInfo { Position = new Vec3(1, 9, 0) }));   // Ballistics draws the hole
            Assert.False(shield.BulletHit(new BulletHitInfo { Position = new Vec3(1, 9, 0) }));
            Assert.Equal(2, shield.Hits); Assert.Equal(2, struck); Assert.Equal(2, sfx.Played.Count);
            Assert.Equal(1.6f, shield.Kick, 3);                                    // cap at 1.6
            float maxDev = 0;
            for (int i = 0; i < 120; i++)
            {
                shield.Tick(1f / 60f, i * 16.6667);
                maxDev = Math.Max(maxDev, Math.Abs(lid.RotationZ - 1.83f));
            }
            Assert.True(maxDev > 0.01f && maxDev <= 0.025f * 1.6f + 1e-4f);
            Assert.Equal(1.83f, lid.RotationZ);                                    // returned to the initial position
            Assert.Equal(0f, shield.Kick);
        }
    }
}
