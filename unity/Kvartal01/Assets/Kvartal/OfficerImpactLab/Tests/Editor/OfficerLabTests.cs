using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kvartal.OfficerImpactLab.Tests
{
    public sealed class OfficerLabTests
    {
        GameObject host;
        OfficerLabStage stage;
        SimulationMode prior;

        [SetUp]
        public void SetUp()
        {
            prior = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            host = new GameObject("I-13 tests");
            stage = new OfficerLabStage(host.transform);
        }

        [TearDown]
        public void TearDown()
        {
            stage?.Dispose();
            if (host != null) Object.DestroyImmediate(host);
            Physics.simulationMode = prior;
        }

        [Test]
        public void SceneAndFivePairedInputsUseTheSamePhasePointAndImpulse()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(OfficerLab.ScenePath), Is.Not.Null);
            var blocks = OfficerTrial.All.Where(x => x.Blocked).ToArray();
            Assert.That(blocks, Has.Length.EqualTo(5));
            Assert.That(blocks.Count(x => x.Holdout), Is.EqualTo(1));
            foreach (var b in blocks)
            {
                var open = Trial(b.Id.Replace("-block", "-open"));
                Assert.That(open.Control, Is.EqualTo(b.Control));
                Assert.That(open.Phase, Is.EqualTo(b.Phase));
                Assert.That(open.ImpulseVector, Is.EqualTo(b.ImpulseVector));
                Assert.That(open.EndTick, Is.EqualTo(b.EndTick));
            }
        }

        [Test]
        public void KinematicControlAndPairedImpulseLeaveD2InItsOwnMode()
        {
            var control = AtImpact("A01-control");
            foreach (var id in new[] { "A01-open", "A01-block" })
            {
                var result = AtImpact(id);
                var input = stage.Events.Single(e => e.Kind == "input");
                Assert.That(input.Detail, Is.EqualTo("ignored_kinematic"));
                Assert.That(input.Flag, Is.True, "no initial overlap");
                Assert.That(result.Hp, Is.EqualTo(control.Hp));
                Assert.That(result.Dynamic, Is.Zero);
                Assert.That(result.Hits, Is.Zero);
                Assert.That(Vector3.Distance(result.Pelvis, control.Pelvis), Is.LessThan(.001f));
                Assert.That(Vector3.Angle(result.Axis, control.Axis), Is.LessThan(.03f));
                Assert.That(stage.Actor.Rig.GetComponent<Animator>().avatar, Is.Null);
                Assert.That(stage.Actor.Rig.Rifle.parent, Is.SameAs(stage.Actor.Rig.Bone("Bip01 R Hand")));
            }
        }

        [TestCase("A03-open", true)]
        [TestCase("A04-open", false)]
        public void WalkInputStartsOnTheIntendedSupportFoot(string id, bool left)
        {
            stage.Reset(Trial(id));
            while (stage.Tick < 0) stage.Advance();
            var f = stage.Last;
            Assert.That(OfficerLabStage.Planted(f.LeftGap, f.LeftGround, f.LeftBlock), Is.EqualTo(left));
            Assert.That(OfficerLabStage.Planted(f.RightGap, f.RightGround, f.RightBlock), Is.EqualTo(!left));
        }

        [TestCase("B-control", 0, 0, true)]
        [TestCase("B49", 1, 0, true)]
        [TestCase("B50", 1, 1, true)]
        [TestCase("B-series", 3, 0, true)]
        [TestCase("B-rise", 2, 2, true)]
        [TestCase("B-dead", 1, 1, false)]
        public void RealBulletPathSeparatesDamageFallAndFire(string id, int hits, int falls, bool alive)
        {
            stage.Reset(Trial(id));
            while (!stage.Complete) stage.Advance();
            Assert.That(stage.Last.Hits, Is.EqualTo(hits));
            Assert.That(stage.Last.RiseIK, Is.False);
            Assert.That(stage.Actor.IsAlive, Is.EqualTo(alive));
            Assert.That(stage.Events.Count(e => e.Kind == "decision" && e.Detail == "fall"), Is.EqualTo(falls));
            Assert.That(stage.Events.Any(e => e.Kind == "shot" && !e.Flag), Is.False);
            Assert.That(stage.Events.Count(e => e.Kind == "hit" && e.Detail == "torso"), Is.EqualTo(hits));
            Assert.That(stage.Actor.Body.Down, Is.EqualTo(!alive));
            if (id == "B49")
                Assert.That(stage.Events.Single(e => e.Kind == "decision").Detail, Is.EqualTo("flinch"));
            if (id == "B-series")
            {
                var impacts = stage.Events.Where(e => e.Kind == "hit").ToArray();
                Assert.That(impacts.Select(e => e.Tick), Is.EqualTo(new[] { 0, 30, 60 }));
                Assert.That(impacts.All(e => e.Damage == 28), Is.True);
            }
            if (id == "B-rise") Assert.That(stage.Events.Any(e => e.Detail == "rifle_during_rise"), Is.True);
        }

        [Test]
        public void TwoFullResetsFromAFallRestoreTheReference()
        {
            stage.Reset(Trial("A01-control"));
            var reference = stage.Last;
            var mesh = stage.Actor.Rig.Skins[0].sharedMesh;
            foreach (string id in new[] { "B-dead", "B50" })
            {
                AtImpact(id);
                Assert.That(stage.Actor.Body.Down, Is.True);
                stage.Reset(Trial("A01-control"));
                var reset = stage.Last;
                Assert.That(reset.Hits + reset.Marks + reset.Dynamic + reset.Rounds, Is.Zero);
                Assert.That(reset.Hp, Is.EqualTo(reference.Hp));
                Assert.That(Vector3.Distance(reset.Pelvis, reference.Pelvis), Is.LessThan(.001f));
                Assert.That(Vector3.Distance(reset.Grip, reference.Grip), Is.LessThan(.001f));
                Assert.That(stage.Actor.Rig.Skins[0].sharedMesh, Is.SameAs(mesh));
            }
        }

        [Test]
        public void ActiveB50PreservesInputAndBothGripsAcrossTheFirstSteps()
        {
            var passive = AtImpact("B50");
            var hit = stage.Events.Single(e => e.Kind == "hit");
            var passiveNext = stage.Advance();
            stage.Reset(Trial("B50"), true);
            while (stage.Tick <= 0) stage.Advance();
            var first = stage.Last;
            Assert.That(first.Dynamic, Is.EqualTo(14));
            var held = stage.Actor.transform.Find("I-13 Rifle");
            Assert.That(held && held.GetComponent<BoxCollider>() && held.GetComponent<Rigidbody>(), Is.True);
            Assert.That(first.Hp, Is.EqualTo(passive.Hp));
            Assert.That(Vector3.Distance(stage.Events.Single(e => e.Kind == "hit").Point, hit.Point), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(first.Pelvis, passive.Pelvis), Is.LessThan(.001f));
            var previous = first;
            while (stage.Tick <= 12)
            {
                var next = stage.Advance();
                Assert.That(Vector3.Angle(previous.Axis, next.Axis), Is.LessThan(5f));
                Assert.That(Vector3.Distance(next.Wrist, next.Grip), Is.LessThan(.03f));
                Assert.That(Vector3.Distance(next.RightWrist, next.RightGrip), Is.LessThan(.03f));
                Assert.That(Vector3.Distance(previous.Pelvis, next.Pelvis), Is.LessThan(.04f));
                Assert.That(next.Rounds, Is.EqualTo(first.Rounds));
                previous = next;
            }
            // Reset in mid-flight. No active constraint or weapon offset may leak into D2.
            AtImpact("B50");
            Assert.That(Vector3.Angle(stage.Advance().Axis, passiveNext.Axis), Is.LessThan(1f));
            Assert.That(stage.Actor.GetComponentsInChildren<ConfigurableJoint>(), Has.Length.EqualTo(13));
        }

        [TestCase(false, 0f)]
        [TestCase(true, 0f)]
        [TestCase(true, -.45f)]
        public void ActiveB50ReturnsBothHandsAndReleasesTheRifleBody(bool blocked, float offset)
        {
            stage.Reset(blocked ? OfficerTrial.Obstacle : Trial("B50"), true, offset);
            bool rising = false;
            string transitions = "";
            while (!stage.Complete)
            {
                var previous = stage.Last;
                var frame = stage.Advance();
                if (previous.Mode != frame.Mode)
                    transitions += $" {frame.Tick}={frame.Mode}@{frame.Pelvis:F2}";
                Assert.That(frame.RiseIK, Is.EqualTo(frame.Mode == "rising"));
                if (frame.RiseIK)
                {
                    if (!rising)
                    {
                        Assert.That(Vector3.Distance(previous.PhysicalPelvis, frame.Pelvis), Is.LessThan(.001f));
                        Assert.That(Vector3.Distance(frame.PhysicalPelvis, frame.Pelvis), Is.LessThan(.001f));
                    }
                    rising = true;
                    Assert.That(frame.GripRequired, Is.True);
                    Assert.That(Vector3.Distance(frame.Wrist, frame.Grip), Is.LessThan(.03f), $"tick {frame.Tick}");
                    Assert.That(Vector3.Distance(frame.RightWrist, frame.RightGrip), Is.LessThan(.03f));
                }
                if (rising && blocked)
                    Assert.That(Mathf.Max(frame.LeftDepth, frame.RightDepth), Is.LessThan(.001f),
                        $"Foot inside the block on tick {frame.Tick}");
                if (!rising || frame.Mode != "animated") continue;
                Assert.That(frame.Dynamic, Is.Zero);
                Assert.That(Vector3.Distance(frame.Wrist, frame.Grip), Is.LessThan(.03f));
                Assert.That(Vector3.Distance(frame.RightWrist, frame.RightGrip), Is.LessThan(.03f));
            }
            Assert.That(rising, Is.True);
            if (!blocked) Assert.That(stage.Events.Any(e => e.Detail == "block_clearance"), Is.False);
            Assert.That(stage.Last.Mode, Is.EqualTo("animated"),
                $"tick={stage.Last.Tick} pelvis={stage.Last.PhysicalPelvis:F3} root={stage.Actor.transform.position:F3} history={transitions}");
            Assert.That(stage.Actor.GetComponentsInChildren<ConfigurableJoint>(), Has.Length.EqualTo(13));
            Assert.That(stage.Events.Any(e => e.Kind == "shot" && !e.Flag), Is.False);
        }

        [Test]
        public void ObstacleRedirectsAnOtherwiseIdenticalActiveFall()
        {
            // Physics.Simulate in EditMode resolves contacts without dispatching
            // OnCollisionEnter/Stay. Check the change in trajectory here. The Win64
            // CSV check also requires the actual contact point and normal.
            var open = new Vector3[121];
            stage.Reset(Trial("B50"), true);
            while (stage.Tick < 0) stage.Advance();
            for (int i = 0; i < open.Length; i++) open[i] = stage.Advance().Pelvis;
            stage.Reset(OfficerTrial.Obstacle, true);
            while (stage.Tick < 0) stage.Advance();
            Assert.That(stage.Block.enabled && stage.Block.gameObject.activeInHierarchy, Is.True);
            var segments = stage.Actor.GetComponentsInChildren<Collider>();
            bool NearBlock() => segments.Any(c => c.bounds.Intersects(stage.Block.bounds));
            Assert.That(NearBlock(), Is.False);
            float separation = 0;
            bool reached = false;
            for (int i = 0; i < open.Length; i++)
            {
                var sample = stage.Advance();
                reached |= NearBlock();
                float distance = Vector3.Distance(open[i], sample.Pelvis);
                if (i == 0) Assert.That(distance, Is.LessThan(.001f));
                separation = Mathf.Max(separation, distance);
            }
            Assert.That(reached, Is.True);
            Assert.That(separation, Is.GreaterThan(.1f));
            while (!stage.Complete) stage.Advance();
            Assert.That(stage.Last.Mode, Is.EqualTo("animated"),
                $"tick={stage.Last.Tick} pelvis={stage.Last.PhysicalPelvis:F3} root={stage.Actor.transform.position:F3}");
            Assert.That(stage.Events.Any(e => e.Kind == "shot" && !e.Flag), Is.False);
        }

        OfficerLabStage.Frame AtImpact(string id)
        {
            stage.Reset(Trial(id));
            while (stage.Tick <= 0) stage.Advance();
            return stage.Last;
        }

        static OfficerTrial Trial(string id) => OfficerTrial.All.Single(c => c.Id == id);
    }
}
