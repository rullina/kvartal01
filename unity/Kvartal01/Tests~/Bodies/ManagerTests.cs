using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Kvartal.Actors.Bodies.Tests
{
    /// <summary>Test rig with decaying body velocities, a shared manager time step and pose snapshots on the next frame.</summary>
    public sealed class Harness
    {
        public const double Dt = 1.0 / 60.0;
        public readonly FakeWorld World = new FakeWorld();
        public readonly BodyManager Manager;
        public readonly List<FakeActor> Actors = new List<FakeActor>();
        /// <summary>Drag controls how fast velocity decays per second. Lower values prolong sliding.</summary>
        public double Decay = 3.0;

        public Harness(BodySettings settings = null)
        {
            Manager = new BodyManager(World, settings);
        }

        public FakeActor Die(string name, Vector3 at, Vector3 velocity)
        {
            var a = new FakeActor(name, at);
            a.Set(velocity);
            Actors.Add(a);
            Manager.Track(a);
            return a;
        }

        public void Run(double seconds)
        {
            int n = (int)Math.Round(seconds / Dt);
            for (int i = 0; i < n; i++) Step();
        }

        public void Step()
        {
            foreach (var a in Actors)
            {
                if (!a.Valid || a.Frozen || !a.Simulating) continue;
                foreach (var b in a.BoneList)
                {
                    b.LinearVelocity *= (float)Math.Exp(-Decay * Dt);
                    b.AngularVelocity *= (float)Math.Exp(-Decay * Dt);
                    b.Position += b.LinearVelocity * (float)Dt;
                    b.Sleeping = b.LinearVelocity.Length() < 0.03f && b.AngularVelocity.Length() < 0.03f;
                }
            }
            Manager.Tick(Dt);
            // After the simulator updates the skeleton, send the pose to bodies awaiting freeze.
            foreach (var a in Actors)
                if (Manager.Entries.TryGetValue(a, out var e) && e.Freezer.Armed) Manager.OnSkeletonUpdated(a, "pose:" + a.Name);
        }
    }

    public static class ManagerTests
    {
        public static void Run(TestContext t)
        {
            Calm(t);
            Pressure(t);
            Pile(t);
            MidAir(t);
            Waking(t);
            Blast(t);
            Culling(t);
            Room(t);
            Clamp(t);
            Debris(t);
            Collisions(t);
        }

        static void Calm(TestContext t)
        {
            // A resting body freezes at or shortly after 0.9 s. Apply the pose and make the bones kinematic.
            var h = new Harness();
            var a = h.Die("calm", Vector3.Zero, Vector3.Zero);
            a.Set(Vector3.Zero, true);
            h.Run(0.8);
            t.Check(!a.Frozen, "calm: not frozen before min_age 0.9 s");
            h.Run(0.6);
            t.Check(a.Frozen && h.Manager.IsFrozen(a), "calm: frozen after min_age and calm_time");
            t.Check(!a.Simulating && !a.PoseEffects && a.SkeletonManual && (string)a.AppliedPose == "pose:calm", "calm: simulation off, pose applied, skeleton manual");
            t.Check(a.BoneList.All(b => b.Layer == BodyManager.Layer && b.Mask == BodyManager.Layer), "calm: frozen bones collide only with corpses");
            var s = h.Manager.Stats();
            t.Check(s.active == 0 && s.frozen == 1 && s.freezeDevMm < 1.0, "calm: counters and pose accuracy");

            // A sliding body waits for its 1 m/s speed to decay before freezing.
            var h2 = new Harness { Decay = 0.5 };
            var b = h2.Die("slide", Vector3.Zero, new Vector3(0, 0, -2));
            h2.Run(2.0);
            t.Check(!b.Frozen, "calm: moving body is not frozen");
            h2.Run(20.0);
            t.Check(b.Frozen, "calm: slow body freezes eventually (max_age or calm)");
        }

        static void Pressure(TestContext t)
        {
            // When many die at once, freeze the oldest bodies above the active limit before they settle.
            var h = new Harness { Decay = 0.05 };
            var actors = new List<FakeActor>();
            for (int i = 0; i < 30; i++) actors.Add(h.Die("p" + i, new Vector3(i, 0, 0), new Vector3(0, 0, -1.2f)));
            t.Check(h.Manager.ActiveN == 30 && h.Manager.PeakActive == 30, "pressure: 30 corpses tracked as active");
            h.Run(2.0);
            int frozen = actors.Count(a => a.Frozen);
            t.Check(frozen > 0, "pressure: over the limit the oldest freeze while still moving (" + frozen + ")");
            t.Check(actors[0].Frozen && !actors[29].Frozen, "pressure: oldest first");
            h.Run(12.0);
            t.Check(actors.All(a => a.Frozen), "pressure: everything froze within 14 s");
            t.Check(h.Manager.ActiveN == 0 && h.Manager.FrozenN == 30, "pressure: counters balance");
        }

        static void Pile(TestContext t)
        {
            // Like tests/bodies, spawn 60 bodies at 6 per second. Check low active counts, final freeze and pose accuracy.
            var h = new Harness { Decay = 1.4 };
            int spawned = 0;
            double acc = 0;
            int maxActive = 0;
            var rng = new Random(4242);
            for (int tick = 0; tick < 60 * 40; tick++)
            {
                acc += Harness.Dt * 6.0;
                while (acc >= 1.0 && spawned < 60)
                {
                    acc -= 1.0;
                    h.Die("b" + spawned, new Vector3((float)rng.NextDouble() * 2 - 1, 0, -2), new Vector3(0, 0, (float)(-2 - rng.NextDouble() * 3)));
                    spawned++;
                }
                h.Step();
                maxActive = Math.Max(maxActive, h.Manager.ActiveN);
            }
            var s = h.Manager.Stats();
            t.Check(spawned == 60 && s.frozen == 60 && s.active == 0, "pile: 60 corpses all frozen (" + s.frozen + ")");
            t.Check(maxActive <= 30, "pile: active bodies stay bounded (peak " + maxActive + ")");
            t.Check(s.peakActive == maxActive, "pile: peak counter matches");
        }

        static void MidAir(TestContext t)
        {
            // Defer freezing while airborne (no pelvis support) for at most 12 s.
            var h = new Harness();
            h.World.Support = false;
            var a = h.Die("fall", new Vector3(0, 7, 0), Vector3.Zero);
            a.Set(Vector3.Zero, true);
            h.Run(5.0);
            t.Check(!a.Frozen, "mid-air: stays active while falling");
            h.Run(9.0);
            t.Check(a.Frozen, "mid-air: freezes after the 12 s guard");
            h.World.Support = true;
            var b = h.Die("landed", Vector3.Zero, Vector3.Zero);
            b.Set(Vector3.Zero, true);
            h.Run(1.6);
            t.Check(b.Frozen, "mid-air: supported body freezes at once");
        }

        static void Waking(TestContext t)
        {
            var h = new Harness();
            var a = h.Die("w", Vector3.Zero, Vector3.Zero);
            a.Set(Vector3.Zero, true);
            h.Run(2.0);
            t.Check(a.Frozen, "wake: precondition frozen");
            // A hit wakes the body, applies impulse to a bone and reactivates the body.
            var bone = a.BoneList[2];
            bool ok = h.Manager.Wake(a, bone, new Vector3(0, 0, -50), bone.Position + new Vector3(0, 0.05f, 0));
            t.Check(ok && !a.Frozen && a.Simulating && !a.SkeletonManual && a.PoseEffects, "wake: bullet wakes a frozen corpse");
            t.Check(bone.Impulses.Count == 1 && bone.Impulses[0].impulse == new Vector3(0, 0, -50), "wake: impulse goes to the hit bone");
            t.Check(a.BoneList.All(b => b.Mask == (BodyManager.WorldMask | BodyManager.Layer) && b.LinearDamp == 0.15 && b.AngularDamp == 2.0), "wake: bones back to full collisions and damping");
            t.Check(h.Manager.WokeN == 1 && h.Manager.ActiveN == 1 && h.Manager.FrozenN == 0, "wake: counters");
            // An active body still receives the impulse without waking.
            bool again = h.Manager.Wake(a, bone, new Vector3(1, 0, 0), bone.Position);
            t.Check(again && bone.Impulses.Count == 2 && h.Manager.WokeN == 1, "wake: active body just gets the push");
            t.Check(!h.Manager.Wake(new FakeActor("x", Vector3.Zero)), "wake: unknown actor refused");
            h.Run(8.0);
            t.Check(a.Frozen, "wake: sleeps again after the hit");

            // Allow at most 6 awake at once unless force is set.
            var h2 = new Harness();
            var corpses = new List<FakeActor>();
            for (int i = 0; i < 10; i++)
            {
                var c = h2.Die("c" + i, new Vector3(i * 2, 0, 0), Vector3.Zero);
                c.Set(Vector3.Zero, true);
                corpses.Add(c);
            }
            h2.Run(2.0);
            t.Check(corpses.All(c => c.Frozen), "wake limit: precondition all frozen");
            int woke = 0;
            foreach (var c in corpses) if (h2.Manager.Wake(c)) woke++;
            t.Check(woke == 6, "wake limit: only wake_max=6 wake at once (" + woke + ")");
            t.Check(h2.Manager.Wake(corpses[9], null, default, default, true) && !corpses[9].Frozen, "wake limit: force overrides");
            var h3 = new Harness(new BodySettings { WakeMax = 0 });
            var z = h3.Die("z", Vector3.Zero, Vector3.Zero);
            z.Set(Vector3.Zero, true);
            h3.Run(2.0);
            t.Check(!h3.Manager.Wake(z) && z.Frozen, "wake limit: 0 means solid bodies");
        }

        static void Blast(TestContext t)
        {
            var h = new Harness();
            var near = h.Die("near", new Vector3(1, 0, 0), Vector3.Zero);
            var far = h.Die("far", new Vector3(30, 0, 0), Vector3.Zero);
            near.Set(Vector3.Zero, true);
            far.Set(Vector3.Zero, true);
            h.Run(2.0);
            t.Check(near.Frozen && far.Frozen, "blast: precondition frozen");
            h.Manager.Blast(new Vector3(0, 0.2f, 0), 4.0, 10.0);
            t.Check(!near.Frozen && far.Frozen, "blast: wakes only corpses in radius");
            var imp = near.BoneList[0].Central;
            t.Check(imp.Count == 1 && far.BoneList[0].Central.Count == 0, "blast: pushes only those in radius");
            // d = √(1²+0.2²), radius 4, mass 5. Impulse magnitude = 10·(1−d/4)·5·0.6, directed outward and up.
            double dd = Math.Sqrt(1.0 + 0.04);
            t.Near(imp[0].Length(), 10.0 * (1.0 - dd / 4.0) * 5.0 * 0.6, 1e-3, "blast: impulse strength falls linearly");
            t.Check(imp[0].X > 0 && imp[0].Y > 0 && Math.Abs(imp[0].Z) < 1e-4, "blast: pushes away and up");
        }

        static void Culling(TestContext t)
        {
            // Above max_corpses, remove the oldest frozen bodies out of view. Keep nearby visible ones.
            var settings = new BodySettings { MaxCorpses = 24 };
            var h = new Harness(settings);
            var cam = new FakeCamera { Eye = new Vector3(0, 5, 0), Forward = new Vector3(0, 0, 1) }; // Facing away from the pile.
            h.World.Camera = cam;
            for (int i = 0; i < 40; i++)
            {
                var a = h.Die("k" + i, new Vector3((i % 8) * 0.5f, 0, -3 - i / 8), Vector3.Zero);
                a.Set(Vector3.Zero, true);
            }
            h.Run(3.0);
            t.Check(h.Manager.Order.Count <= 24 && h.Manager.RemovedN >= 16, "cull: corpse cap " + h.Manager.Order.Count + " kept, " + h.Manager.RemovedN + " removed");
            t.Check(h.Actors[0].Removed && !h.Actors[39].Removed, "cull: oldest go first");
            // Keep the same bodies nearby in view.
            var h2 = new Harness(new BodySettings { MaxCorpses = 24 });
            h2.World.Camera = new FakeCamera { Eye = new Vector3(0, 5, 0), Forward = new Vector3(0, 0, -1) };
            for (int i = 0; i < 40; i++)
            {
                var a = h2.Die("v" + i, new Vector3((i % 8) * 0.5f, 0, -3 - i / 8), Vector3.Zero);
                a.Set(Vector3.Zero, true);
            }
            h2.Run(3.0);
            t.Check(h2.Manager.RemovedN == 0 && h2.Manager.Order.Count == 40, "cull: visible nearby corpses stay");
            // Without a camera, any frozen body can go.
            var h3 = new Harness(new BodySettings { MaxCorpses = 24 });
            for (int i = 0; i < 40; i++) h3.Die("n" + i, new Vector3(i, 0, 0), Vector3.Zero).Set(Vector3.Zero, true);
            h3.Run(3.0);
            t.Check(h3.Manager.Order.Count == 24, "cull: without a camera down to the cap");
        }

        static void Room(TestContext t)
        {
            // make_room raises a ragdoll starting on a pile above the highest corpse, up to 2.5 m. Leave bodies standing on the floor alone.
            var h = new Harness();
            var a = new FakeActor("on-pile", new Vector3(0, 0, 0));
            h.World.Top = (p, self) => p.Y < 0.5f ? 0.4 : (double?)null;
            h.Manager.MakeRoom(a);
            double lowest = a.BoneList.Min(b => b.Position.Y);
            t.Check(h.Manager.MadeRoomN == 1 && lowest >= 0.4 + 0.14 - 1e-4, "room: bones lifted above the pile (lowest " + lowest + ")");
            var floor = new FakeActor("on-floor", Vector3.Zero);
            h.World.Top = (p, self) => null;
            h.Manager.MakeRoom(floor);
            t.Check(h.Manager.MadeRoomN == 1 && floor.BoneList[0].Position.Y == 0f, "room: nothing under the body, nothing lifted");
            var tall = new FakeActor("tall", Vector3.Zero);
            h.World.Top = (p, self) => 9.0;
            h.Manager.MakeRoom(tall);
            t.Near(tall.BoneList[0].Position.Y, 2.5, 1e-4, "room: lift capped at 2.5 m");
            var near = new FakeActor("tiny", Vector3.Zero);
            h.World.Top = (p, self) => p.Y - 0.14 + 0.01;
            h.Manager.MakeRoom(near);
            t.Check(near.BoneList[0].Position.Y == 0f, "room: lift under 2 cm ignored");
        }

        static void Clamp(TestContext t)
        {
            // Cap speed at 45 m/s and 80 rad/s for the first 4 s only to prevent new bodies from flying off.
            var h = new Harness { Decay = 0.0 };
            var a = h.Die("fast", Vector3.Zero, new Vector3(300, 0, 0));
            a.BoneList[0].AngularVelocity = new Vector3(0, 500, 0);
            h.Manager.Tick(Harness.Dt);
            t.Near(a.BoneList[0].LinearVelocity.Length(), 45.0, 1e-3, "clamp: speed limited to 45 m/s");
            t.Near(a.BoneList[0].AngularVelocity.Length(), 80.0, 1e-3, "clamp: spin limited to 80 rad/s");
            var slow = h.Die("ok", Vector3.Zero, new Vector3(10, 0, 0));
            h.Manager.Tick(Harness.Dt);
            t.Check(slow.BoneList[0].LinearVelocity.X == 10f, "clamp: normal speed untouched");
            h.Run(5.0);
            a.BoneList[1].LinearVelocity = new Vector3(300, 0, 0);
            h.Manager.Tick(Harness.Dt);
            t.Check(a.BoneList[1].LinearVelocity.X == 300f || a.Frozen, "clamp: limit ends after 4 s");
        }

        static void Debris(TestContext t)
        {
            // Falling debris wakes a frozen body only above 0.5 m/s downward, never on a slow or sideways impact.
            var h = new Harness();
            var a = h.Die("d", Vector3.Zero, Vector3.Zero);
            a.Set(Vector3.Zero, true);
            h.Run(2.0);
            h.Manager.OnDebrisContact(a, new[] { (0.9, -0.2) });
            h.Run(0.1);
            t.Check(a.Frozen, "debris: slow touch does not wake");
            h.Manager.OnDebrisContact(a, new[] { (-0.5, -4.0) });
            h.Run(0.1);
            t.Check(a.Frozen, "debris: hit from below does not wake");
            h.Manager.OnDebrisContact(a, new[] { (0.9, -3.0) });
            t.Check(a.Frozen, "debris: wake is deferred until the next step");
            h.Manager.Tick(Harness.Dt);
            t.Check(!a.Frozen && h.Manager.WokeN == 1, "debris: falling chunk wakes the body");
            // With wake_max=1, the second body stays asleep (as in bodies_school).
            var h2 = new Harness(new BodySettings { WakeMax = 1 });
            var x = h2.Die("x", Vector3.Zero, Vector3.Zero);
            var y = h2.Die("y", new Vector3(3, 0, 0), Vector3.Zero);
            x.Set(Vector3.Zero, true); y.Set(Vector3.Zero, true);
            h2.Run(2.0);
            h2.Manager.OnDebrisContact(x, new[] { (0.9, -3.0) });
            h2.Manager.OnDebrisContact(y, new[] { (0.9, -3.0) });
            h2.Manager.Tick(Harness.Dt);
            t.Check(h2.Manager.WokeN == 1 && h2.Manager.FrozenN == 1, "debris: wake_max=1 wakes exactly one");
        }

        static void Collisions(TestContext t)
        {
            var h = new Harness();
            var a = h.Die("c", Vector3.Zero, Vector3.Zero);
            t.Check(a.BoneList.All(b => b.Layer == 16 && b.Mask == 21), "collisions: bodies collide with world and corpses");
            t.Check(a.BoneList[0].Ignored.Count == 13 && a.BoneList[13].Ignored.Count == 0, "collisions: own bones ignore each other");
            var off = new Harness(new BodySettings { Enabled = false });
            var b = off.Die("old", Vector3.Zero, Vector3.Zero);
            t.Check(b.BoneList.All(x => x.Layer == 0), "collisions: disabled manager leaves the old behaviour");
            h.Manager.Track(a);
            t.Check(h.Manager.Order.Count == 1, "collisions: tracking twice counts once");
            h.Manager.OnActorGone(a);
            t.Check(h.Manager.Order.Count == 0 && h.Manager.ActiveN == 0, "collisions: gone actor forgotten");
        }
    }
}
