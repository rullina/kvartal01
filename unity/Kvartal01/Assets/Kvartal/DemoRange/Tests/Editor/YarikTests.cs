using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Kvartal.Contracts;
using Kvartal.DemoYard.Editor;
using Kvartal.Story;
using Kvartal.Story.Yarik;
using Kvartal.Story.Yarik.UnityAdapters;
using Kvartal.Vehicles.Pilot.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kvartal.DemoRange.Tests
{
    public sealed class YarikTests
    {
        static readonly int Walls = CollisionLayers.ToUnityMask(LayerMasks.WorldOnly);
        Transform yard;
        SceneSetup[] previous;

        [OneTimeSetUp]
        public void Build()
        {
            if (!Application.isBatchMode) Assert.Ignore("Use an isolated batch EditMode editor.");
            previous = EditorSceneManager.GetSceneManagerSetup();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Daytime courtyard").transform;
            void Invoke(string name, params object[] args)
            {
                var method = typeof(NivaPilotBuild).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
                Assert.NotNull(method, name);
                method.Invoke(null, args);
            }
            const string pilot = "Assets/Kvartal/Vehicles/NivaPilot";
            if (!AssetDatabase.IsValidFolder(pilot + "/Generated")) AssetDatabase.CreateFolder(pilot, "Generated");
            Invoke("BuildCourtyard", root);
            Invoke("LightCourse", root, true);
            yard = DemoYardBuilder.Install(root);
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void Close()
        {
            if (previous == null) return;
            if (previous.Length != 0 && previous.All(s => !string.IsNullOrEmpty(s.path)))
                EditorSceneManager.RestoreSceneManagerSetup(previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void LeadsFromTheCarIntoRoom203AndBackWithoutTouchingWalls()
        {
            var yarik = new GameObject("Yarik body").transform;
            var player = new GameObject("Player").transform;
            var speech = new SpeechService(null);
            var lines = new List<string>();
            speech.Spoken += (_, text, __) => lines.Add(text);
            var body = new UnityYarikBody(yarik, speech);
            try
            {
                foreach (bool toSchool in new[] { true, false })
                {
                    var points = YarikCompanion.Route.Select(point => yard.TransformPoint(point)).ToList();
                    if (!toSchool) points.Reverse();
                    player.position = points[0];
                    var leader = new YarikLeader(body, new UnityPlayerRef(player), new UnityYarikWorld(),
                        new SystemYarikRandom(1));
                    leader.SetPath(points.Select(YarikAxes.ToStory));
                    leader.Go();
                    double travelled = 0;
                    for (int tick = 0; tick < 3000 && leader.State != LeaderState.Done; tick++)
                    {
                        leader.Tick(.02);
                        Assert.Less(leader.S - travelled, .5, $"stuck and jumped at {yarik.position}");
                        travelled = leader.S;
                        Vector3 at = yarik.position;
                        Assert.That(at.y, Is.InRange(-.05f, .2f), $"left the floor at {at}");
                        Assert.False(Physics.CheckCapsule(at + Vector3.up * .5f, at + Vector3.up * .85f, .28f, Walls,
                            QueryTriggerInteraction.Ignore), $"inside a wall at {at}, school={toSchool}");
                        // The player walks after him and never catches up.
                        Vector3 gap = at - player.position;
                        if (gap.magnitude > 3.5f) player.position += gap.normalized * .07f;
                    }
                    Assert.AreEqual(LeaderState.Done, leader.State, $"school={toSchool} at {yarik.position}");
                    Assert.Less(Vector3.ProjectOnPlane(yarik.position - points.Last(), Vector3.up).magnitude, .2f);
                }
            }
            finally
            {
                Object.DestroyImmediate(yarik.gameObject);
                Object.DestroyImmediate(player.gameObject);
            }
        }

        [Test]
        public void FollowsThePlayerIntoRoom203AndOut()
        {
            var yarik = new GameObject("Yarik body").transform;
            var player = new GameObject("Player").transform;
            var body = new UnityYarikBody(yarik, new SpeechService(null));
            try
            {
                var points = YarikCompanion.Route.Select(point => yard.TransformPoint(point)).ToList();
                yarik.position = points[0];
                player.position = points[0];
                var follow = new YarikFollow(body, new UnityPlayerRef(player), new UnityYarikWorld());
                foreach (var goal in points.Concat(Enumerable.Reverse(points)).ToList())
                {
                    for (int tick = 0; tick < 1000 && (goal - player.position).magnitude > .05f; tick++)
                    {
                        player.position = Vector3.MoveTowards(player.position, goal, .07f);
                        Step(follow, yarik);
                    }
                    for (int tick = 0; tick < 100; tick++) Step(follow, yarik);
                    Assert.Less(Vector3.ProjectOnPlane(player.position - yarik.position, Vector3.up).magnitude, 3f,
                        $"fell behind at {yarik.position}");
                }
            }
            finally
            {
                Object.DestroyImmediate(yarik.gameObject);
                Object.DestroyImmediate(player.gameObject);
            }
        }

        static void Step(YarikFollow follow, Transform yarik)
        {
            Vector3 before = yarik.position;
            follow.Tick(.02f);
            Vector3 at = yarik.position;
            Assert.Less((at - before).magnitude, .5f, $"jumped from {before} to {at}");
            Assert.False(Physics.CheckCapsule(at + Vector3.up * .5f, at + Vector3.up * .85f, .2f, Walls,
                QueryTriggerInteraction.Ignore), $"inside a wall at {at}");
        }

        [Test]
        public void BirdIsAMetreTallAndAimsForward()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Assert.NotNull(shader);
            var material = new Material(shader);
            var bird = YarikBird.Create(yard, material);
            try
            {
                var bounds = bird.GetComponentsInChildren<MeshRenderer>()
                    .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Assert.That(bounds.size.y, Is.InRange(1f, 1.5f));
                Assert.IsEmpty(bird.GetComponentsInChildren<Collider>());
                var hand = bird.GetComponentsInChildren<Transform>().First(t => t.name == "Hand");
                bird.ArmAim = 1f;
                bird.ArmElevation = 0f;
                bird.Pose(0f);
                Vector3 reach = bird.transform.InverseTransformPoint(hand.position);
                Assert.Less(reach.z, -.3f, "the pistol wing points to the bird's front, local -Z");
                var barrel = hand.Find("Pistol");
                Assert.Greater(Vector3.Dot(barrel.forward, -bird.transform.forward), .9f);
                Assert.Greater(Vector3.Dot(barrel.up, Vector3.up), .9f);
            }
            finally
            {
                Object.DestroyImmediate(bird.gameObject);
                Object.DestroyImmediate(material);
            }
        }
    }
}
