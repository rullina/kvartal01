using System;
using System.Numerics;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Core.Player.Tests
{
    public sealed class ContractTests
    {
        [Fact]
        public void Locomotion_Layers_And_Vec3_Bridge_Match_Contracts()
        {
            Assert.Equal(CollisionLayers.Player, PlayerLocomotion.CollisionLayer);
            Assert.Equal(LayerMasks.PlayerMove, PlayerLocomotion.MoveMask);
            Assert.Equal(LayerMasks.PlayerMoveWithCrowd, PlayerLocomotion.MoveWithCrowdMask);

            var v = new Vector3(1.5f, -2.25f, 3.75f);
            Vec3 c = PlayerLocomotion.ToContract(v);
            Assert.Equal(v, PlayerLocomotion.FromContract(c));
        }

        [Fact]
        public void Locomotion_EyeHeight_Uses_ISettingsService_Bob()
        {
            var loco = new PlayerLocomotion();
            var env = new FlatEnv();
            for (int i = 0; i < 12; i++)
                loco.Tick(new PlayerInput(new Vector2(0, -1)), 1.0 / 60.0, 1.0 / 60.0, env);

            Assert.Equal(PlayerLocomotion.ToContract(loco.Velocity), loco.VelocityContract);

            var bobOn = new FakeSettings { Bob = true };
            var bobOff = new FakeSettings { Bob = false };
            Assert.Equal(loco.EyeHeight(true), loco.EyeHeight(bobOn), 12);
            Assert.Equal(loco.EyeHeight(false), loco.EyeHeight(bobOff), 12);
        }

        [Fact]
        public void PlayerView_Uses_ISettingsService_DamageInfo_And_Vec3()
        {
            var view = new PlayerView();
            var shakeOff = new FakeSettings { Shake = false, Fov = 90 };
            var shakeOn = new FakeSettings { Shake = true, Fov = 94 };

            // Shake=false блокирует Hurt и BlastShake
            view.Hurt(new DamageInfo(25.0, DamageKind.Bullet, new Vec3(0, 0, -5), "police"), shakeOff);
            Assert.Equal(0.0, view.HurtKick);
            view.BlastShake(3.0, 10.0, shakeOff);
            Assert.Equal(0.0, view.HurtKick);

            // Shake=true применяет kick от DamageInfo и взрыва
            view.Hurt(new DamageInfo(25.0, DamageKind.Bullet, new Vec3(0, 0, -5), "police"), shakeOn);
            Assert.True(view.HurtKick > 0.0);
            double afterHurt = view.HurtKick;
            view.BlastShake(3.0, 10.0, shakeOn);
            Assert.True(view.HurtKick >= afterHurt);

            // VerticalFov через ISettingsService.Fov
            Assert.Equal(view.VerticalFov(94, 16.0 / 9.0), view.VerticalFov(16.0 / 9.0, shakeOn), 12);
            Assert.Equal(view.VerticalFov(90, 16.0 / 9.0), view.VerticalFov(16.0 / 9.0, shakeOff), 12);

            // LookAt(Vec3) совпадает с LookAt(Vector3)
            var vA = new PlayerView();
            var vB = new PlayerView();
            vA.LookAt(new Vector3(3f, 1.5f, -4f));
            vB.LookAt(new Vec3(3f, 1.5f, -4f));
            Assert.Equal(vA.Yaw, vB.Yaw, 12);
            Assert.Equal(vA.Pitch, vB.Pitch, 12);

            // CameraRotationContract совпадает с CameraRotation
            var rA = vA.CameraRotation(0.016, true, new Vector2(0.01f, -0.02f));
            var rB = vB.CameraRotationContract(0.016, true, new Vector2(0.01f, -0.02f));
            Assert.Equal(PlayerLocomotion.ToContract(rA), rB);
        }

        sealed class FlatEnv : IPlayerEnvironment
        {
            public bool IsGrounded => true;
            public bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance) => false;
            public PlayerMotion Move(Vector3 velocity, PlayerCapsule capsule, double gameDelta) =>
                new PlayerMotion(new Vector3(velocity.X, 0f, velocity.Z), true);
        }

        sealed class FakeSettings : ISettingsService
        {
            public int Fov { get; set; } = 94;
            public double Sensitivity => 1.0;
            public bool InvertY => false;
            public bool Subtitles => true;
            public bool Bob { get; set; } = true;
            public bool Shake { get; set; } = true;
            public bool Marker => true;
            public int Quality => -1;
            public int AutoLevel => 3;
            public double Volume(string channel) => 100.0;
            public bool Held(int action) => false;
            public string KeyName(int action) => "";
            public event Action Changed { add { } remove { } }
        }
    }
}
