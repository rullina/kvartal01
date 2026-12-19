using System.Collections.Generic;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.World.Tests
{
    public class ContractTests
    {
        [Fact]
        public void Conv_UnityLayer_matches_CollisionLayers_ToUnityLayer_for_all_named_layers()
        {
            Assert.Equal(0, Conv.UnityLayer(0));
            foreach (var kv in CollisionLayers.Names)
            {
                int godotLayer = kv.Key;
                int bit = CollisionLayers.Bit(godotLayer);
                Assert.Equal(CollisionLayers.ToUnityLayer(godotLayer), Conv.UnityLayer(bit));
            }
            // Маска с несколькими битами берёт младший установленный бит
            Assert.Equal(CollisionLayers.ToUnityLayer(CollisionLayers.World), Conv.UnityLayer(LayerMasks.WorldAndVehicle));
            Assert.Equal(CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle), Conv.UnityLayer(CollisionLayers.Bit(CollisionLayers.Vehicle) | CollisionLayers.Bit(CollisionLayers.Debris)));
            // Слой выше MaxGodotLayer зажимается в 31
            Assert.Equal(31, Conv.UnityLayer(1 << 24));
        }

        [Fact]
        public void Conv_UnityLayerMask_matches_CollisionLayers_ToUnityMask()
        {
            Assert.Equal(CollisionLayers.ToUnityMask(LayerMasks.WorldOnly), Conv.UnityLayerMask(LayerMasks.WorldOnly));
            Assert.Equal(CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle), Conv.UnityLayerMask(LayerMasks.WorldAndVehicle));
            Assert.Equal(CollisionLayers.ToUnityMask(LayerMasks.Bullet), Conv.UnityLayerMask(LayerMasks.Bullet));
            Assert.Equal(CollisionLayers.ToUnityMask(LayerMasks.SchoolDebris), Conv.UnityLayerMask(LayerMasks.SchoolDebris));
        }

        [Fact]
        public void Pose_and_Trs_expose_consistent_Kvartal_Contracts_Vec3()
        {
            var pose = new Pose { Ox = 3.5, Oy = 1.25, Oz = -4.0, Xx = 1, Yy = 1, Zz = 1 };
            Assert.Equal(new Vec3(3.5f, 1.25f, -4.0f), pose.OriginContract);
            Assert.Equal(pose.OriginContract, Conv.ToCorePosition(pose));
            Assert.Equal(new Vec3(3.5f, 1.25f, 4.0f), Conv.ToUnityPosition(pose));

            var trs = Conv.ToUnityTrs(pose);
            Assert.Equal(new Vec3(3.5f, 1.25f, 4.0f), trs.PositionContract);
            Assert.Equal(new Vec3(1f, 1f, 1f), trs.ScaleContract);
        }

        [Fact]
        public void BodyRec_implements_ISurface_and_layer_mapping()
        {
            var wood = new BodyRec
            {
                Layer = CollisionLayers.Bit(CollisionLayers.World),
                Mask = LayerMasks.WorldAndVehicle,
                Meta = new Dictionary<string, object> { { "surface", SurfaceKinds.Wood } },
                Groups = new[] { "cover" },
            };
            ISurface woodSurf = wood;
            Assert.Equal(SurfaceKinds.Wood, woodSurf.SurfaceMeta);
            Assert.False(woodSurf.IsVehicle);
            Assert.Equal(SurfaceKinds.Wood, SurfaceKinds.ForImpact(wood));
            Assert.Equal(CollisionLayers.ToUnityLayer(CollisionLayers.World), wood.UnityLayer);
            Assert.Equal(CollisionLayers.ToUnityMask(LayerMasks.WorldAndVehicle), wood.UnityMask);

            var car = new BodyRec
            {
                Layer = CollisionLayers.Bit(CollisionLayers.Vehicle),
                Mask = LayerMasks.WorldAndVehicle,
                Groups = new[] { "vehicle" },
            };
            ISurface carSurf = car;
            Assert.Null(carSurf.SurfaceMeta);
            Assert.True(carSurf.IsVehicle);
            Assert.Equal(SurfaceKinds.Metal, SurfaceKinds.ForImpact(car));
            Assert.Equal(CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle), car.UnityLayer);
        }

        [Fact]
        public void MarkerRec_implements_IPositionSource()
        {
            var marker = new MarkerRec
            {
                Name = "PoliceStop",
                Pose = new Pose { Ox = -10.0, Oy = 0.5, Oz = 22.0, Xx = 1, Yy = 1, Zz = 1 },
            };
            IPositionSource src = marker;
            Assert.True(src.IsValid);
            Assert.Equal(new Vec3(-10f, 0.5f, 22f), src.Position);
        }

        [Fact]
        public void Conv_ParseSurfaceMeta_handles_json_quotes_and_nulls()
        {
            Assert.Null(Conv.ParseSurfaceMeta(null));
            Assert.Null(Conv.ParseSurfaceMeta(""));
            Assert.Null(Conv.ParseSurfaceMeta("null"));
            Assert.Null(Conv.ParseSurfaceMeta("\"\""));
            Assert.Equal(SurfaceKinds.Wood, Conv.ParseSurfaceMeta("\"wood\""));
            Assert.Equal(SurfaceKinds.Stone, Conv.ParseSurfaceMeta(" \"stone\" "));
            Assert.Equal(SurfaceKinds.Metal, Conv.ParseSurfaceMeta("metal"));
        }
    }
}
