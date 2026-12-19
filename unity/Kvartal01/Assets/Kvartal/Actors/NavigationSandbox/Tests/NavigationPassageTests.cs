using Kvartal.Actors.Navigation.Sandbox.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Kvartal.Actors.Navigation.Sandbox.Tests
{
    public sealed class NavigationPassageTests
    {
        [Test]
        public void NativeMeshConnectsBothStartsToTheirGoalsAroundTheStand()
        {
            Scene previous = SceneManager.GetActiveScene();
            bool additive = previous.IsValid() && !string.IsNullOrEmpty(previous.path) &&
                System.Array.TrueForAll(EditorSceneManager.GetSceneManagerSetup(),
                    setup => !setup.isLoaded || !string.IsNullOrEmpty(setup.path));
            if (!additive && !Application.isBatchMode)
                Assert.Ignore("Open a saved scene before running this test in the interactive editor.");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                additive ? NewSceneMode.Additive : NewSceneMode.Single);
            NavMeshData data = null;
            NavMeshDataInstance mesh = default;
            try
            {
                NavigationPassage trial = NavigationPassageBuilder.Populate(scene);
                trial.transform.position = new Vector3(160f, 0f, 160f);
                data = trial.BakeMesh();
                Assert.That(data, Is.Not.Null);
                mesh = NavMesh.AddNavMeshData(data);
                Assert.That(mesh.valid, Is.True);
                Assert.That(trial.trolley.gameObject.activeSelf, Is.False);

                var path = new NavMeshPath();
                for (int i = 0; i < trial.agents.Length; ++i)
                {
                    Assert.That(trial.PathCrosses(trial.starts[i].position, trial.goals[i].position,
                        trial.agents[i].agentTypeID, -1, path), Is.True, $"Agent {i + 1} prefers the open passage");
                }
                Assert.That(NavMesh.Raycast(trial.starts[0].position, trial.goals[0].position, out _, NavMesh.AllAreas),
                    Is.True, "The stand interrupts the straight route");
            }
            finally
            {
                if (mesh.valid) mesh.Remove();
                if (data) Object.DestroyImmediate(data);
                if (additive)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
                else
                {
                    EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                }
            }
        }
    }
}
