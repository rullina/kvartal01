using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using System.Text.Json;
using Xunit;

namespace Kvartal.Doors.Tests
{
    /// <summary>Check against Godot's door_leaf.gd and door_use.gd using the tests/door_open.gd scenario.</summary>
    public class DoorLeafTests
    {
        const double Dt = 1.0 / 60.0;

        [Fact]
        public void OpenAngleIs105Degrees()
        {
            V.Near(V.Doc.GetProperty("open_angle").GetDouble(), DoorLeaf.OpenAngle, "OPEN_ANGLE", 1e-12);
        }

        [Fact]
        public void MakeMatchesGodot()
        {
            foreach (JsonElement c in V.Doc.GetProperty("make").EnumerateArray())
            {
                var l = DoorLeaf.Make(V.Vec(c.GetProperty("pos")), V.Basis(c.GetProperty("basis")), c.GetProperty("w").GetDouble(), c.GetProperty("h").GetDouble());
                V.Near(c.GetProperty("width").GetDouble(), l.Width, "width", 1e-12);
                V.Near(c.GetProperty("height").GetDouble(), l.Height, "height", 1e-12);
                V.NearVec(c.GetProperty("hinge"), l.Hinge, "hinge");
                V.NearXf(c.GetProperty("closed"), l.ClosedXf, "closed_xf");
            }
        }

        static void CheckFrame(JsonElement f, DoorLeaf l, string ctx)
        {
            V.Near(f[0].GetDouble(), l.Angle, ctx + " angle", 1e-9);
            Assert.True(f[1].GetInt32() == l.CollisionLayer, ctx + " layer: expected " + f[1].GetInt32() + ", got " + l.CollisionLayer);
            Assert.True(f[2].GetBoolean() == l.IsOpen, ctx + " is_open");
            Assert.True(f[3].GetBoolean() == l.IsMoving, ctx + " is_moving");
            V.Near(f[4].GetDouble(), l.Progress, ctx + " t", 1e-9);
            V.Near(f[5].GetDouble(), l.Duration, ctx + " dur", 1e-9);
            V.Near(f[6].GetDouble(), l.Target, ctx + " target", 1e-12);
        }

        [Fact]
        public void MotionMatchesGodot()
        {
            JsonElement run = V.Doc.GetProperty("motion")[0];
            var l = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            var host = new Host();
            var players = new List<Vec3>();
            var frames = run.GetProperty("frames");
            int idx = 0;
            var results = new List<bool>();
            foreach (JsonElement op in run.GetProperty("script").EnumerateArray())
            {
                string name = op[0].GetString();
                if (name == "toggle")
                    l.Toggle(V.Vec(op[1]), host);
                else if (name == "open_for")
                    results.Add(l.OpenFor(V.Vec(op[1]), host));
                else if (name == "player")
                {
                    players.Clear();
                    players.Add(V.Vec(op[1]));
                }
                int n = op[2].GetInt32();
                for (int i = 0; i < n; i++)
                {
                    l.PhysicsStep(Dt, players, host);
                    CheckFrame(frames[idx], l, "frame " + idx);
                    idx++;
                }
            }
            Assert.Equal(frames.GetArrayLength(), idx);
            JsonElement of = run.GetProperty("open_for");
            for (int i = 0; i < results.Count; i++)
                Assert.Equal(of[i].GetBoolean(), results[i]);
            V.NearXf(run.GetProperty("final"), l.GlobalTransform, "final transform");
        }

