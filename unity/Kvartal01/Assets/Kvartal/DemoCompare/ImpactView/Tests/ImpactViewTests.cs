using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoCompare.ImpactView.Tests
{
    public sealed class ImpactViewTests
    {
        private GameObject host, anchor;
        private ImpactView view;
        private readonly Vector3 point = new Vector3(1, 2, 3);

        [SetUp] public void SetUp()
        {
            host = new GameObject("C3 test session");
            anchor = new GameObject("C2 unit anchor");
            view = host.AddComponent<ImpactView>();
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(anchor);
        }

        private bool Put(string id, bool confirmed, ImpactSurface surface, out Transform cue) =>
            view.TryPresent(id, confirmed, surface, point, Vector3.forward, anchor.transform, out cue);

        [Test] public void RejectsMissAndDuplicatesEvenAfterTheVisualExpires()
        {
            Assert.False(Put("id", false, ImpactSurface.Actor, out _));
            Assert.AreEqual(0, view.VisibleCount);
            Assert.True(Put("id", true, ImpactSurface.Actor, out var cue));
            Assert.AreEqual(2, cue.GetComponentsInChildren<LineRenderer>().Length);
            Assert.False(Put("id", true, ImpactSurface.Environment, out _));
            view.Refresh(Time.unscaledTimeAsDouble + 100);
            Assert.AreEqual(0, view.VisibleCount);
            Assert.False(Put("id", true, ImpactSurface.Actor, out _));
            view.ResetPresentation();
            Assert.True(Put("id", true, ImpactSurface.Actor, out _));
        }

        [Test] public void FollowsAnchorPositionAndRotationButEnvironmentStaysPut()
        {
            anchor.transform.SetPositionAndRotation(new Vector3(-2, 0, 1), Quaternion.Euler(0, 35, 0));
            Assert.True(Put("a", true, ImpactSurface.Actor, out var a));
            Assert.True(Put("w", true, ImpactSurface.Environment, out var w));
            var local = anchor.transform.InverseTransformPoint(a.position);
            var normal = anchor.transform.InverseTransformDirection(a.forward);
            var world = w.position;
            var worldRot = w.rotation;
            anchor.transform.SetPositionAndRotation(new Vector3(9, 5, -1), Quaternion.Euler(25, 80, 10));
            host.transform.SetPositionAndRotation(Vector3.up * 10f, Quaternion.Euler(90, 0, 0));
            Assert.That(Vector3.Distance(anchor.transform.TransformPoint(local), a.position), Is.LessThan(0.0001f));
            Assert.That(Vector3.Angle(anchor.transform.TransformDirection(normal), a.forward), Is.LessThan(0.1f));
            Assert.That(w.position, Is.EqualTo(world));
            Assert.That(Quaternion.Angle(w.rotation, worldRot), Is.LessThan(0.01f));
            Assert.IsNull(w.parent);
            anchor.SetActive(false);
            view.Refresh(Time.unscaledTimeAsDouble);
            Assert.AreEqual(1, view.VisibleCount);
            Assert.False(a);
            Assert.True(w);
            view.ResetPresentation();
            Assert.False(w);
        }

        [Test] public void MissingOrInvalidAnchorIsNotAnEnvironmentHit()
        {
            Assert.False(view.TryPresent("a", true, ImpactSurface.Actor, point, Vector3.up, null, out _));
            anchor.SetActive(false);
            Assert.False(Put("a", true, ImpactSurface.Actor, out _));
            Assert.False(view.TryPresent("zero", true, ImpactSurface.Environment, point, Vector3.zero, null, out _));
            Assert.False(view.TryPresent("nan", true, ImpactSurface.Environment, point * float.NaN, Vector3.up, null, out _));
            Assert.False(Put("unknown", true, (ImpactSurface)99, out _));
            Assert.AreEqual(0, view.VisibleCount);
        }

        [Test] public void ProfileChangesAreImmediateAndNotRetroactive()
        {
            Assert.True(Put("a", true, ImpactSurface.Actor, out var a));
            view.Profile = ImpactCues.Decal;
            Assert.IsFalse(a.Find("Contact pulse"));
            Assert.IsTrue(a.Find("Surface ring"));
            view.Profile = ImpactCues.All;
            Assert.IsFalse(a.Find("Contact pulse"));
            view.Profile = ImpactCues.None;
            Assert.AreEqual(0, view.VisibleCount);
            Assert.False(Put("b", true, ImpactSurface.Actor, out _));
            view.Profile = ImpactCues.Pulse;
            Assert.False(Put("b", true, ImpactSurface.Actor, out _));
            Assert.True(Put("c", true, ImpactSurface.Actor, out var c));
            Assert.IsTrue(c.Find("Contact pulse"));
            Assert.IsFalse(c.Find("Surface ring"));
        }

        [Test] public void OldestIsEvictedButCannotReplayAndLifetimesAreIndependent()
        {
            Assert.True(Put("oldest", true, ImpactSurface.Environment, out var oldest));
            for (int i = 1; i <= 48; ++i)
                Assert.True(Put(i.ToString(), true, ImpactSurface.Environment, out _));
            Assert.False(oldest);
            Assert.AreEqual(48, view.VisibleCount);
            Assert.False(Put("oldest", true, ImpactSurface.Actor, out _));
            Assert.True(Put("last", true, ImpactSurface.Environment, out var last));
            var now = Time.unscaledTimeAsDouble;
            view.Refresh(now + 1);
            Assert.IsFalse(last.Find("Contact pulse"));
            Assert.IsTrue(last.Find("Surface ring"));
            view.Refresh(now + 20);
            Assert.AreEqual(0, view.VisibleCount);
        }

        [Test] public void DisableCleansDetachedWorldMarksAndResetBeginsANewRun()
        {
            Assert.True(Put("one", true, ImpactSurface.Environment, out var world));
            view.enabled = false;
            Assert.False(world);
            Assert.AreEqual(0, view.VisibleCount);
            Assert.False(Put("two", true, ImpactSurface.Actor, out _));
            view.enabled = true;
            Assert.True(Put("one", true, ImpactSurface.Environment, out _));
        }
    }
}
