using Kvartal.Contracts;
using Xunit;

namespace Kvartal.World.District.Tests
{
    public sealed class ContractTests
    {
        [Fact]
        public void V3_And_Xf_Convert_To_And_From_Contract_Vec3()
        {
            var orig = new V3(-51.5, 5.9, -56.1);
            Vec3 c = orig.ToContract();
            Assert.Equal(-51.5f, c.X);
            Assert.Equal(5.9f, c.Y);
            Assert.Equal(-56.1f, c.Z);

            V3 back = V3.FromContract(c);
            Assert.Equal(c.X, (float)back.X);
            Assert.Equal(c.Y, (float)back.Y);
            Assert.Equal(c.Z, (float)back.Z);

            Xf xf = Xf.At(orig);
            Assert.Equal(c, xf.OriginContract);
        }

        [Fact]
        public void DistrictCollision_Constants_Match_Contracts_Layers()
        {
            Assert.Equal(CollisionLayers.World, DistrictCollision.WorldLayer);
            Assert.Equal(LayerMasks.WorldOnly, DistrictCollision.WorldMask);
            Assert.Equal(0.9f, DistrictCollision.DefaultCoverRadius);
        }

        [Fact]
        public void CoverProps_Covers_Implement_ICover_And_Solids_Implement_ISurface()
        {
            var sink = new RecordingSink();
            var builder = new DistrictBuilder(new DistrictRng(1), sink, assetsOk: false);
            builder.CoverProps();

            Assert.NotEmpty(sink.Covers);
            foreach (RecordingSink.CoverItem cover in sink.Covers)
            {
                ICover c = cover;
                Assert.True(c.IsValid);
                Assert.True(c.Position.IsFinite);
                Assert.Equal(DistrictCollision.DefaultCoverRadius, c.Radius);
                Assert.Equal((float)cover.X, c.Position.X);
                Assert.Equal(0f, c.Position.Y);
                Assert.Equal((float)cover.Z, c.Position.Z);
            }

            var stand = sink.Covers.Find(c => c.Name == "Stand");
            Assert.NotNull(stand);
            Vec3 effStand = sink.EffectiveCoverPosition(stand);
            Assert.Equal(-51.1f, effStand.Z, 3);

            Assert.NotEmpty(sink.Solids);
            foreach (RecordingSink.SolidItem solid in sink.Solids)
            {
                ISurface s = solid;
                Assert.False(s.IsVehicle);
                Assert.Equal(SurfaceKinds.Metal, SurfaceKinds.ForImpact(s));
            }
        }

        [Fact]
        public void SolidItem_SurfaceMapping_Matches_Kinds()
        {
            Assert.Equal(SurfaceKinds.Metal, SurfaceKinds.ForImpact(new RecordingSink.SolidItem { Kind = "post" }));
            Assert.Equal(SurfaceKinds.Metal, SurfaceKinds.ForImpact(new RecordingSink.SolidItem { Kind = "bars" }));
            Assert.Equal(SurfaceKinds.Wood, SurfaceKinds.ForImpact(new RecordingSink.SolidItem { Kind = "tree" }));
            Assert.Equal(SurfaceKinds.Fence, SurfaceKinds.ForImpact(new RecordingSink.SolidItem { Kind = "fence" }));
            Assert.Equal(SurfaceKinds.Concrete, SurfaceKinds.ForImpact(new RecordingSink.SolidItem { Kind = "planter" }));
            Assert.Equal(SurfaceKinds.Stone, SurfaceKinds.ForImpact(new RecordingSink.SolidItem { Kind = "prop" }));
        }
    }
}