        [Fact]
        public void SwingAndNowMatchGodot()
        {
            JsonElement all = V.Doc.GetProperty("swing");
            JsonElement sw = all[0];
            var l = DoorLeaf.Make(new Vec3(3f, 4.35f, -2f), Basis3.AroundY(Math.PI / 2), 1.2, 2.3);
            var host = new Host();
            var none = new List<Vec3>();
            Vec3 from = V.Vec(sw.GetProperty("from"));
            JsonElement frames = sw.GetProperty("frames");
            l.Toggle(from, host);
            int idx = 0;
            for (int i = 0; i < 20; i++) { l.PhysicsStep(Dt, none, host); CheckFrame(frames[idx], l, "swing frame " + idx); idx++; }
            l.Toggle(from, host);
            V.Near(sw.GetProperty("durs")[0].GetDouble(), l.Duration, "time to close from halfway open", 1e-9);
            for (int i = 0; i < 60; i++) { l.PhysicsStep(Dt, none, host); CheckFrame(frames[idx], l, "swing frame " + idx); idx++; }

            JsonElement now = all[1].GetProperty("frames");
            l.OpenNow(from);
            CheckFrame(now[0], l, "open_now");
            V.NearXf(now[1][0], l.GlobalTransform, "open_now transform");
            l.CloseNow();
            CheckFrame(now[2], l, "close_now");
            V.NearXf(now[3][0], l.GlobalTransform, "close_now transform");
            l.OpenNow(new Vec3(1f, 5f, -2f));
            CheckFrame(now[4], l, "open_now from the other side");
            V.NearXf(now[5][0], l.GlobalTransform, "open_now 2 transform");
        }

        [Fact]
        public void WalkerAheadMatchesGodot()
        {
            var closed = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            var opened = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            opened.OpenNow(new Vec3(0f, 1f, 2f));
            int trues = 0, n = 0;
            foreach (JsonElement c in V.Doc.GetProperty("walker_ahead").EnumerateArray())
            {
                DoorLeaf l = c[0].GetBoolean() ? opened : closed;
                Vec3 pos = new Vec3((float)c[1].GetDouble(), (float)c[2].GetDouble(), (float)c[3].GetDouble());
                bool got = l.WalkerAhead(pos, V.Vec(c[4]), 1.15);
                Assert.True(c[5].GetBoolean() == got, "walker_ahead #" + n + " (open " + c[0].GetBoolean() + ", " + pos.X + "," + pos.Y + "," + pos.Z + ")");
                if (got) trues++;
                n++;
            }
            Assert.True(trues > 50 && trues < n - 50, "grid contains both true and false: " + trues + " of " + n);
        }

        [Fact]
        public void BulletsAndKnockOutMatchGodot()
        {
            JsonElement all = V.Doc.GetProperty("bullets");
            var rng = new GdRandom(77UL);
            var host = new Host { Burner = rng };
            var l = DoorLeaf.Make(new Vec3(1f, 0f, 1f), Basis3.AroundY(0.7), 1.0, 2.15);
            KnockResult knock = default(KnockResult);
            int i = 0;
            Vec3 vel = new Vec3(0.3f, 0.1f, -1.0f).Normalized() * 400.0f;
            foreach (JsonElement s in all[0].GetProperty("steps").EnumerateArray())
            {
                Assert.False(l.BulletHit(30.0, new Vec3(1f, 1f, 1f), vel, host, rng, out knock));
                V.Near(s[0].GetDouble(), l.Hp, "HP after hit " + i, 1e-12);
                Assert.Equal(s[1].GetBoolean(), l.Knocked);
                i++;
            }
            Assert.True(l.Knocked);
            V.NearVec(all[0].GetProperty("linear"), knock.LinearVelocity, "linear velocity of detached door");
            V.NearVec(all[0].GetProperty("angular"), knock.AngularVelocity, "angular velocity of detached door");
            Assert.True(host.ChipCount >= 6 * 6 + 24, "splinters on every hit and on detachment");
            Assert.Contains("fence@2", host.Sounds);
            // Ignore bullets once the door is off its hinges.
            double hp = l.Hp;
            l.BulletHit(30.0, new Vec3(1f, 1f, 1f), vel, host, rng, out knock);
            Assert.Equal(hp, l.Hp);
            // With no direction specified, the detached door flies along the wall normal (basis −Z).
            var rng2 = new GdRandom(5UL);
            var l2 = DoorLeaf.Make(Vec3.Zero, Basis3.AroundY(1.1), 1.0, 2.15);
            KnockResult k2 = l2.KnockOut(Vec3.Zero, host, rng2);
            V.NearVec(all[1].GetProperty("linear"), k2.LinearVelocity, "linear velocity for a normal impact");
            V.NearVec(all[1].GetProperty("angular"), k2.AngularVelocity, "angular velocity for a normal impact");
            Assert.True(l2.Knocked);
            // A detached door cannot open.
            l2.Toggle(new Vec3(0f, 1f, 2f), host);
            Assert.False(l2.IsOpen);
        }

