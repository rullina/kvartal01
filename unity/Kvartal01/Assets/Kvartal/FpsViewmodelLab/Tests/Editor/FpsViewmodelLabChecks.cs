using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.FpsViewmodelLab
{
    public sealed class FpsViewmodelLabChecks
    {
        [Test]
        public void ImportedClipsMatchTheirModels()
        {
            RequireLocalAssets();
            FpsViewmodelLabScene.ValidateImport();
        }

        [UnityTest]
        public IEnumerator SwitchesOnOneCameraAndReturnsToIdle()
        {
            RequireLocalAssets();
            FpsViewmodelLabScene.Create();
            yield return new EnterPlayMode();

            var lab = Object.FindFirstObjectByType<FpsViewmodelLab>();
            Assert.That(lab, Is.Not.Null);
            var camera = Camera.allCameras.Single();
            var sharedArms = lab.transform.Find("KINEMATION Arms");
            var renderers = sharedArms.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(r => r.name == "SK_Glove_01" || r.name == "SK_Cloth_01").ToArray();
            Assert.That(renderers, Has.Length.EqualTo(2));

            var pistol = GameObject.Find("M1911");
            Assert.That(lab.SelectedIndex, Is.Zero);
            Assert.That(pistol, Is.Not.Null);
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Primary), Is.True);
            yield return WaitForIdle(lab);
            foreach (var reload in new[] { FpsViewmodelLab.Action.Secondary, FpsViewmodelLab.Action.EmptyReload })
            {
                Assert.That(lab.TryPlay(reload), Is.True);
                yield return WaitForIdle(lab);
            }

            Assert.That(lab.SelectItem(1), Is.True);
            var carbine = GameObject.Find("AKX200");
            Assert.That(carbine, Is.Not.Null);
            Assert.That(pistol.activeSelf, Is.False);
            foreach (var reload in new[] { FpsViewmodelLab.Action.Secondary, FpsViewmodelLab.Action.EmptyReload })
            {
                Assert.That(lab.TryPlay(reload), Is.True);
                yield return WaitForIdle(lab);
            }
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Primary), Is.True);

            Assert.That(lab.SelectItem(2), Is.True);
            var knife = GameObject.Find("Нож Дубинина");
            Assert.That(knife, Is.Not.Null);
            Assert.That(carbine.activeSelf, Is.False);
            Assert.That(lab.IsPlaying, Is.False);
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Primary), Is.True);
            yield return WaitForIdle(lab);
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Secondary), Is.True);
            yield return WaitForIdle(lab);
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.EmptyReload), Is.False);
            Assert.That(renderers.All(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy), Is.True);

            Assert.That(lab.SelectItem(0), Is.True);
            Assert.That(pistol.activeSelf, Is.True);
            Assert.That(knife.activeSelf, Is.False);
            Assert.That(Camera.allCameras.Single(), Is.SameAs(camera));
            yield return new ExitPlayMode();
        }

        private static IEnumerator WaitForIdle(FpsViewmodelLab lab)
        {
            var deadline = Time.realtimeSinceStartup + 20f;
            while (lab.IsPlaying && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(lab.IsPlaying, Is.False, SceneManager.GetActiveScene().name);
        }

        private static void RequireLocalAssets()
        {
            if (!Directory.Exists(Path.Combine(Application.dataPath, "FpsViewmodelLabLocal")))
                Assert.Ignore("The licensed FPS lab inputs are staged locally.");
        }
    }
}
