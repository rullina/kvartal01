using Kvartal.Contracts;
using Kvartal.School.Destruction.UnityAdapters;
using Xunit;

namespace Kvartal.School.Destruction.Tests
{
    public sealed class WallPoseTests
    {
        [Theory]
        [InlineData(5, 0)]
        [InlineData(-5, 0)]
        [InlineData(0, 5)]
        [InlineData(0, -5)]
        [InlineData(3, 4)]
        [InlineData(-3, -4)]
        public void ColliderAndBulletUseTheSameEndOfTheWall(float dx, float dz)
        {
            var wall = SchoolWall.Make(new Vec2(7, -2), new Vec2(7 + dx, -2 + dz), 0, 2, .2f, null);
            var adapter = new UnitySchoolWallBehaviour();
            adapter.Bind(wall);
            var box = Assert.Single(adapter.ActiveColliders);
            // The stub records LookRotation's forward vector in xyz. With up = +Y,
            // right = (forward.z, 0, -forward.x). Reconstruct the world centre.
            var forward = adapter.transform.rotation;
            var origin = adapter.transform.position;
            Assert.Equal(7 + dx / 2, origin.x + box.center.x * forward.z, 4);
            Assert.Equal(2 - dz / 2, origin.z - box.center.x * forward.x, 4);
            var cell = wall.CellWorld(1, 1);
            float along = (wall.Us[1] + wall.Us[2]) * .5f;
            var hit = new BulletHitInfo
            {
                Position = new Vec3(origin.x + along * forward.z, cell.Y, -origin.z + along * forward.x),
                Source = "rifle"
            };
            Assert.True(adapter.BulletHit(hit));
            Assert.True(wall.Hp[wall.Nu + 1] < 1);
            Assert.Equal(1f, wall.Hp[2 * wall.Nu - 2]);
        }

        [Fact]
        public void GlassKeepsItsUnityAuthoredForward()
        {
            var pane = new UnityGlassPaneBehaviour();
            pane.Bind(new GlassPane { Basis = new Basis3(new Vec3(1, 0, 0), Vec3.Up, new Vec3(0, 0, -1)) });
            Assert.Equal(1f, pane.transform.rotation.z);
        }
    }
}