        sealed class Actor
        {
            public int Id; public Vec3 Pos; public string State = "move"; public bool Frozen = false;
        }

        [Fact]
        public void DoorUseMatchesGodot()
        {
            JsonElement steps = V.Doc.GetProperty("use")[0].GetProperty("steps");
            var leaf1 = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            var leaf2 = DoorLeaf.Make(new Vec3(6f, 0f, 0f), Basis3.Identity, 1.0, 2.15);
            var leaves = new List<DoorLeaf> { leaf1, leaf2 };
            var use = new DoorUse();
            var host = new Host();
            var mover = new Actor { Id = 1, Pos = new Vec3(0f, 0f, 2.6f) };
            var standing = new Actor { Id = 2, Pos = new Vec3(6f, 0f, 0.6f) };
            var fast = new Actor { Id = 3, Pos = new Vec3(30f, 0f, 30f) };
            var dead = new Actor { Id = 4, Pos = new Vec3(6f, 0f, 2.6f), State = "down" };
            var all = new[] { mover, standing, fast, dead };
            int i = 0;
            foreach (JsonElement s in steps.EnumerateArray())
            {
                mover.Pos = new Vec3(mover.Pos.X, mover.Pos.Y, mover.Pos.Z - 0.174f);
                fast.Pos = new Vec3(fast.Pos.X, fast.Pos.Y, fast.Pos.Z - 3.0f);
                if (i > 3 && i < 10)
                    dead.Pos = new Vec3(dead.Pos.X, dead.Pos.Y, dead.Pos.Z - 0.174f);
                var walkers = new List<Walker>();
                foreach (Actor a in all)
                    if (DoorUse.IsWalking(true, a.State, a.Frozen))
                        walkers.Add(new Walker { Id = a.Id, Position = a.Pos });
                use.Scan(0.12, walkers, leaves, host);
                string ctx = "check " + i++;
                V.Near(s.GetProperty("mover_z").GetDouble(), mover.Pos.Z, ctx + " z", 1e-6);
                Assert.True(s.GetProperty("opened").GetInt32() == use.OpenedByNpc, ctx + " opened_by_npc");
                Assert.True(s.GetProperty("leaf1")[0].GetBoolean() == leaf1.IsOpen, ctx + " leaf1");
                Assert.True(s.GetProperty("leaf2")[0].GetBoolean() == leaf2.IsOpen, ctx + " leaf2");
            }
            Assert.Equal(1, use.OpenedByNpc);
        }

        [Fact]
        public void PromptAndWalkingFilter()
        {
            Assert.Equal("E — открыть дверь", DoorUse.Prompt("E", false));
            Assert.Equal("E — закрыть дверь", DoorUse.Prompt("E", true));
            Assert.False(DoorUse.IsWalking(true, "down", false));
            Assert.False(DoorUse.IsWalking(true, "rising", false));
            Assert.False(DoorUse.IsWalking(false, "move", false));
            Assert.False(DoorUse.IsWalking(true, "move", true));
            Assert.True(DoorUse.IsWalking(true, "move", false));
        }

        [Fact]
        public void InteractTogglesTargetFromPlayer()
        {
            var l = DoorLeaf.Make(Vec3.Zero, Basis3.Identity, 1.0, 2.15);
            var host = new Host();
            Assert.False(DoorUse.Interact(null, Vec3.Zero, host));
            Assert.True(DoorUse.Interact(l, new Vec3(0f, 1f, 2f), host));
            Assert.True(l.IsOpen);
            Assert.Contains("door_open@-3", host.Sounds);
        }
    }
}
