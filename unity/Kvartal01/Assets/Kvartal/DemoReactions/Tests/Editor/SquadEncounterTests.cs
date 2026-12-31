using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoReactions.Tests
{
    public sealed class SquadEncounterTests
    {
        [Test]
        public void DeploymentIsQuietLocalAndRepeatable()
        {
            var yard = new GameObject("Squad fixture").transform;
            yard.SetPositionAndRotation(new Vector3(179, 6, -86), Quaternion.Euler(0, 35, 0));
            int listeners = GameEvents.Bus.SubscriberCount<ShotFired>();
            var sim = new BulletSimulator();
            var health = new PlayerHealth();
            var fire = new Dictionary<SwatActor, Func<Vector3, Vector3, bool>>();
            var move = new Dictionary<SwatActor, Func<Vector3, Vector3, bool>>();
            bool allowed = true;
            D2Encounter encounter = null;

            Transform Marker(string name, Vector3 point)
            {
                var t = new GameObject(name).transform;
                t.SetParent(yard, false);
                t.localPosition = point;
                return t;
            }

            try
            {
                var eye = Marker("Eye", new Vector3(-1.9f, 1.59f, 9.1f));
                Marker("SwatStart", new Vector3(6.9f, 0, 10.15f));
                Marker("Cover", new Vector3(6.78f, 0, 6.86f));
                Marker("Pane", new Vector3(7.55f, .9f, 4)).localRotation = Quaternion.Euler(0, -90, 0);
                Marker("Road", Vector3.down * .1f).gameObject.AddComponent<BoxCollider>().size =
                    new Vector3(16.8f, .2f, 24.8f);
                D2Encounter Install() => D2Encounter.InstallSquad(yard, eye, sim, health, () => allowed,
                    (actor, canFire, canMove) => { fire.Add(actor, canFire); move.Add(actor, canMove); });
                encounter = Install();
                Assert.AreSame(encounter, Install());
                Assert.AreEqual(4, encounter.Officers.Count);
                Assert.AreEqual(4, fire.Count);
                Assert.AreSame(encounter.Officers[0], encounter.Officer);
                Assert.AreEqual(listeners, GameEvents.Bus.SubscriberCount<ShotFired>());
                foreach (var actor in encounter.Officers)
                {
                    Assert.IsFalse(actor.gameObject.activeSelf);
                    Assert.IsFalse(actor.AlertOnSight);
                }

                encounter.AfterExit();
                Physics.SyncTransforms();
                Assert.AreEqual(listeners + 4, GameEvents.Bus.SubscriberCount<ShotFired>());
                var first = encounter.Officer;
                var second = encounter.Officers[1];
                for (int i = 0; i < 4; ++i)
                {
                    var actor = encounter.Officers[i];
                    Assert.IsTrue(actor.gameObject.activeSelf);
                    Assert.IsFalse(actor.Alert);
                    Assert.AreEqual(0, actor.Replies);
                    var segment = actor.GetComponentInChildren<SwatSegment>();
                    foreach (var source in new[] { "police", "swat" })
                        Assert.IsTrue(D2Encounter.BlocksPoliceHit(segment, new BulletHitInfo { Source = source }));
                    Assert.IsFalse(D2Encounter.BlocksPoliceHit(segment, new BulletHitInfo { Source = "rifle" }));
                    if (i == 0) continue;
                    var cover = yard.Find($"Cover {i + 1}");
                    var barrier = cover.Find("Concrete barrier").GetComponent<BoxCollider>();
                    int mask = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
                    var low = cover.position + Vector3.up * .8f;
                    Assert.IsTrue(Physics.Raycast(low, cover.forward, out var hit, 2, mask));
                    Assert.AreSame(barrier, hit.collider);
                    Assert.IsFalse(Physics.Raycast(low + Vector3.up * .7f, cover.forward, 2, mask));
                    for (int j = 0; j < i; ++j)
                    {
                        var other = yard.Find(j == 0 ? "Cover" : $"Cover {j + 1}");
                        Assert.Greater(Vector3.Distance(cover.position, other.position), 2);
                    }
                }

                var from = second.transform.position + Vector3.up * 1.4f - yard.right * 2;
                var to = from + yard.right * 4;
                Assert.IsFalse(fire[first](from, to));
                Assert.IsFalse(move[first](from, to));
                var open = yard.TransformPoint(new Vector3(0, 1.4f, 0));
                Assert.IsFalse(fire[first](open, open + yard.forward), "A clear lane alone cannot authorize a shot.");

                var origin = UnityAxes.ToCore(first.transform.position);
                sim.Fire(origin, Vec3.Zero, 0, 0, 0, "police");
                foreach (var actor in encounter.Officers) Assert.IsFalse(actor.Alert);
                first.HearShot(origin, "rifle");
                Assert.IsTrue(first.Alert);
                var claimed = yard.Find("Cover 2").position;
                Assert.IsFalse(move[first](claimed, claimed), "Keep a teammate's assigned post free.");
                Assert.IsTrue(move[first](claimed - yard.right, claimed + yard.right),
                    "The reservation must not create a wall across a route.");
                for (int i = 1; i < 4; ++i) Assert.IsFalse(encounter.Officers[i].Alert);
                encounter.AfterExit();
                Assert.IsTrue(first.Alert);
                Assert.AreEqual(listeners + 4, GameEvents.Bus.SubscriberCount<ShotFired>());

                // Advance only the sender to the peek. Exercise the same guard that
                // the game invokes after its local sight and scenery checks.
                first.transform.position = yard.Find("Cover").position;
                first.transform.LookAt(eye.position - Vector3.up * 1.59f);
                var wall = Marker("Peer sight blocker", new Vector3(-3.6f, 1.5f, 9));
                wall.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
                wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(.2f, 3, 6);
                Physics.SyncTransforms();
                for (int i = 0; i < 200 && !first.Peeking; ++i) first.Tick(.02f);
                Assert.IsTrue(first.Peeking);
                var direction = first.transform.forward;
                var muzzle = first.transform.position + Vector3.up * 1.45f + direction;
                var goal = muzzle + direction * 6;
                var blocker = second.transform.position + Vector3.up * 1.4f;
                Assert.IsFalse(fire[first](blocker - direction * 2, blocker + direction * 2));
                Assert.IsFalse(second.Alert, "A blocked lane must not report.");
                allowed = false;
                Assert.IsFalse(fire[first](muzzle, goal));
                Assert.IsFalse(second.Alert);
                allowed = true;
                Assert.IsTrue(fire[first](muzzle, goal));
                Assert.IsTrue(second.Alert, "A clear sight report can alert a quiet peer.");
                Assert.IsTrue(Physics.Linecast(second.transform.position + Vector3.up * 1.5f,
                    eye.position, CollisionLayers.ToUnityMask(LayerMasks.WorldOnly)));
                eye.localPosition += Vector3.forward;
                for (int i = 0; i < 160; ++i)
                {
                    Physics.SyncTransforms();
                    second.Tick(.02f);
                }
                Assert.Zero(second.Replies, "A reported clue cannot replace the peer's own sight.");

                sim.Clear();
                encounter.ResetEncounter();
                Assert.AreEqual(listeners, GameEvents.Bus.SubscriberCount<ShotFired>());
                foreach (var actor in encounter.Officers)
                {
                    Assert.IsFalse(actor.gameObject.activeSelf);
                    Assert.IsFalse(actor.Alert);
                }

                // A parked vehicle blocks only its slot. An immediate restart cancels the retry.
                var car = Marker("Blocked start", yard.Find("SwatStart 2").localPosition + Vector3.up);
                car.gameObject.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle);
                car.gameObject.AddComponent<BoxCollider>();
                encounter.AfterExit();
                Assert.IsTrue(first.gameObject.activeSelf);
                Assert.IsFalse(second.gameObject.activeSelf);
                encounter.ResetEncounter();
                Assert.IsFalse(encounter.IsInvoking());
                // Same car at the assigned cover must not suppress a safe start.
                car.localPosition = yard.Find("Cover 2").localPosition + Vector3.up;
                encounter.AfterExit();
                foreach (var actor in encounter.Officers) Assert.IsTrue(actor.gameObject.activeSelf);
            }
            finally
            {
                if (encounter)
                {
                    encounter.ResetEncounter();
                    foreach (var actor in encounter.Officers) actor.Body.Dispose();
                }
                Object.DestroyImmediate(yard.gameObject);
            }
            Assert.AreEqual(listeners, GameEvents.Bus.SubscriberCount<ShotFired>());
        }
    }
}
