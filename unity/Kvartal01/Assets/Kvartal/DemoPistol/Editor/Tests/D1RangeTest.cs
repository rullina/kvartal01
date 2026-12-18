using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.DemoPistol.Editor.Tests
{
    // GameCI runs EditMode. Enter the actual generated scene rather than emulating input or PhysX.
    public sealed class D1RangeTest
    {
        [UnityTest]
        public IEnumerator InputThroughCollider()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("Save open scenes before exercising D1.");
            D1BenchMenu.PrepareAcceptanceScene();
            yield return new EnterPlayMode();
            float limit = Time.realtimeSinceStartup + 75f;
            while (D1Bench.AcceptanceResult == 0 && Time.realtimeSinceStartup < limit) yield return null;
            // ExitPlayMode reloads the domain: don't rely on locals crossing it.
            SessionState.SetInt("Kvartal.D1.Tests.Result", D1Bench.AcceptanceResult);
            SessionState.SetString("Kvartal.D1.Tests.Folder", D1Bench.LastEvidenceDirectory ?? "");
            yield return new ExitPlayMode();
            Assert.AreEqual(1, SessionState.GetInt("Kvartal.D1.Tests.Result", -1), "Inspect KV-D1 log for the first failed condition.");
            if (Application.isBatchMode)
            {
                string folder = SessionState.GetString("Kvartal.D1.Tests.Folder", "");
                D1LocalVideo.Encode(folder, "shot");
                D1LocalVideo.Encode(folder, "reload");
            }
        }
    }
}
