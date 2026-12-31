using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.Game.Tests
{
    // Unity 6 refuses additive edit-mode scenes beside the initial untitled batch scene.
    // The build tests also need a saved host to restore after composing the courtyard.
    [SetUpFixture]
    public sealed class BatchSceneHost
    {
        string temporary;

        [OneTimeSetUp]
        public void SaveBatchHost()
        {
            if (!Application.isBatchMode || SceneManager.sceneCount!=1) return;
            var scene=SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || !string.IsNullOrEmpty(scene.path)) return;
            var path=AssetDatabase.GenerateUniqueAssetPath("Assets/OneMapEditHost.unity");
            Assert.That(EditorSceneManager.SaveScene(scene,path),Is.True);
            temporary=path;
        }

        [OneTimeTearDown]
        public void RemoveBatchHost()
        {
            if (temporary==null) return;
            var scene=SceneManager.GetSceneByPath(temporary);
            if (scene.IsValid() && scene.isLoaded)
            {
                if (SceneManager.sceneCount==1)
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                else EditorSceneManager.CloseScene(scene,true);
            }
            Assert.That(AssetDatabase.DeleteAsset(temporary),Is.True);
        }
    }
}
