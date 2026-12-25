using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.School.Destruction;
using Xunit;

namespace Kvartal.School.Destruction.Tests
{
    public sealed class ContractParityTests
    {
        sealed class FixedRandom : IRandom
        {
            readonly float _v;
            public FixedRandom(float v = 0.5f) { _v = v; }
            public float Next() => _v;
        }

        [Fact]
        public void DuplicateVec3IsRemovedFromDestructionAssembly()
        {
            var asmTypes = typeof(SchoolWall).Assembly.GetTypes();
            Assert.DoesNotContain(asmTypes, t => t.Namespace == "Kvartal.School.Destruction" && t.Name == "Vec3");
            Assert.Equal(typeof(Vec3), typeof(SchoolWall).GetProperty("Origin").PropertyType);
            Assert.Equal(typeof(Vec3), typeof(BarricadeDesk).GetField("Position").FieldType);
            Assert.Equal(typeof(Vec3), typeof(GlassPane).GetField("Position").FieldType);
        }

        [Fact]
        public void SchoolWallImplementsISurfaceAndIBulletTarget()
        {
            var extWall = SchoolWall.Make(new Vec2(0, 0), new Vec2(4, 0), 0f, 3f, 0.2f, null, extDir: new Vec3(0, 0, 1));
            var intWall = SchoolWall.Make(new Vec2(0, 0), new Vec2(4, 0), 0f, 3f, 0.2f, null, extDir: null);

            Assert.Equal(SurfaceKinds.Brick, SurfaceKinds.ForImpact(extWall));
            Assert.Equal(SurfaceKinds.Wall, SurfaceKinds.ForImpact(intWall));
            Assert.False(((ISurface)extWall).IsVehicle);

            IBulletTarget target = extWall;
            var hit = new BulletHitInfo
            {
                Position = extWall.ToGlobal(new Vec3(1.25f, 1.25f, 0f)),
                Velocity = new Vec3(0f, 0f, -1f),
                Source = "rifle",
            };
            // Return false to keep the default wall hole, sparks and surface sound.
            Assert.False(target.BulletHit(hit));
        }

        [Fact]
        public void BarricadeDeskImplementsICoverISurfaceAndIBulletTarget()
        {
            var desk = new BarricadeDesk(new Vec3(2f, 0f, 3f), new FixedRandom(0.5f));
            ICover cover = desk;
            ISurface surface = desk;
            IBulletTarget target = desk;

            Assert.Equal(desk.Position, cover.Position);
            Assert.Equal(BarricadeDesk.CoverRadius, cover.Radius);
            Assert.True(cover.IsValid);
            Assert.Equal(SurfaceKinds.Wood, SurfaceKinds.ForImpact(surface));
            Assert.False(surface.IsVehicle);

            var hit = new BulletHitInfo
            {
                Position = new Vec3(2f, 0.7f, 3f),
                Velocity = new Vec3(0f, 0f, -10f),
                Damage = 350.0,
            };
            Assert.True(target.BulletHit(hit));
            Assert.True(desk.Broken);
            Assert.False(cover.IsValid);
        }

        [Fact]
        public void GlassPaneImplementsISurfaceAndIBulletTarget()
        {
            var glass = new GlassPane
            {
                Position = new Vec3(1f, 2f, 0f),
                Inward = new Vec3(0f, 0f, 1f),
                FloorY = 0f,
            };
            ISurface surface = glass;
            IBulletTarget target = glass;

            Assert.Equal(SurfaceKinds.Glass, SurfaceKinds.ForImpact(surface));
            Assert.False(surface.IsVehicle);
            Assert.False(glass.Broken);

            var hit = new BulletHitInfo
            {
                Position = glass.Position,
                Velocity = new Vec3(0f, 0f, 30f),
            };
            Assert.True(target.BulletHit(hit));
            Assert.True(glass.Broken);
        }

        [Fact]
        public void WorldBreakerUsesContractsSurfaceKindsForBreakSound()
        {
            var wb = new WorldBreaker(new FixedRandom(0.5f));
            var bench = wb.AddTarget("Bench", new OrientedBox(Vec3.Zero, Basis3.Identity, new Vec3(1.12f, 0.52f, 0.31f)));
            var crate = wb.AddTarget("RoofCrate", new OrientedBox(new Vec3(10f, 0f, 0f), Basis3.Identity, new Vec3(0.4f, 0.4f, 0.4f)));

            BreakEvent benchBreak = wb.ApplyBlast(Vec3.Zero, 1.0f).Targets.Find(e => e.Target == bench);
            BreakEvent crateBreak = wb.ApplyBlast(new Vec3(10f, 0f, 0f), 1.0f).Targets.Find(e => e.Target == crate);

            Assert.NotNull(benchBreak);
            Assert.NotNull(crateBreak);
            Assert.Equal(SurfaceKinds.Metal, benchBreak.Sound);
            Assert.Equal(SurfaceKinds.Stone, crateBreak.Sound);
        }
    }
}
