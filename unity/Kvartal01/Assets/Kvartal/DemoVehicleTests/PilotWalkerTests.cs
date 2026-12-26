using System.Collections;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoVehicle.Tests
{
    /// <summary>P1.4: the Core/Player controller on real colliders in Play Mode, stepped with a fixed delta.</summary>
    public sealed class PilotWalkerTests
    {
        const float Delta = 1f / 60f;
        static readonly Vector3 Origin = new Vector3(7000f, 50f, 7000f);
        readonly List<GameObject> objects = new List<GameObject>();
        CharacterController body;
        PilotWalker walker;

        [UnitySetUp]
        public IEnumerator EnterRuntime()
        {
            yield return new EnterPlayMode();
        }

        [UnityTearDown]
        public IEnumerator LeaveRuntime()
        {
            foreach (GameObject item in objects) if (item != null) Object.DestroyImmediate(item);
            objects.Clear();
            if (Application.isPlaying) yield return new ExitPlayMode();
        }

        // Called inside each test: entering Play Mode reloads the domain and drops fields.
        void Build()
        {
            Assert.That(Application.isPlaying, Is.True);
            Block("Ground", new Vector3(0f, -.5f, 0f), new Vector3(40f, 1f, 80f));
            var player = Create("Player", new Vector3(0f, .035f, 0f));
            player.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Player);
            body = player.AddComponent<CharacterController>();
            body.minMoveDistance = 0f;
            Physics.SyncTransforms();
            walker = new PilotWalker(body, player.scene.GetPhysicsScene());
            Run(.5f);
        }

        [UnityTest]
        public IEnumerator StandingBodyAndEyesAreTrueSize()
        {
            Build();
            Assert.That(walker.OnGround, Is.True);
            Assert.That(body.height, Is.EqualTo(1.74f).Within(.001f));
            Assert.That(walker.EyeHeight, Is.EqualTo(1.59f).Within(.01f));
            yield break;
        }

        [UnityTest]
        public IEnumerator WalkAndRunSpeeds()
        {
            Build();
            foreach ((bool run, float speed) in new[] { (false, 3.48f), (true, 6f) })
            {
                Run(1f, forward: true, run: run);
                float from = body.transform.position.z;
                Run(1f, forward: true, run: run);
                Assert.That(body.transform.position.z - from, Is.EqualTo(speed).Within(.2f), run ? "run" : "walk");
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator CrouchLowersTheBodyAndStaysUnderACeiling()
        {
            Build();
            Run(1f, crouch: true);
            Assert.That(body.height, Is.EqualTo(1.16f).Within(.01f));
            Assert.That(walker.EyeHeight, Is.EqualTo(1.01f).Within(.02f));
            BoxCollider ceiling = Block("Ceiling", new Vector3(0f, 1.5f, 0f), new Vector3(2f, .2f, 2f));
            Physics.SyncTransforms();
            Run(1f);
            Assert.That(body.height, Is.LessThan(1.4f), "no room to stand");
            ceiling.enabled = false;
            Physics.SyncTransforms();
            Run(1f);
            Assert.That(body.height, Is.EqualTo(1.74f).Within(.01f));
            yield break;
        }

        [UnityTest]
        public IEnumerator JumpRisesAndLands()
        {
            Build();
            float floor = body.transform.position.y, top = floor;
            for (int i = 0; i < 90; ++i)
            {
                Step(jump: i < 10);
                top = Mathf.Max(top, body.transform.position.y);
            }
            Assert.That(top - floor, Is.InRange(.7f, 1f));
            Assert.That(walker.OnGround, Is.True);
            Assert.That(body.transform.position.y, Is.EqualTo(floor).Within(.05f));
            yield break;
        }

        [UnityTest]
        public IEnumerator WalksUpStairs()
        {
            Build();
            for (int i = 1; i <= 3; ++i) // Three 0.25 m risers, then a landing.
                Block("Step", new Vector3(0f, .125f * i, 1f + .5f * i + (i == 3 ? 2f : 0f)),
                    new Vector3(2f, .25f * i, i == 3 ? 4.5f : .5f));
            Physics.SyncTransforms();
            Run(1.5f, forward: true);
            Assert.That(body.transform.position.z - Origin.z, Is.GreaterThan(2.3f));
            Assert.That(body.transform.position.y - Origin.y, Is.EqualTo(.75f).Within(.08f));
            yield break;
        }

        void Run(float seconds, bool forward = false, bool run = false, bool crouch = false)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / Delta); ++i) Step(forward, run, crouch);
        }

        void Step(bool forward = false, bool run = false, bool crouch = false, bool jump = false) =>
            walker.Step(new NivaPilot.PilotInput(forward ? Vector2.up : Vector2.zero, Vector2.zero, false, false, false,
                run, crouch, jump, false), 0f, Delta);

        GameObject Create(string name, Vector3 relative)
        {
            var item = new GameObject(name) { hideFlags = HideFlags.DontSaveInEditor };
            objects.Add(item);
            item.transform.position = Origin + relative;
            return item;
        }

        BoxCollider Block(string name, Vector3 center, Vector3 size)
        {
            GameObject item = Create(name, center);
            item.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            var box = item.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }
    }
}
