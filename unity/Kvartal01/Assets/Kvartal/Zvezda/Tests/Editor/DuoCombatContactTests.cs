using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.I13.Tests
{
    public class DuoCombatContactTests
    {
        static readonly Vector3 Eye = new Vector3(120f, 27f, 90f);
        static readonly Vector3 Rest = new Vector3(-.18f, -.16f, .34f);

        GameObject root;
        Camera camera;
        DuoCombat combat;
        MethodInfo tickPunch;
        readonly List<(Segment target, Vector3 origin, Vector3 point, Vector3 direction)> hits =
            new List<(Segment, Vector3, Vector3, Vector3)>();

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("DuoCombat fixture");
            root.transform.position = Eye;
            camera = Child("Eyes", Vector3.zero).AddComponent<Camera>();
            camera.enabled = false;
            combat = root.AddComponent<DuoCombat>();

            // The existing test asmdef references Zvezda. Use the declared session type without editing it.
            var bind = typeof(DuoCombat).GetMethod(nameof(DuoCombat.Bind));
            var gun = Child("PM", Vector3.zero).AddComponent(bind.GetParameters()[1].ParameterType);
            Action<Segment, Vector3, Vector3, Vector3> receive =
                (target, origin, point, direction) => hits.Add((target, origin, point, direction));
            bind.Invoke(combat, new object[] { camera, gun, receive });
            tickPunch = typeof(DuoCombat).GetMethod("TickPunch", BindingFlags.Instance | BindingFlags.NonPublic);
            hits.Clear();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void TwoFightersReceiveOneContactOnTheFirstReachableSegment()
        {
            Fighter("Right", new Vector3(0f, -.02f, .86f));
            Segment near = Fighter("Left", new Vector3(-.09f, -.09f, .60f));

            Tick(true, true);
            Transform gloves = camera.transform.GetChild(0);
            Transform left = gloves.GetChild(0);
            Assert.That(gloves.gameObject.activeSelf, Is.True);
            Assert.That(left.localPosition, Is.EqualTo(Rest));
            Tick(true, false, .167f);
            Assert.That(left.localPosition.z, Is.EqualTo(.86f).Within(.001f));
            Tick(true, false, .15f);
            Tick(true, false, .15f);

            Assert.That(gloves.gameObject.activeSelf, Is.False);
            Assert.That(hits, Has.Count.EqualTo(1));
            Assert.That(hits[0].target, Is.SameAs(near));
            Assert.That(Vector3.Distance(hits[0].origin, Eye + Rest), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(hits[0].point, near.transform.position), Is.EqualTo(.07f).Within(.0001f));
            Assert.That(hits[0].direction.magnitude, Is.EqualTo(1f).Within(.0001f));
            Assert.That(Vector3.Dot(hits[0].direction, Vector3.forward), Is.GreaterThan(.9f));
        }

        [TestCase(0)]
        [TestCase(8)]
        [TestCase(10)]
        public void WallStopsTheSwingBeforeTheFighter(int layer)
        {
            Fighter("Behind wall", new Vector3(0f, -.02f, .86f));
            GameObject wall = Child("Wall", new Vector3(0f, 0f, .57f));
            wall.layer = layer;
            wall.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, .04f);

            Swing();

            Assert.That(hits, Is.Empty);
        }

        [Test]
        public void NearFighterIsHitBeforeWallWithSecondFighterBehindIt()
        {
            Segment near = Fighter("In front of wall", new Vector3(-.09f, -.09f, .54f));
            Fighter("Behind wall", new Vector3(0f, -.02f, .88f));
            GameObject wall = Child("Wall", new Vector3(0f, 0f, .72f));
            wall.layer = 8;
            wall.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, .04f);

            Swing();

            Assert.That(hits, Has.Count.EqualTo(1));
            Assert.That(hits[0].target, Is.SameAs(near));
        }

        [Test]
        public void WallBetweenEyesAndRestingGloveAlsoBlocksContact()
        {
            Fighter("Behind wall", new Vector3(0f, -.02f, .86f));
            GameObject wall = Child("Wall", new Vector3(0f, 0f, .16f));
            wall.layer = 8;
            wall.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, .04f);

            Swing();

            Assert.That(hits, Is.Empty);
        }

        [Test]
        public void MissesOutsideReachAndIgnoresOtherLayers()
        {
            Fighter("Too far", new Vector3(0f, -.02f, 1.1f));
            Fighter("Off axis", new Vector3(.4f, -.02f, .7f));
            Fighter("Other trigger", new Vector3(-.09f, -.09f, .60f)).gameObject.layer = 11;

            Swing();

            Assert.That(hits, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CancellationRequiresFreshPressAfterReturning(bool reset)
        {
            Segment near = Fighter("Left", new Vector3(-.09f, -.09f, .60f));
            Tick(true, true);
            if (reset) combat.ResetDuo();
            else combat.Tick(false);
            Assert.That(camera.transform.GetChild(0).gameObject.activeSelf, Is.False);
            Tick(true, false, .25f);
            Assert.That(hits, Is.Empty);

            Swing();

            Assert.That(hits, Has.Count.EqualTo(1));
            Assert.That(hits[0].target, Is.SameAs(near));
        }

        void Swing()
        {
            Tick(true, true);
            Tick(true, false, .2f);
            Tick(true, false, .3f);
        }

        void Tick(bool canAct, bool pressed, float dt = 1f / 60f) =>
            tickPunch.Invoke(combat, new object[] { canAct, pressed, dt });

        Segment Fighter(string name, Vector3 position)
        {
            GameObject owner = Child(name, position);
            owner.layer = 9;
            var sphere = owner.AddComponent<SphereCollider>();
            sphere.radius = .07f;
            sphere.isTrigger = true;
            return owner.AddComponent<Segment>();
        }

        GameObject Child(string name, Vector3 localPosition)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = localPosition;
            return child;
        }
    }
}
