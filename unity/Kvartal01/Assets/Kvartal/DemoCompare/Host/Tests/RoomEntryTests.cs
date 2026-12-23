using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.DemoCompare.Host.Tests
{
    public sealed class RoomEntryTests
    {
        sealed class Probe : IDisposable { public int Disposals; public void Dispose() => Disposals++; }

        [UnityTest]
        public IEnumerator EntryPointsAndTwoIsolatedGenerations()
        {
            yield return new EnterPlayMode();
            int before = UnityEngine.Object.FindObjectsByType<DemoCompareRoom>(FindObjectsSortMode.None).Length;
            Assert.False(DemoCompareRoom.LaunchIfRequested(Array.Empty<string>()));
            Assert.False(DemoCompareRoom.LaunchIfRequested(new[] { "-kvDuo" }));
            Assert.False(DemoCompareRoom.LaunchIfRequested(new[] { RoomLaunch.Flag, "-kvDuo" }));
            Assert.AreEqual(before, UnityEngine.Object.FindObjectsByType<DemoCompareRoom>(FindObjectsSortMode.None).Length);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(DemoCompareRoom.ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            var room = UnityEngine.Object.FindFirstObjectByType<DemoCompareRoom>();
            Assert.NotNull(room);
            var s = room.Selection;
            Assert.IsTrue(DemoCompareRoom.LaunchIfRequested(new[] { RoomLaunch.Flag })); // already active
            Assert.False(s.Available);
            StringAssert.Contains("ARSA", s.Reason);
            Assert.Null(s.SdkSha);
            Assert.False(s.Select(BackendChoice.Open));
            StringAssert.Contains("Open", s.Reason);
            var camera = room.GetComponentInChildren<Camera>();
            var light = room.GetComponentInChildren<Light>();
            Assert.NotNull(camera);
            Assert.NotNull(light);
            var a = new Probe(); var b = new Probe();
            ulong lastToken = 0;
            room.Bind((choice, token, views) =>
            {
                lastToken = token;
                return new RoomLease(choice, "TEST ONLY", "probe",
                    choice == BackendChoice.Arsa ? a : b);
            });
            Assert.True(s.Available);
            var oldViews = room.SessionViews;
            var oldToken = lastToken;
            camera.transform.localPosition = Vector3.right * 3;
            camera.fieldOfView = 77;
            Assert.True(s.Select(BackendChoice.Arsa));
            Assert.AreEqual(1, b.Disposals);
            Assert.IsFalse(oldViews.gameObject.activeSelf);
            Assert.IsFalse(s.Accepts(oldToken));
            Assert.IsTrue(s.Accepts(lastToken));
            Assert.AreNotSame(oldViews, room.SessionViews);
            Assert.AreSame(camera, room.GetComponentInChildren<Camera>());
            Assert.AreEqual(new Vector3(0, 1.6f, -3.2f), camera.transform.localPosition);
            Assert.AreEqual(62.2f, camera.fieldOfView, .01f);
            Assert.AreSame(light, room.GetComponentInChildren<Light>());
            yield return null;
            Assert.IsTrue(oldViews == null);
            s.Dispose();
            Assert.AreEqual(1, a.Disposals);
            yield return new ExitPlayMode();
        }
    }
}
