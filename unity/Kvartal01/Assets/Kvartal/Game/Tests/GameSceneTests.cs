using System.Linq;
using Kvartal.DemoRange;
using Kvartal.DemoPistol;
using UnityEditor;
using Rig = Kvartal.FpsViewmodelLab.FpsViewmodelLab;
using Kvartal.Game.Editor;
using Kvartal.Vehicles.Pilot;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    public class GameSceneTests
    {
        [TestCase(110f, 16f / 9f)]
        [TestCase(94f, 4f / 3f)]
        public void LiveWeaponFramingMatchesFreshAttachmentWithoutUndoingAim(float horizontal, float aspect)
        {
            var live = new GameObject("Live view").AddComponent<Camera>();
            var fresh = new GameObject("Fresh view").AddComponent<Camera>();
            try
            {
                live.fieldOfView = 62f;
                var rig = new GameObject("Live hands").AddComponent<Rig>();
                var holder = rig.Attach(live);
                var before = holder.localScale;
                float vertical = Camera.HorizontalToVerticalFieldOfView(horizontal, aspect);
                live.aspect = fresh.aspect = aspect;
                fresh.fieldOfView = vertical;
                live.fieldOfView = vertical - 10f;
                var reference = new GameObject("Fresh hands").AddComponent<Rig>().Attach(fresh);

                rig.SetBaseFieldOfView(vertical);
                Assert.AreNotEqual(before, holder.localScale);
                Assert.Less(Vector3.Distance(reference.localScale, holder.localScale), 1e-5f);
                Assert.AreEqual(vertical - 10f, live.fieldOfView, 1e-4f);
                Assert.AreSame(live.transform, holder.parent);
            }
            finally
            {
                Object.DestroyImmediate(live.gameObject);
                Object.DestroyImmediate(fresh.gameObject);
            }
        }

        [Test]
        public void GameSceneHasOneGameRootAndThePlayableCourtyard()
        {
            if (!Application.isBatchMode) Assert.Ignore("Run in a disposable batch editor: the builder saves its generated scene.");
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                string path = GameBuild.ComposeScene("p1.1");
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var roots = SceneManager.GetActiveScene().GetRootGameObjects();
                var games = roots.SelectMany(root => root.GetComponentsInChildren<KvartalGame>(true)).ToArray();
                Assert.AreEqual(1, games.Length);
                Assert.AreEqual("p1.1", games[0].Revision);
                Assert.AreEqual(1, roots.SelectMany(root => root.GetComponentsInChildren<NivaPilot>(true)).Count());

                var range = roots.SelectMany(root => root.GetComponentsInChildren<CourtyardRange>(true)).Single();
                Assert.IsNotNull(range.GetComponent<D1Session>());
                var prefab = new SerializedObject(range).FindProperty("weaponPrefab").objectReferenceValue as Rig;
                Assert.IsTrue(prefab && EditorUtility.IsPersistent(prefab), "Missing serialized courtyard weapon prefab");
                Assert.IsNull(prefab.GetComponentInChildren<Camera>(true));
                Assert.IsNull(prefab.GetComponentInChildren<AudioListener>(true));
                Assert.IsNotNull(prefab.transform.Find("KINEMATION Arms"));
                var rig = new SerializedObject(prefab);
                Assert.IsTrue(rig.FindProperty("roomRig").boolValue);
                var items = rig.FindProperty("items");
                Assert.AreEqual(3, items.arraySize);
                for (int i = 0; i < 3; i++)
                {
                    var item = items.GetArrayElementAtIndex(i);
                    Assert.IsNotNull(item.FindPropertyRelative("weapon").objectReferenceValue);
                    if (i == 2)
                    {
                        Assert.IsTrue(item.FindPropertyRelative("usesKnifeRig").boolValue);
                        Assert.AreEqual(4, item.FindPropertyRelative("attacks").arraySize);
                        continue;
                    }
                    Assert.AreEqual(i == 0 ? "M1911" : "AKX200", item.FindPropertyRelative("label").stringValue);
                    Assert.Greater(prefab.Duration(i, Rig.Action.Primary), 0);
                    Assert.Greater(prefab.Duration(i, Rig.Action.Secondary), 0);
                    Assert.Greater(prefab.Duration(i, Rig.Action.EmptyReload), 0);
                }
            }
            finally
            {
                if (previous.Length != 0 && previous.All(scene => !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
