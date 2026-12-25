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
            public static RoomLease Unavailable(BackendChoice choice, ulong token, Transform views) =>
                throw new NotSupportedException(choice == BackendChoice.Arsa ? "ARSA" : "Open");

            public RoomLease Open(BackendChoice choice, ulong token, Transform views)
            {
                LastToken = token;
                return new RoomLease(choice, "TEST ONLY", "probe", choice == BackendChoice.Arsa ? A : B);
            }
        }

        [UnityTest, Explicit("Requires local ARSA and pinned Open SDK libraries.")]
        public IEnumerator NativeRoomSwitchesArsaOpenArsaAndReleasesOldViews()
        {
            yield return new EnterPlayMode();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(DemoCompareRoom.ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var room = UnityEngine.Object.FindFirstObjectByType<DemoCompareRoom>();
            Assert.NotNull(room);
            var camera = room.Camera;
            var light = room.GetComponentInChildren<Light>();
            var selection = room.Selection;
            Assert.That(selection.Available, Is.True, selection.Reason);
            Assert.That(selection.SdkSha, Is.EqualTo("f93b0d864304123d0ca2f792dc8d5a20e5de368a"));
            var first = room.SessionViews;
            Assert.That(first.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.EqualTo(2));

            Assert.That(selection.Select(BackendChoice.Open), Is.True, selection.Reason);
            Assert.That(selection.SdkSha, Is.EqualTo("2ff3653bf97b6edf44e1572fbdea45a8fd4b871c"));
            Assert.That(first.gameObject.activeSelf, Is.False);
            var opened = room.SessionViews;
            Assert.That(opened.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.EqualTo(2));
            Assert.That(opened.Find("Спецназ/Open anchor 20"), Is.Not.Null);
            Assert.That(opened.Find("Гражданский/Open anchor 20"), Is.Not.Null);

            Assert.That(selection.Restart(), Is.True, selection.Reason);
            Assert.That(opened.gameObject.activeSelf, Is.False);
            var reset = room.SessionViews;
            Assert.That(reset, Is.Not.SameAs(opened));
            Assert.That(selection.Select(BackendChoice.Arsa), Is.True, selection.Reason);
            Assert.That(reset.gameObject.activeSelf, Is.False);
            Assert.That(room.SessionViews.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.EqualTo(2));
            Assert.That(room.Camera, Is.SameAs(camera));
            Assert.That(room.GetComponentInChildren<Light>(), Is.SameAs(light));
            yield return null;
            Assert.That(first == null && opened == null && reset == null, Is.True);
            yield return new ExitPlayMode();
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
            s.Select(BackendChoice.Arsa); // the room opens in the arena; this check follows ARSA
            room.Bind(TestFactory.Unavailable);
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
            Assert.AreEqual(new Vector3(0, 1.38f, 2.95f), camera.transform.localPosition);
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
