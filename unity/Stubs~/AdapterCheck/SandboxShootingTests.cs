using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Weapons;
using Kvartal.Weapons.Sandbox;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.AdapterCheck
{
    public sealed class SandboxShootingTests
    {
        sealed class User : IWeaponUser
        {
            public double Crouch => 0;
            public double Zoom => 0;
            public bool Held => false;
            public double Pitch { get; set; }
            public double Yaw { get; set; }
            public Vec3 CamPosition => new Vec3(0, 1.59f, 0);
            public Vec3 CamForward => new Vec3(0, 0, -1);
            public Vec3 CamRight => new Vec3(1, 0, 0);
            public Vec3 CamUp => new Vec3(0, 1, 0);
        }

        sealed class Receiver : MonoBehaviour, IBulletTarget
        {
            public int Calls;
            public BulletHitInfo Last;
            public bool BulletHit(BulletHitInfo info) { Calls++; Last = info; return true; }
        }

        [SetUp]
        public void Setup() { StubScene.Clear(); Physics.Handler = null; }
        [TearDown]
        public void Cleanup() { Physics.Handler = null; StubScene.Clear(); }

        [Test]
        public void PistolToParentTargetThenEmptyAndReload()
        {
            var player = new GameObject("player");
            var target = new GameObject("inert target");
            var receiver = target.AddComponent<Receiver>();
            var child = new GameObject("collider");
            child.transform.parent = target.transform;
            var collider = child.AddComponent<BoxCollider>();
            var world = new UnityBulletWorld { playerRoot = player.transform, mask = CollisionLayers.ToUnityMask(LayerMasks.Bullet) };
            Physics.Handler = (Vector3 o, Vector3 d, RaycastHit[] r, float max, int mask, QueryTriggerInteraction q) =>
            {
                Assert.Greater(d.z, 0f);
                r[0] = new RaycastHit { point = o + d, normal = new Vector3(0, 0, -1), distance = 1, collider = collider };
                return 1;
            };
            var session = new SandboxPistolSession(new User(), new SystemRandomSource(1));
            BulletHitInfo landed = null;
            int surfaces = 0;
            session.Simulator.HitLanded += hit => landed = hit;
            session.Simulator.SurfaceImpact += (_, __) => surfaces++;
            session.Frame(false, false, 1); // finish draw
            int capacity = session.Weapon.Ammo.Mag;
            int reserve = session.Weapon.Ammo.Reserve;
            for (int i = 0; i < capacity; i++)
            {
                session.Frame(true, false, 0);
                Assert.AreEqual(capacity - i - 1, session.Weapon.Ammo.Mag);
                session.Physics(1.0 / 60, world);
                Assert.AreEqual(i + 1, receiver.Calls);
                Assert.AreSame(receiver.Last, landed);
                Assert.AreSame(receiver, landed.Collider.Target);
                Assert.AreEqual("rifle", landed.Source);
                Assert.Greater(landed.Damage, 0);
                session.Physics(0.25, world);
            }
            Assert.AreEqual(0, surfaces);
            Assert.AreEqual(reserve, session.Weapon.Ammo.Reserve);
            session.Frame(false, true, 0); // explicit R with empty magazine
            Assert.IsTrue(session.Weapon.Ammo.Reloading);
            session.Frame(true, false, 0); // click cannot fire during reload
            session.Physics(1.0 / 60, world);
            Assert.AreEqual(capacity, receiver.Calls);
            Assert.AreEqual(0, session.Simulator.Shots.Count);
            session.Frame(false, false, 3);
            Assert.AreEqual(capacity, session.Weapon.Ammo.Mag);
            Assert.AreEqual(reserve - capacity, session.Weapon.Ammo.Reserve);
            session.Frame(true, false, 0);
            session.Physics(1.0 / 60, world);
            Assert.AreEqual(capacity + 1, receiver.Calls);
            Assert.AreEqual(capacity - 1, session.Weapon.Ammo.Mag);
        }

        [Test]
        public void EmptyClickStartsNativeReloadWithoutLaunchingBullet()
        {
            var session = new SandboxPistolSession(new User(), new SystemRandomSource(2));
            session.Frame(false, false, 1);
            session.Weapon.Ammo.Mag = 0;
            session.Frame(true, false, 0);
            Assert.AreEqual(0, session.Simulator.Shots.Count);
            Assert.IsTrue(session.Weapon.Ammo.Reloading);
            session.Frame(false, false, 3);
            Assert.AreEqual(session.Weapon.Ammo.MagSize, session.Weapon.Ammo.Mag);
            session.Weapon.Ammo.Mag = session.Weapon.Ammo.Reserve = 0;
            session.Frame(true, false, 0);
            Assert.IsFalse(session.Weapon.Ammo.Reloading);
            Assert.AreEqual(0, session.Simulator.Shots.Count);
        }
    }
}
