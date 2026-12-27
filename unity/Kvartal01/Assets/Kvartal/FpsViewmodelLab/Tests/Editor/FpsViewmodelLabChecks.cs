using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Kvartal.FpsViewmodelLab
{
    public sealed class FpsViewmodelLabChecks
    {
        [Test]
        public void GenericFireMotionCanDriveAnUnboundWeaponWithoutChangingTheSource()
        {
            var root = new GameObject("Weapon");
            var slide = new GameObject("Slide").transform;
            slide.SetParent(root.transform, false);
            var source = new AnimationClip { name = "Fire", frameRate = 60 };
            AnimationClip copy = null;
            try
            {
                var channel = UnityEditor.EditorCurveBinding.FloatCurve("Slide", typeof(Transform), "m_LocalPosition.z");
                UnityEditor.AnimationUtility.SetEditorCurve(source, channel, AnimationCurve.Linear(0, 0, .2f, -.04f));
                copy = FpsViewmodelLabScene.BakeTransformClip(source);
                Assert.IsFalse(source.legacy);
                Assert.IsTrue(copy.legacy);
                Assert.AreEqual(source.length, copy.length, .0001f);
                Assert.IsNull(root.GetComponent<Animator>());
                copy.SampleAnimation(root, .1f);
                Assert.AreEqual(-.02f, slide.localPosition.z, .0001f);
            }
            finally
            {
                if (copy) Object.DestroyImmediate(copy);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(root);
            }
        }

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
            AssertGunFacesForward(pistol, camera);
            SaveFrame(camera, "01-m1911");
            yield return CheckTrigger(lab, automatic: false);
            foreach (var reload in new[] { FpsViewmodelLab.Action.Secondary, FpsViewmodelLab.Action.EmptyReload })
            {
                Assert.That(lab.TryPlay(reload), Is.True);
                yield return WaitForIdle(lab);
            }

            Assert.That(lab.SelectItem(1), Is.True);
            var carbine = GameObject.Find("AKX200");
            Assert.That(carbine, Is.Not.Null);
            Assert.That(pistol.activeSelf, Is.False);
            var carbineMaterials = carbine.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials;
            Assert.That(carbineMaterials.All(material => material && material.shader.name == "Universal Render Pipeline/Lit"),
                Is.True, "Every AKX200 slot should have a URP material.");
            Assert.That(carbineMaterials[6], Is.SameAs(carbineMaterials[0]));
            AssertGunFacesForward(carbine, camera);
            SaveFrame(camera, "02-akx200");
            foreach (var reload in new[] { FpsViewmodelLab.Action.Secondary, FpsViewmodelLab.Action.EmptyReload })
            {
                Assert.That(lab.TryPlay(reload), Is.True);
                yield return WaitForIdle(lab);
            }
            yield return CheckTrigger(lab, automatic: true);
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Primary), Is.True);

            Assert.That(lab.SelectItem(2), Is.True);
            var knife = GameObject.Find("Dubinin knife");
            Assert.That(knife, Is.Not.Null);
            Assert.That(carbine.activeSelf, Is.False);
            Assert.That(lab.IsPlaying, Is.False);
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Secondary), Is.False);
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.EmptyReload), Is.False);
            var socket = lab.transform.Find("Knife Source Rig").GetComponentsInChildren<Transform>()
                .Single(t => t.name == "weapon_r");
            var mount = knife.transform.parent;
            var grip = sharedArms.GetComponentsInChildren<Transform>().Single(t => t.name == "index_01_r");
            var ring = knife.transform.Find("body/spin");
            Assert.That(Vector3.Distance(grip.position, ring.position), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(socket.rotation, mount.rotation), Is.LessThan(0.1f));
            SaveFrame(camera, "03-knife");
            Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Primary), Is.True);
            yield return WaitForIdle(lab);
            Assert.That(Vector3.Distance(grip.position, ring.position), Is.LessThan(0.0001f));
            Assert.That(renderers.All(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy), Is.True);

            Assert.That(lab.SelectItem(0), Is.True);
            Assert.That(pistol.activeSelf, Is.True);
            Assert.That(knife.activeSelf, Is.False);
            Assert.That(Camera.allCameras.Single(), Is.SameAs(camera));
            yield return new ExitPlayMode();
        }

        private static IEnumerator CheckTrigger(FpsViewmodelLab lab, bool automatic)
        {
            var previous = InputSystem.settings;
            var settings = Object.Instantiate(previous);
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var runInBackground = Application.runInBackground;
            Mouse mouse = null;
            try
            {
                Application.runInBackground = true;
                InputSystem.settings = settings;
                mouse = InputSystem.AddDevice<Mouse>();
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                InputSystem.Update();
                mouse.MakeCurrent();
                yield return null;
                Assert.That(lab.IsPlaying, Is.True, "The trigger press should start a shot.");
                Assert.That(lab.TryPlay(FpsViewmodelLab.Action.Secondary), Is.False);

                var until = Time.realtimeSinceStartupAsDouble + 0.35;
                while (Time.realtimeSinceStartupAsDouble < until)
                {
                    InputSystem.Update();
                    mouse.MakeCurrent();
                    yield return null;
                }
                Assert.That(lab.IsPlaying, Is.EqualTo(automatic), "Only AKX200 should keep firing while held.");

                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                yield return WaitForIdle(lab);
            }
            finally
            {
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                InputSystem.settings = previous;
                Application.runInBackground = runInBackground;
                Object.Destroy(settings);
            }
        }

        private static void AssertGunFacesForward(GameObject gun, Camera camera)
        {
            var renderer = gun.GetComponentInChildren<SkinnedMeshRenderer>();
            var rootIndex = System.Array.IndexOf(renderer.bones, renderer.rootBone);
            Assert.That(rootIndex, Is.GreaterThanOrEqualTo(0));
            // Both imported meshes point along -Y in bind pose, before skinning and mounting.
            var localBarrel = renderer.sharedMesh.bindposes[rootIndex].MultiplyVector(Vector3.down);
            var worldBarrel = renderer.rootBone.TransformDirection(localBarrel).normalized;
            Assert.That(Vector3.Dot(worldBarrel, camera.transform.forward), Is.GreaterThan(0.8f),
                $"{gun.name} barrel direction in camera space: {camera.transform.InverseTransformDirection(worldBarrel)}");
        }

        private static IEnumerator WaitForIdle(FpsViewmodelLab lab)
        {
            var deadline = Time.realtimeSinceStartup + 20f;
            while (lab.IsPlaying && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(lab.IsPlaying, Is.False, "The action should return to idle.");
        }

        private static void SaveFrame(Camera camera, string name)
        {
            var arguments = System.Environment.GetCommandLineArgs();
            var index = System.Array.IndexOf(arguments, "-kvFpsCapture");
            if (index < 0) return;
            Assert.That(index + 1, Is.LessThan(arguments.Length), "Pass a folder after -kvFpsCapture.");
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));

            const int width = 1280;
            const int height = 720;
            var directory = arguments[index + 1];
            Directory.CreateDirectory(directory);
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }

        private static void RequireLocalAssets()
        {
            if (!Directory.Exists(Path.Combine(Application.dataPath, "FpsViewmodelLabLocal")))
                Assert.Ignore("The licensed FPS lab inputs are staged locally.");
        }
    }
}
