using Kvartal.Core.State;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Kvartal.Story.FreeRoam.Tests
{
    // EditMode: exercise the serialized scene boundary without importing a model.
    public sealed class ArrivalViewTests : IArrivalHost
    {
        GameObject root;
        Camera shot, player;
        Transform car, boot;
        ArrivalView view;
        RouteInput input;
        string order;

        Transform Pivot(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root.transform, false);
            return t;
        }

        [SetUp]
        public void SetUp()
        {
            order = "";
            root = new GameObject("Arrival test");
            view = root.AddComponent<ArrivalView>();
            shot = Pivot("shot").gameObject.AddComponent<Camera>();
            player = Pivot("player").gameObject.AddComponent<Camera>();
            car = Pivot("car");
            boot = Pivot("boot");
            var editor = new SerializedObject(view);
            editor.FindProperty("shot").objectReferenceValue = shot;
            editor.FindProperty("playerCamera").objectReferenceValue = player;
            editor.FindProperty("car").objectReferenceValue = car;
            editor.FindProperty("body").objectReferenceValue = Pivot("body");
            editor.FindProperty("boot").objectReferenceValue = boot;
            var wheels = editor.FindProperty("wheels");
            wheels.arraySize = 1;
            wheels.GetArrayElementAtIndex(0).objectReferenceValue = Pivot("wheel");
            editor.ApplyModifiedPropertiesWithoutUndo();
            editor.Dispose();
            var route = new Route(new Objectives());
            route.Reached += (id, wave) => order += id;
            input = new RouteInput();
            view.Bind(route, input, this);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void SkipSwitchesCameraBeforeCheckpointAndReleasesCar()
        {
            view.Begin();
            Assert.IsTrue(shot.enabled && !player.enabled);
            Assert.AreEqual(35, shot.fieldOfView, 0.0001);
            Assert.AreEqual(-33.67, shot.transform.position.z, 0.0001);
            Assert.IsTrue(view.Flow.Key(K.E, true, false));
            Assert.AreEqual("startpark", order);
            var moved = new Vector3(12, 0, -19);
            car.position = moved; // owned by the chassis from here on
            view.Flow.Tick(0.9);
            Assert.IsTrue(view.Flow.Key(K.Enter, true, false));
            Assert.AreEqual("startparkfootyard", order);
            var openBoot = Quaternion.AngleAxis(1.755f * Mathf.Rad2Deg, Vector3.right);
            Assert.That(Quaternion.Angle(openBoot, boot.localRotation), Is.LessThan(0.001f));
            input.Room = "вестибюль";
            view.Flow.Tick(1);
            view.Flow.Tick(1);
            Assert.AreEqual("startparkfootyardentered", order);
            Assert.AreEqual(moved, car.position);
        }

        [Test]
        public void RestoreDoesNotPlayArrivalOrReplaceTransforms()
        {
            input.PlayerPos = new Vec3(10, 1.5f, 8);
            car.position = Vector3.left;
            view.Restore("stairs");
            view.Flow.Tick(1);
            Assert.IsTrue(player.enabled && !shot.enabled);
            Assert.AreEqual(Vector3.left, car.position);
            Assert.AreEqual(1.5f, input.PlayerPos.Y);
            Assert.AreEqual("", order);
        }

        public void BeginDrive(bool motorRunning) => order += "start";
        public void SetLights(float stop, float light) { }
        public void Motor(float progress, float brake) { }
        public void ParkAndInstallSeat(bool playSounds) => order += "park";
        public void RequestSeat() => order += "seat";
        public void BuildingHint() => order += "entered";

        public void SpawnOnFoot(Vector3 feet, float yawDegrees, float pitchDegrees)
        {
            Assert.IsTrue(!shot.enabled && player.enabled);
            Assert.AreEqual(-20.55f, feet.z, 0.0001f);
            Assert.AreEqual(0, yawDegrees);
            Assert.AreEqual(0.06f * Mathf.Rad2Deg, pitchDegrees, 0.0001f);
            order += "foot";
        }
    }
}
