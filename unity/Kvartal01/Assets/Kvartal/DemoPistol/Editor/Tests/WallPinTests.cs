using Kvartal.Contracts;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.DemoPistol.Editor.Tests
{
    public sealed class WallPinTests
    {
        [TestCase(.32f, 0f, 0f, .348f, true)]
        [TestCase(.56f, 0f, 0f, .348f, false)]
        [TestCase(.47f, 0f, 0f, .628f, false)]
        [TestCase(.32f, .55f, 0f, .628f, false)]
        [TestCase(.32f, 0f, 78f, .628f, false)]
        [TestCase(.10f, 0f, 0f, .628f, false)]
        public void FindsOnlyReachableWallBehindSegment(float depth, float side, float angle, float reach, bool expected)
        {
            var root = new GameObject("Test actor");
            var part = new GameObject("Test segment");
            var block = new GameObject("Test wall");
            var origin = new Vector3(424, 4, 588);
            try
            {
                root.transform.position = origin;
                part.transform.SetParent(root.transform, false);
                part.layer = CollisionLayers.ToUnityLayer(CollisionLayers.Hitbox);
                var host = part.AddComponent<BoxCollider>();
                host.center = Vector3.forward * .10f;
                host.size = new Vector3(.30f, .40f, .20f);
                block.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
                block.transform.SetPositionAndRotation(origin + new Vector3(side, 0, depth),
                    Quaternion.Euler(angle, 0f, 0f));
                var wall = block.AddComponent<BoxCollider>();
                wall.size = new Vector3(.45f, .70f, .024f);
                wall.center = Vector3.forward * .012f;
                Physics.SyncTransforms();
                Assert.That(new WallPinProbe().FindWall(root.transform, host, origin, Vector3.forward,
                    reach, out _), Is.EqualTo(expected));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(block);
            }
        }
    }
}
