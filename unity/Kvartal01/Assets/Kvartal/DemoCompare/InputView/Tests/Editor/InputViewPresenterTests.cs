using System;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoCompare.InputView.Tests
{
    public class InputViewPresenterTests
    {
        private GameObject host;
        private GameObject eye;
        private InputViewPresenter presenter;
        private Camera camera;

        [SetUp]
        public void SetUp()
        {
            host = new GameObject("C1 Test Host");
            eye = new GameObject("C1 Test Eye");
            presenter = host.AddComponent<InputViewPresenter>();
            camera = eye.AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(eye);
        }

        [Test]
        public void MissingDependenciesFailBeforeChangingCameraOrSubmitting()
        {
            float oldFov = camera.fieldOfView;
            Assert.Throws<ArgumentNullException>(() => presenter.Begin(null, _ => Assert.Fail()));
            Assert.Throws<ArgumentNullException>(() => presenter.Begin(camera, null));
            Assert.That(camera.fieldOfView, Is.EqualTo(oldFov));
        }

        [Test]
        public void EntryUsesOnlyProvidedEyeAndIsExplicitlyRestartable()
        {
            camera.transform.position = new Vector3(8, 2, -6);
            camera.transform.rotation = Quaternion.Euler(9, 32, 0);
            var start = camera.transform.position;
            int submissions = 0;
            presenter.Begin(camera, _ => ++submissions, verticalFov: 71);
            Assert.That(camera.fieldOfView, Is.EqualTo(71).Within(0.0001));
            Assert.That(camera.transform.position, Is.EqualTo(start));
            Assert.That(Quaternion.Angle(camera.transform.rotation, Quaternion.Euler(9,32,0)), Is.LessThan(0.05));
            Assert.Throws<InvalidOperationException>(() => presenter.Begin(camera, _ => ++submissions));
            presenter.SetMenuOrPause(true);
            presenter.SetMenuOrPause(false);
            presenter.End();
            presenter.Begin(camera, _ => ++submissions, verticalFov: 52);
            Assert.That(camera.fieldOfView, Is.EqualTo(52).Within(0.0001));
            Assert.That(submissions, Is.Zero);
        }
    }
}
