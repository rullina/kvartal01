using System.Linq;
using Kvartal.Game.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public class GameScaleTests
    {
        [Test]
        public void HeightReportIncludesBothEdgesOfThreeCentimeterBand()
        {
            Assert.That(GameScaleReport.CompareTarget("Height", 1.71, 1.74), Does.StartWith("WITHIN"));
            Assert.That(GameScaleReport.CompareTarget("Height", 1.77, 1.74), Does.StartWith("WITHIN"));
            Assert.That(GameScaleReport.CompareTarget("Height", 1.709, 1.74), Does.StartWith("MISMATCH"));
            Assert.That(GameScaleReport.CompareTarget("Height", 1.771, 1.74), Does.StartWith("MISMATCH"));
        }

        [Test]
        public void OpeningGapAccountsForRotationAndParentScale()
        {
            var frame = new GameObject("Frame");
            try
            {
                frame.transform.SetPositionAndRotation(new Vector3(5f, 2f, 7f), Quaternion.Euler(0, 30f, 0));
                frame.transform.localScale = new Vector3(2f, 1f, .5f);
                BoxCollider Jamb(float x)
                {
                    var child = new GameObject("Jamb");
                    child.transform.SetParent(frame.transform, false);
                    child.transform.localPosition = new Vector3(x, 1f, 0);
                    var collider = child.AddComponent<BoxCollider>();
                    collider.size = new Vector3(.2f, 2f, .5f);
                    return collider;
                }

                Vector2 opening = GameScaleReport.Opening(Jamb(.5f), Jamb(-.5f), frame.transform.right);
                Assert.That(opening.y - opening.x, Is.EqualTo(1.6f).Within(.0001f));
            }
            finally
            {
                Object.DestroyImmediate(frame);
            }
        }

        [Test]
        public void GeneratedCourtyardReportsItsCharacterAndWorldScale()
        {
            if (!Application.isBatchMode)
                Assert.Ignore("Run in a disposable batch editor: the builder saves its generated scene.");

            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string path = GameBuild.ComposeScene("p1.5-scale-check");
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                string report = GameScaleReport.Measure(scene);
                TestContext.WriteLine(report);
                Debug.Log(report);
                Assert.That(report, Does.Contain("Player standing capsule (scene)"));
                Assert.That(report, Does.Contain("Player standing capsule (locomotion)"));
                Assert.That(report, Does.Contain("Player standing eye above feet"));
                Assert.That(report, Does.Contain("Officer standing mesh"));
                Assert.That(report.Split('\n').Count(line => line.Contains("Civilian standing mesh")), Is.EqualTo(3));
                Assert.That(report, Does.Contain("REFERENCE ONLY | Yarik standing mesh including cap"));
                Assert.That(report, Does.Contain("Room 203 frame and partition"));
                Assert.That(report, Does.Contain("WITHIN | School entrance | collider opening 1.800 x 2.300 m"));
                AssertEntranceVisualMatchesCollider(scene);
                Assert.That(report, Does.Contain("Niva wheelbase"));
            }
            finally
            {
                if (previous.Length != 0 && previous.All(scene => !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        static void AssertEntranceVisualMatchesCollider(Scene scene)
        {
            var school = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>())
                .Single(part => part.name == "School");
            var floor = school.Find("Floor and entrance").GetComponent<BoxCollider>();
            var lintel = school.Find("Entrance lintel").GetComponent<BoxCollider>();
            var walls = school.Find("Walls and floor").GetComponent<MeshFilter>();

            var visualCollider = walls.gameObject.AddComponent<MeshCollider>();
            try
            {
                visualCollider.sharedMesh = walls.sharedMesh;
                Physics.SyncTransforms();

                Vector3 origin = lintel.bounds.center;
                origin.y = floor.bounds.max.y + .05f;
                var ray = new Ray(origin, Vector3.up);
                Assert.That(lintel.Raycast(ray, out var physicalHit, 4f), Is.True, "Entrance collider");
                Assert.That(visualCollider.Raycast(ray, out var visualHit, 4f), Is.True, "Entrance mesh");
                Assert.That(physicalHit.point.y - floor.bounds.max.y, Is.EqualTo(2.30f).Within(.0001f));
                Assert.That(visualHit.point.y, Is.EqualTo(physicalHit.point.y).Within(.0001f));
            }
            finally
            {
                Object.DestroyImmediate(visualCollider);
            }
        }
    }
}
