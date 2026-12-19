using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.SandboxPhysics.Tests
{
    public sealed class SandboxPhysicsSceneTests
    {
        const string ScenePath = "Assets/Kvartal/SandboxPhysics/Scenes/SandboxPhysicsTest.unity";
        Scene fixture;
        Scene previousScene;

        [UnityTest]
        public IEnumerator FixturePassesThreeResetCycles()
        {
            bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
            yield return new EnterPlayMode(reload);

            previousScene = SceneManager.GetActiveScene();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            fixture = SceneManager.GetSceneByPath(ScenePath);
            Assert.That(fixture.isLoaded, Is.True);
            Assert.That(SceneManager.SetActiveScene(fixture), Is.True);
            var demo = fixture.GetRootGameObjects().Select(root => root.GetComponent<SandboxPhysicsDemo>())
                .Single(component => component != null);
            yield return null;

            for (int cycle = 1; cycle <= 3; cycle++)
                LogAssert.Expect(LogType.Log, $"Sandbox physics cycle {cycle}: PASS");
            LogAssert.Expect(LogType.Log, "PASS: 3 cycles");
            demo.RunResetCycles();
            Assert.That(demo.IsRunning, Is.True);
            double deadline = EditorApplication.timeSinceStartup + 60;
            while (demo.IsRunning && EditorApplication.timeSinceStartup < deadline)
                yield return null;
            Assert.That(demo.IsRunning, Is.False, "Physics fixture exceeded 60 seconds.");
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (fixture.IsValid() && fixture.isLoaded)
            {
                if (previousScene.IsValid() && previousScene.isLoaded)
                    SceneManager.SetActiveScene(previousScene);
                yield return SceneManager.UnloadSceneAsync(fixture);
            }
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }
    }
}
