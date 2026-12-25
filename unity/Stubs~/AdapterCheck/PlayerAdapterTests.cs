using System;
using Kvartal.Core.Player;
using Kvartal.Core.Player.Adapter;
using NUnit.Framework;
using UnityEngine;
using CoreVector3 = System.Numerics.Vector3;
using CoreVector2 = System.Numerics.Vector2;

namespace Kvartal.AdapterCheck
{
    /// <summary>Test player adapter axis conversion, step-up, ladder and camera behavior with stubs, without Unity physics.</summary>
    public class PlayerAdapterTests
    {
        PlayerAdapter player;
        Camera cam;

        sealed class Keys : IPlayerInputSource
        {
            public bool Forward { get; set; }
            public bool Back => false;
            public bool Left => false;
            public bool Right => false;
            public bool Run => false;
            public bool Crouch => false;
            public bool Jump => false;
            public bool Aim => false;
            public bool ToggleProneDown => false;
            public bool LookLeft { get; set; }
            public bool LookRight => false;
            public bool LookUp { get; set; }
            public bool LookDown => false;
            public float Mx, My;
            public void MouseDelta(out float x, out float y) { x = Mx; y = My; }
        }

        [SetUp]
        public void Setup()
        {
            StubScene.Clear();
            Physics.CapsuleHandler = null;
            CharacterController.MoveHandler = null;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 1f / 60f;
            Time.deltaTime = 1f / 60f;
            Time.unscaledDeltaTime = 1f / 60f;
            var go = new GameObject("player");
            go.AddComponent<CharacterController>();
            var headGo = new GameObject("head");
            headGo.transform.parent = go.transform;
            var camGo = new GameObject("cam");
            camGo.transform.parent = headGo.transform;
            cam = camGo.AddComponent<Camera>();
            player = go.AddComponent<PlayerAdapter>();
            player.head = headGo.transform;
            player.cam = cam;
            player.bob = false;
            StubScene.Invoke(player, "Awake");
        }

        static void Fixed(PlayerAdapter p) => StubScene.Invoke(p, "FixedUpdate");
        static void Upd(PlayerAdapter p) => StubScene.Invoke(p, "Update");

        [Test]
        public void ForwardWalkMovesAlongPlusZInUnity()
        {
            // Floor stub accepts the full move and reports grounded on every tick.
            CharacterController.MoveHandler = (c, m) => (new Vector3(m.x, 0f, m.z), true);
            var keys = new Keys { Forward = true };
            player.InputSource = keys;
            player.World.SetGrounded(true);
            for (int i = 0; i < 60; i++)
                Fixed(player);
            Assert.Greater(player.transform.position.z, 2f, "вперёд в Unity — +Z");
            Assert.AreEqual(0f, player.transform.position.x, 1e-4);
            Assert.That(player.Locomotion.Velocity.Z, Is.LessThan(-3f), "в осях ядра вперёд — −Z");
        }

        [Test]
        public void AutoStepUsesCapsuleCastsAndRaisesBody()
        {
            CharacterController.MoveHandler = (c, m) => (new Vector3(m.x, 0f, m.z), true);
            int calls = 0;
            Physics.CapsuleHandler = (Vector3 p1, Vector3 p2, float r, Vector3 dir, out RaycastHit hit, float maxD, int mask, QueryTriggerInteraction q) =>
            {
                calls++;
                hit = default;
                bool forward = Mathf.Abs(dir.z - 1f) < 1e-4f;
                bool up = dir.y > 0.9f;
                bool down = dir.y < -0.9f;
                if (forward && p1.y < 0.5f)                       // ledge blocks movement with its normal facing the player (−Z in Unity)
                {
                    hit = new RaycastHit { normal = new Vector3(0, 0, -1), distance = 0.01f };
                    return true;
                }
                if (down)                                         // top of the ledge 0.12 m above the starting position
                {
                    hit = new RaycastHit { normal = Vector3.up, distance = 0.18f };
                    return true;
                }
                return false;
            };
            player.InputSource = new Keys { Forward = true };
            player.World.SetGrounded(true);
            Fixed(player);
            Assert.AreEqual(4, calls, "четыре пробных хода: вперёд, вверх, вперёд над уступом, вниз");
            Assert.AreEqual(0.12f + 0.004f, player.transform.position.y, 0.03f, "поднят на 0,3 − 0,18 + 0,004 за один подъём");
            Assert.Less(player.Locomotion.StepEase, -0.1);
        }

        [Test]
        public void CameraYawPitchAndFov()
        {
            player.InputSource = new Keys();
            player.View.Yaw = Math.PI / 2;      // look left in Godot coordinates
            player.View.Pitch = 0.5;            // up
            Upd(player);
            Vector3 look = player.head.localRotation * (cam.transform.localRotation * Vector3.forward);
            Assert.AreEqual(-Mathf.Cos(0.5f), look.x, 1e-4, "yaw 90° в Godot — влево (−X в обоих мирах)");
            Assert.Greater(look.y, 0.3f, "pitch > 0 — вверх");
            Assert.AreEqual(62.2f, cam.fieldOfView, 0.2f);
            Assert.AreEqual(1.59f, player.head.localPosition.y, 1e-4);
        }

        [Test]
        public void MouseAndArrowsTurnTheView()
        {
            var keys = new Keys { Mx = 100, My = 0 };
            player.InputSource = keys;
            Upd(player);
            double mouseYaw = -100 * PlayerView.MouseSens * 1.5;
            Assert.AreEqual(mouseYaw, player.View.Yaw, 1e-9, "вправо — yaw уменьшается");
            keys.Mx = 0;
            keys.LookLeft = true;
            Fixed(player);
            Assert.Greater(player.View.Yaw, mouseYaw + 0.02);
        }

        [Test]
        public void LadderZoneIsFoundByBounds()
        {
            CharacterController.MoveHandler = (c, m) => (Vector3.zero, true);
            var ladderGo = new GameObject("ladder");
            var box = ladderGo.AddComponent<BoxCollider>();
            box.BoundsOverride = new Bounds(new Vector3(0, 4, 0.4f), new Vector3(1.6f, 8f, 1f));
            var bottom = new GameObject("b").transform; bottom.position = new Vector3(0, 0, 0.5f);
            var top = new GameObject("t").transform; top.position = new Vector3(0, 5, 0.5f);
            var exit = new GameObject("e").transform; exit.position = new Vector3(0, 5.2f, 2.5f);
            var ladder = ladderGo.AddComponent<PlayerLadder>();
            ladder.zone = box; ladder.bottom = bottom; ladder.top = top; ladder.exit = exit;
            StubScene.Invoke(ladder, "OnEnable");
            player.transform.position = new Vector3(0, 0.02f, 0);
            player.InputSource = new Keys { Forward = true };
            player.World.SetGrounded(true);
            for (int i = 0; i < 30; i++)
                Fixed(player);
            Assert.IsTrue(player.Locomotion.Climbing, "смотрит на лестницу (+Z в Unity) и жмёт W");
            Assert.Greater(player.transform.position.y, 0.5f);
            var zone = ladder.ToCore();
            Assert.AreEqual(-0.5f, zone.Bottom.Z, 1e-5, "ядро получает ось Z с обратным знаком");
            PlayerLadder.All.Clear();
        }

        [Test]
        public void SlowMotionKeepsRealStep()
        {
            PlayerAdapter.SetTimeScale(0.25f);
            Assert.AreEqual(0.25f / 60f, Time.fixedDeltaTime, 1e-9);
            Assert.AreEqual(0.25f, Time.timeScale);
        }
    }
}
