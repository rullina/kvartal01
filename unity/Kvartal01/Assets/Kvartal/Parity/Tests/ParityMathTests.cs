using NUnit.Framework;
using UnityEngine;

namespace Kvartal.Parity.Tests
{
    /// <summary>EditMode tests unrun because Unity was unavailable in the cloud. Expectations derived manually from Godot forward = -Z.</summary>
    public class ParityMathTests
    {
        const float Eps = 1e-4f;

        static ParityPointsFile Cfg() { return new ParityPointsFile { eye_height = 1.59f, player_fov_v = 62.205299f, free_fov_default = 70f }; }

        [Test]
        public void ZIsMirrored()
        {
            Assert.AreEqual(new Vector3(1, 2, -3), ParityMath.ToUnity(new Vector3(1, 2, 3)));
        }

        [Test]
        public void PlayerYawZeroLooksAlongPlusZ()
        {
            // Godot look direction -Z becomes +Z after S.
            Vector3 f = ParityMath.PlayerRotation(0f, 0f) * Vector3.forward;
            Assert.AreEqual(0f, f.x, Eps);
            Assert.AreEqual(0f, f.y, Eps);
            Assert.AreEqual(1f, f.z, Eps);
        }

        [Test]
        public void PlayerYawHalfPiLooksAlongMinusX()
        {
            // Godot yaw=+π/2 rotates (0,0,-1) to (-1,0,0). S preserves X.
            Vector3 f = ParityMath.PlayerRotation(Mathf.PI / 2f, 0f) * Vector3.forward;
            Assert.AreEqual(-1f, f.x, Eps);
            Assert.AreEqual(0f, f.z, Eps);
        }

        [Test]
        public void PlayerPositivePitchLooksUp()
        {
            Assert.Greater((ParityMath.PlayerRotation(0f, 0.5f) * Vector3.forward).y, 0f);
        }

        [Test]
        public void PlayerCameraSitsAtEyeHeight()
        {
            var p = new ParityPoint { mode = "player", pos = new[] { -5.28f, 4.43f, 9.04f }, yaw = 0.65f, pitch = 0.055f };
            Assert.IsTrue(ParityMath.TryCameraPose(p, Cfg(), out var pos, out _, out var fov));
            Assert.AreEqual(4.43f + 1.59f, pos.y, Eps);
            Assert.AreEqual(-9.04f, pos.z, Eps);
            Assert.AreEqual(62.205299f, fov, Eps);
        }

        [Test]
        public void FreeCameraLooksAtTarget()
        {
            var p = new ParityPoint { mode = "free", pos = new[] { 30f, 3.2f, 31f }, look_at = new[] { -5f, 4f, 14f } };
            Assert.IsTrue(ParityMath.TryCameraPose(p, Cfg(), out var pos, out var rot, out var fov));
            Vector3 want = (ParityMath.ToUnity(p.look_at) - pos).normalized;
            Assert.AreEqual(0f, Vector3.Angle(want, rot * Vector3.forward), 1e-2f);
            Assert.AreEqual(70f, fov, Eps);
        }

        [Test]
        public void PointWithoutPositionIsRefused()
        {
            Assert.IsFalse(ParityMath.TryCameraPose(new ParityPoint { mode = "player" }, Cfg(), out _, out _, out _));
        }

        [Test]
        public void ParsesPointsJson()
        {
            const string json = "{\"schema\":1,\"size\":[1024,576],\"godot\":{\"eye_height\":1.59,\"player_fov_v\":62.2},\"points\":[" +
                "{\"id\":\"room_203\",\"mode\":\"player\",\"k\":0.0,\"pos\":[-5.28,4.43,9.04],\"yaw\":0.65,\"pitch\":0.055,\"look_at\":[],\"settle\":40,\"prep\":{\"id\":\"school_lights_on\",\"note\":\"x\"}}," +
                "{\"id\":\"roof_night\",\"mode\":\"player\",\"pos\":[],\"resolve\":{\"pos\":\"marker\"},\"prep\":{}}]}";
            var f = ParityPointsFile.Parse(json);
            Assert.AreEqual(2, f.points.Length);
            Assert.AreEqual(1024, f.Width);
            Assert.IsTrue(f.points[0].HasPos);
            Assert.IsTrue(f.points[0].HasPrep);
            Assert.IsFalse(f.points[1].HasPos);
        }
    }
}
