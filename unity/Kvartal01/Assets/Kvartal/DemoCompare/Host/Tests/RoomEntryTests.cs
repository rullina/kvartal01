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

        // An iterator-local captured by a lambda is hoisted before the first yield.
        // EnterPlayMode reloads the domain and drops that hidden display class. Allocate an
        // explicit fixture *after* the reload instead: no captured fields on the coroutine.
        sealed class TestFactory
        {
            public readonly Probe A = new Probe(), B = new Probe();
            public ulong LastToken;
            public RoomLease Open(BackendChoice choice, ulong token, Transform views)
            {
                LastToken = token;
                return new RoomLease(choice, "TEST ONLY", "probe", choice == BackendChoice.Arsa ? A : B);
            }
        }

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
            var factory = new TestFactory();
            room.Bind(factory.Open);
            Assert.True(s.Available);
            var oldViews = room.SessionViews;
            var oldToken = factory.LastToken;
            camera.transform.localPosition = Vector3.right * 3;
            camera.fieldOfView = 77;
            Assert.True(s.Select(BackendChoice.Arsa));
            Assert.AreEqual(1, factory.B.Disposals);
            Assert.IsFalse(oldViews.gameObject.activeSelf);
            Assert.IsFalse(s.Accepts(oldToken));
            Assert.IsTrue(s.Accepts(factory.LastToken));
            Assert.AreNotSame(oldViews, room.SessionViews);
            Assert.AreSame(camera, room.GetComponentInChildren<Camera>());
            Assert.AreEqual(new Vector3(0, 1.6f, -3.2f), camera.transform.localPosition);
            Assert.AreEqual(55f, camera.fieldOfView, .01f);
            Assert.AreSame(light, room.GetComponentInChildren<Light>());
            yield return null;
            Assert.IsTrue(oldViews == null);
            s.Dispose();
            Assert.AreEqual(1, factory.A.Disposals);
            yield return new ExitPlayMode();
        }
    }
}
