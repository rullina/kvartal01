using System;
using System.Collections;
using System.IO;
using Kvartal.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.Bench.Tests
{
    public sealed class M4FrameRecorderTests
    {
        [UnityTest]
        public IEnumerator RecordsConsecutiveFramesAcrossEmptyScenesWithoutChangingSettings()
        {
            Assert.AreSame(typeof(KvartalGame).Assembly, typeof(M4FrameRecorder).Assembly,
                "The game route needs frame capture without the benchmark assembly.");
            bool reload = !EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
            yield return new EnterPlayMode(reload);

            string run = Guid.NewGuid().ToString("N");
            string path = Path.Combine(Application.persistentDataPath, $"m4-{run}.json");
            int target = Application.targetFrameRate;
            int sync = QualitySettings.vSyncCount;
            float scale = Time.timeScale;
            try
            {
                var first = SceneManager.CreateScene("M4 first");
                SceneManager.SetActiveScene(first);
                Assert.IsNull(M4FrameRecorder.StartRecording(run, new[] { BenchRunner.Flag }));
                Assert.IsNull(M4FrameRecorder.StartRecording(null, Array.Empty<string>()));
                var recorder = M4FrameRecorder.StartRecording(run, Array.Empty<string>());
                Assert.IsNotNull(recorder);
                for (int i = 0; i < 5; i++) yield return null;
                Time.timeScale = 0f;
                yield return null;
                yield return null;
                Time.timeScale = scale;
                var second = SceneManager.CreateScene("M4 second");
                SceneManager.SetActiveScene(second);
                for (int i = 0; i < 5; i++) yield return null;
                Assert.IsFalse(File.Exists(path));
                var end = SceneManager.CreateScene("M4 end");
                SceneManager.SetActiveScene(end);
                yield return null;
                yield return null;

                var data = JsonUtility.FromJson<M4FrameRecorder.Capture>(File.ReadAllText(path));
                Assert.AreEqual(run, data.run);
                // NUnit compares the boxed SceneHandle and its serialized int as different types.
                Assert.AreEqual((int)end.handle, data.endScene);
                Assert.AreEqual(data.endFrame - data.firstFrame, data.frames.Count);
                Assert.IsTrue(data.frames.Exists(f => f.scene == (int)first.handle && f.paused));
                Assert.IsTrue(data.frames.Exists(f => f.scene == (int)second.handle));
                for (int i = 0; i < data.frames.Count; i++)
                {
                    var sample = data.frames[i];
                    Assert.AreEqual(run, sample.run);
                    Assert.AreEqual(data.firstFrame + i, sample.frame);
                    Assert.Greater(sample.ms, 0f);
                }
                Assert.AreEqual(sync, QualitySettings.vSyncCount);
                Assert.AreEqual(target, Application.targetFrameRate);
                Assert.AreEqual(0, first.rootCount);
                Assert.AreEqual(0, second.rootCount);
            }
            finally
            {
                Time.timeScale = scale;
                File.Delete(path);
            }
        }

        [UnityTearDown]
        public IEnumerator Exit()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
