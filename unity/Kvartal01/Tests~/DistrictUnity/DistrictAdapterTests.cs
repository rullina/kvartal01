using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kvartal.World.District.UnityAdapters;
using UnityEngine;
using Xunit;

namespace Kvartal.World.District.Tests
{
    /// <summary>Тесты Unity-адаптера U-20 (данные и геометрия района) против минимальных заглушек UnityEngine.</summary>
    public class DistrictAdapterTests
    {
        static string FindDataDir()
        {
            string cur = AppContext.BaseDirectory;
            for (int i = 0; i < 8; i++)
            {
                string candidate = Path.Combine(cur, "unity", "Kvartal01", "Assets", "Kvartal", "World", "District", "Data");
                if (Directory.Exists(candidate)) return candidate;
                string alt = Path.Combine(cur, "Assets", "Kvartal", "World", "District", "Data");
                if (Directory.Exists(alt)) return alt;
                cur = Directory.GetParent(cur)?.FullName ?? cur;
            }
            throw new DirectoryNotFoundException("District Data directory not found");
        }

        static (DistrictRngMarks Marks, List<PlanRect> Plans, JsonElement Geometry) LoadRepoFixtures()
        {
            string dir = FindDataDir();
            using var goldenDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "district_data.json")));
            using var geomDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "district_geometry.json")));

            JsonElement m = goldenDoc.RootElement.GetProperty("rng_marks");
            var marks = new DistrictRngMarks
            {
                Start = m.GetProperty("start").GetUInt32(),
                Fences = m.GetProperty("fences").GetUInt32(),
                Stadium = m.GetProperty("stadium").GetUInt32(),
                Cars = m.GetProperty("cars").GetUInt32(),
                FireEscape = m.GetProperty("fire_escape").GetUInt32(),
                RoofProps = m.GetProperty("roof_props").GetUInt32(),
            };

            var plans = geomDoc.RootElement.GetProperty("plans").EnumerateArray()
                .Select(p => new PlanRect(p[0].GetDouble(), p[1].GetDouble(), p[2].GetDouble(), p[3].GetDouble(), p[4].GetDouble()))
                .ToList();

            return (marks, plans, geomDoc.RootElement.Clone());
        }

        [Fact]
        public void DistrictAxes_converts_position_scale_and_layer_to_unity()
        {
            var xf = new Xf(Basis3.Identity.ScaleColumns(2.0, 3.0, 4.0), new V3(10.0, 5.0, -7.0));
            DistrictAxes.DecomposeXf(xf, out Vector3 pos, out _, out Vector3 scale);

            Assert.Equal(10f, pos.x);
            Assert.Equal(5f, pos.y);
            Assert.Equal(7f, pos.z); // Godot -7 -> Unity +7
            Assert.Equal(2f, scale.x);
            Assert.Equal(3f, scale.y);
            Assert.Equal(4f, scale.z);
            Assert.Equal(8, DistrictAxes.WorldLayer);
        }

        [Fact]
        public void BuilderBehaviour_builds_all_6_stages_matching_golden_counts()
        {
            var (marks, plans, geom) = LoadRepoFixtures();
            var builder = new UnityDistrictBuilderBehaviour { assetsOk = geom.GetProperty("assets_ok").GetBoolean() };

            DistrictBuildSummary summary = builder.BuildAll(marks, plans);

            var ported = new HashSet<string> { "ground", "stadium", "yard", "trees", "cover_props", "lamps" };
            int expectedInstances = geom.GetProperty("stages").EnumerateArray()
                .Where(s => ported.Contains(s.GetProperty("name").GetString()))
                .Sum(s => s.GetProperty("instances").GetInt32());

            Assert.Equal(6, summary.StagesBuilt);
            Assert.Equal(expectedInstances, summary.TotalInstances);
            Assert.True(summary.BatchCount > 0);
            Assert.Equal(DistrictBlocksData.All.Length, summary.HouseBlocksCount);
            Assert.True(summary.GroundPlanes > 0);
            Assert.True(summary.Solids > 0);
            Assert.True(summary.Covers > 0);
            Assert.True(summary.Lamps > 0);
            Assert.True(summary.Lights > 0);
        }

        [Fact]
        public void DistrictSink_applies_CoverMovedZ_with_Z_flip_and_routes_CoverModel()
        {
            var sink = new UnityDistrictSink();
            sink.Cover("Bench_1", 12.0, 5.0, 2.2, 1.0, 0.6, 0.0);
            Assert.Equal(-5f, sink.Covers["Bench_1"].transform.position.z);

            sink.CoverMovedZ("Bench_1", -9.5);
            Assert.Equal(9.5f, sink.Covers["Bench_1"].transform.position.z);
            Assert.Equal(1, sink.CoverMovedCount);

            PlacedCoverModel? callbackModel = null;
            sink.OnCoverModelRequested = (go, m) => callbackModel = m;
            sink.CoverModel("Bench_1", ModelKind.Bench, new V3(0.1, 0.0, -0.2), 0.5);

            Assert.Single(sink.CoverModels);
            Assert.True(callbackModel.HasValue);
            Assert.Equal(ModelKind.Bench, callbackModel.Value.Model);
            Assert.Equal(0.2f, callbackModel.Value.UnityLocalPos.z);
        }

        [Fact]
        public void DistrictSink_creates_Spot_and_Point_lights_bulbs_and_collider_for_LampSpec()
        {
            var sink = new UnityDistrictSink();
            var lamp = new LampSpec
            {
                Name = "StadiumMast_1",
                Kind = "flood",
                Local = new Xf(Basis3.Identity, new V3(4.0, 0.0, -10.0)),
                Flood = true,
                ColliderSize = new V3(0.4, 8.0, 0.4),
            };
            lamp.Lights.Add(new LampLight
            {
                Spot = true,
                Local = new Xf(Basis3.Identity, new V3(0.0, 7.5, 0.0)),
                Energy = 4.5,
                Range = 35.0,
                Angle = 32.0,
                Color = Rgba.Hex("#fff2d6"),
                Shadow = true,
            });
            lamp.Bulbs.Add(new LampBulb
            {
                Size = new V3(0.3, 0.2, 0.1),
                Local = new Xf(Basis3.Identity, new V3(0.0, 7.6, 0.0)),
                Color = Rgba.Hex("#fff8e0"),
                Energy = 6.0,
            });

            sink.Lamp(lamp);

            Assert.Equal(1, sink.LampCount);
            Assert.Equal(1, sink.LightCount);
            Assert.Equal(1, sink.BulbCount);
            GameObject go = sink.Lamps[0];
            Assert.Equal(10f, go.transform.position.z);
            var col = go.GetComponent<BoxCollider>();
            Assert.NotNull(col);
            Assert.Equal(4f, col.center.y);
            Assert.Equal(8f, col.size.y);
        }

        [Fact]
        public void DistrictSink_groups_instances_by_mesh_material_and_shadow_preserving_custom_data()
        {
            var sink = new UnityDistrictSink();
            var xf = new Xf(Basis3.Identity, new V3(1, 2, 3));
            var c1 = new Rgba(0.2f, 0.4f, 0.6f, 1f);
            var custom = new Rgba(0.1f, 0.2f, 0.3f, 0.4f);

            sink.Instance(MeshKind.Box, MatKind.City, xf, c1, true, custom);
            sink.Instance(MeshKind.Box, MatKind.City, xf, c1, true, custom);
            sink.Instance(MeshKind.Box, MatKind.City, xf, c1, false, Rgba.Clear);

            Assert.Equal(3, sink.InstanceCount);
            Assert.Equal(2, sink.Batches.Count);
            var shadowBatch = sink.Batches[new DistrictBatchKey(MeshKind.Box, MatKind.City, true)];
            Assert.Equal(2, shadowBatch.Count);
            Assert.Equal(0.4f, shadowBatch.CustomData[0].w);
        }

        [Fact]
        public void InstanceBatch_splits_into_1023_chunks_and_sink_spawns_default_model_and_sign_nodes()
        {
            var sink = new UnityDistrictSink();
            var xf = new Xf(Basis3.Identity, new V3(0, 0, 0));
            for (int i = 0; i < 2500; i++)
                sink.Instance(MeshKind.Box, MatKind.City, xf, Rgba.Clear, true, Rgba.Clear);

            var batch = sink.Batches[new DistrictBatchKey(MeshKind.Box, MatKind.City, true)];
            var chunks = batch.BuildDrawChunks();
            Assert.Equal(3, chunks.Count);
            Assert.Equal(1023, chunks[0].Count);
            Assert.Equal(1023, chunks[1].Count);
            Assert.Equal(454, chunks[2].Count);

            sink.Cover("Bench_2", 5.0, -3.0, 2.0, 1.0, 0.5, Math.PI * 0.5);
            sink.CoverModel("Bench_2", ModelKind.Container, new V3(0.0, 0.0, -0.5), 0.0);
            sink.Sign("ШКОЛА №1", new V3(1.0, 4.0, -2.0), Rgba.Hex("#ffffff"), 0.01);

            Assert.Single(sink.SpawnedCoverModels);
            Assert.Equal("Model_Container", sink.SpawnedCoverModels[0].name);
            Assert.Equal(sink.Covers["Bench_2"].transform, sink.SpawnedCoverModels[0].transform.parent);
            Assert.Single(sink.SpawnedSigns);
            Assert.Equal(2f, sink.SpawnedSigns[0].transform.position.z);
            Assert.InRange(sink.Covers["Bench_2"].transform.rotation.y, 89.9f, 90.1f);
        }
    }
}
