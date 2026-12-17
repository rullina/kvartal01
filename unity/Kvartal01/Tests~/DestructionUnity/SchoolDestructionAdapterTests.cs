using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Kvartal.Contracts;
using Kvartal.School.Destruction.UnityAdapters;
using Kvartal.School.Fracture;
using UnityEngine;
using Xunit;
using ContractsVec3 = Kvartal.Contracts.Vec3;

namespace Kvartal.School.Destruction.Tests
{
    /// <summary>Тесты Unity-адаптера U-23 (стены, стекло, баррикада, бюджет обломков, взрывы, IFractureProvider).</summary>
    public class SchoolDestructionAdapterTests
    {
        sealed class RecordingEffects : IDestructionEffectsSink
        {
            public readonly List<(Vector3 At, float Radius)> Dusts = new List<(Vector3, float)>();
            public readonly List<(Vector3 At, GlassShatter Shatter, Vector3[] FloorTris)> GlassShatters = new List<(Vector3, GlassShatter, Vector3[])>();
            public readonly List<(Vector3 At, int Count)> Splinters = new List<(Vector3, int)>();
            public readonly List<(string Name, float Db, Vector3 At)> Sounds = new List<(string, float, Vector3)>();
            public readonly List<(FractureEvent Ev, Vector3 At)> FractureEvents = new List<(FractureEvent, Vector3)>();

            public void SpawnDust(Vector3 unityPosition, float radius) => Dusts.Add((unityPosition, radius));
            public void SpawnGlassShatter(Vector3 unityPosition, GlassShatter shatter, Vector3[] unityFloorTriangles) =>
                GlassShatters.Add((unityPosition, shatter, unityFloorTriangles));
            public void SpawnSplinters(Vector3 unityPosition, int count) => Splinters.Add((unityPosition, count));
            public void PlaySound(string soundName, float db, Vector3 unityPosition) => Sounds.Add((soundName, db, unityPosition));
            public void EmitFractureEvent(FractureEvent ev, Vector3 unityPosition) => FractureEvents.Add((ev, unityPosition));
        }

        static FractureCatalog LoadCatalogFromRepo()
        {
            string dir = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..",
                "Kvartal01", "Assets", "Kvartal", "School", "Fracture", "Data"));
            if (!Directory.Exists(dir))
            {
                // Резервный поиск вверх до Assets/Kvartal/School/Fracture/Data
                string cur = AppContext.BaseDirectory;
                for (int i = 0; i < 8 && !Directory.Exists(dir); i++)
                {
                    string candidate = Path.Combine(cur, "unity", "Kvartal01", "Assets", "Kvartal", "School", "Fracture", "Data");
                    if (Directory.Exists(candidate)) { dir = candidate; break; }
                    cur = Directory.GetParent(cur)?.FullName ?? cur;
                }
            }
            var opts = new JsonSerializerOptions { IncludeFields = true };
            var mats = JsonSerializer.Deserialize<MaterialsFile>(File.ReadAllText(Path.Combine(dir, "materials.json")), opts);
            var glass = JsonSerializer.Deserialize<GlassFile>(File.ReadAllText(Path.Combine(dir, "glass.json")), opts);
            var furn = JsonSerializer.Deserialize<FurnitureFile>(File.ReadAllText(Path.Combine(dir, "furniture.json")), opts);
            return new FractureCatalog(mats, glass, furn);
        }

        [Fact]
        public void WallBehaviour_builds_colliders_takes_bullets_with_DataFractureProvider_and_spawns_debris()
        {
            FractureCatalog catalog = LoadCatalogFromRepo();
            var provider = new DataFractureProvider(catalog, DataFractureProvider.ParityProfile);
            var fx = new RecordingEffects();
            var debris = new UnityDebrisManager { Effects = fx };

            // Внутренняя перегородка 2x2 м: пуля gunship (0.34 * 2 = 0.68), за 2 выстрела ячейка выбивается.
            var wall = SchoolWall.Make(new Vec2(0f, 0f), new Vec2(2f, 0f), 0f, 2f, 0.2f, null, null, debris, new SeededRandom(7));
            var behaviour = new UnitySchoolWallBehaviour();
            behaviour.Bind(wall, provider, fx, debris);

            Assert.Equal("concrete", behaviour.SurfaceMeta);
            Assert.Equal(DestructionAxes.PartitionWallMaterialId, behaviour.MaterialId);
            Assert.Equal(DestructionAxes.WorldLayer, behaviour.gameObject.layer);
            Assert.Single(behaviour.ActiveColliders);
            int initialAlive = behaviour.AliveInstances.Count;
            Assert.Equal(wall.AliveCount(), initialAlive);

            Vec3 targetCell = wall.CellWorld(1, 1);
            var hit = new BulletHitInfo
            {
                Position = new ContractsVec3(targetCell.X, targetCell.Y, targetCell.Z),
                Velocity = new ContractsVec3(0, 0, -500),
                Source = "gunship",
            };

            Assert.True(behaviour.BulletHit(hit));
            Assert.NotNull(behaviour.LastFractureResult);
            Assert.False(behaviour.LastFractureResult.Destroyed);
            Assert.True(behaviour.LastFractureResult.StageChanged); // переход на стадию скола
            Assert.Equal(initialAlive, wall.AliveCount());

            Assert.True(behaviour.BulletHit(hit));
            Assert.True(behaviour.LastFractureResult.Destroyed);
            Assert.True(wall.AliveCount() < initialAlive);
            Assert.True(debris.ActiveBodyCount >= 1);
            Assert.NotEmpty(fx.Dusts);
            Assert.True(behaviour.RebuildCount >= 2);
        }

        [Fact]
        public void GlassPaneBehaviour_parity_shatters_on_first_hit_and_converts_floor_shards_to_unity_axes()
        {
            FractureCatalog catalog = LoadCatalogFromRepo();
            var provider = new DataFractureProvider(catalog, DataFractureProvider.ParityProfile);
            var fx = new RecordingEffects();

            var pane = new GlassPane
            {
                Position = new Vec3(4f, 2f, -3f),
                Inward = new Vec3(0f, 0f, -1f),
                FloorY = 0f,
            };
            var glass = new UnityGlassPaneBehaviour
            {
                paneVisual = new GameObject("GlassMesh"),
                paneCollider = new BoxCollider(),
            };
            glass.Bind(pane, provider, fx);

            Assert.Equal("glass", glass.SurfaceMeta);
            Assert.Equal(3f, glass.transform.position.z); // Godot -3 -> Unity +3
            Assert.True(glass.paneVisual.activeSelf);
            Assert.True(glass.paneCollider.enabled);

            var hit = new BulletHitInfo
            {
                Position = new ContractsVec3(4, 2, -3),
                Velocity = new ContractsVec3(0, 0, -400),
                Damage = 0.25,
                Source = "rifle",
            };
            Assert.True(glass.BulletHit(hit));
            Assert.True(glass.Broken);
            Assert.False(glass.paneVisual.activeSelf);
            Assert.False(glass.paneCollider.enabled);
            Assert.Single(fx.GlassShatters);
            Assert.Equal(34 * 3, fx.GlassShatters[0].FloorTris.Length);
            Assert.Equal("glass", Assert.Single(fx.Sounds).Name);
        }

        [Fact]
        public void GlassPaneBehaviour_staged_profile_shatters_on_first_rifle_hit_via_IFractureProvider()
        {
            FractureCatalog catalog = LoadCatalogFromRepo();
            var staged = new DataFractureProvider(catalog, DataFractureProvider.StagedProfile);
            var fx = new RecordingEffects();

            var pane = new GlassPane { Position = new Vec3(1f, 2f, 0f), Inward = new Vec3(0f, 0f, -1f) };
            var glass = new UnityGlassPaneBehaviour
            {
                paneVisual = new GameObject("GlassMesh"),
                paneCollider = new BoxCollider(),
            };
            var stages = new List<string>();
            glass.StageChanged += s => stages.Add(s);
            glass.Bind(pane, staged, fx);

            var rifleHit = new BulletHitInfo
            {
                Position = new ContractsVec3(1, 2, 0),
                Velocity = new ContractsVec3(0, 0, -400),
                Damage = 0.25,
                Source = "rifle",
            };

            // Решение Boo (PR #91): стекло в профиле staged ломается с одного выстрела
            glass.BulletHit(rifleHit);
            Assert.True(glass.Broken);
            Assert.False(glass.paneVisual.activeSelf);
            Assert.Equal("shattered", Assert.Single(stages));
            Assert.Single(fx.GlassShatters);
        }

        [Fact]
        public void GlassPaneBehaviour_without_provider_updates_shatter_state_and_plays_sound_once()
        {
            var fx = new RecordingEffects();
            var glass = new UnityGlassPaneBehaviour { paneCollider = new BoxCollider() };
            glass.Bind(new GlassPane(), effects: fx);
            var stages = new List<string>();
            glass.StageChanged += stages.Add;
            var hit = new BulletHitInfo { Velocity = new ContractsVec3(0, 0, -400), Damage = 0.25 };

            Assert.True(glass.BulletHit(hit));
            Assert.True(glass.BulletHit(hit));

            Assert.True(glass.Broken);
            Assert.Equal(0.0, glass.Hp);
            Assert.Equal("shattered", glass.CurrentStageId);
            Assert.Equal("shattered", Assert.Single(stages));
            Assert.False(glass.paneCollider.enabled);
            Assert.Single(fx.GlassShatters);
            Assert.Equal("glass", Assert.Single(fx.Sounds).Name);
        }

        [Fact]
        public void BarricadeDeskBehaviour_applies_impulse_and_breaks_into_6_boards_via_debris_manager()
        {
            FractureCatalog catalog = LoadCatalogFromRepo();
            var provider = new DataFractureProvider(catalog, DataFractureProvider.ParityProfile);
            var fx = new RecordingEffects();
            var debris = new UnityDebrisManager { Effects = fx };

            var deskModel = new BarricadeDesk(new Vec3(2f, 0f, -5f), new SeededRandom(11));
            var deskGo = new GameObject("BarricadeDesk");
            var rb = deskGo.AddComponent<Rigidbody>();
            var col = deskGo.AddComponent<BoxCollider>();
            var desk = new UnityBarricadeDeskBehaviour
            {
                body = rb,
                deskCollider = col,
                visualRoot = new GameObject("DeskVisual"),
            };
            desk.Bind(deskModel, debris, fx, provider);

            Assert.True(desk.IsCover);
            Assert.Equal(BarricadeDesk.Mass, rb.mass);

            var hit = new BulletHitInfo
            {
                Position = new ContractsVec3(2f, 0.7f, -5f),
                Velocity = new ContractsVec3(0, 0, -300),
                Damage = 30.0,
                Source = "rifle",
            };

            // 10 попаданий по 30 hp = 300 < 330: ещё держится, импульсы прикладываются
            for (int i = 0; i < 10; i++)
            {
                Assert.True(desk.BulletHit(hit));
                Assert.True(desk.IsCover);
            }
            Assert.Equal(10, rb.ForceCalls);
            Assert.Equal(0, debris.ActiveBodyCount);

            // 11-е попадание ломает баррикаду -> 6 досок, укрытие снято
            Assert.True(desk.BulletHit(hit));
            Assert.True(desk.Broken);
            Assert.False(desk.IsCover);
            Assert.False(desk.visualRoot.activeSelf);
            Assert.False(desk.deskCollider.enabled);
            Assert.Equal(BarricadeDesk.BoardCount, debris.ActiveBodyCount);
            Assert.Equal(40, fx.Splinters[fx.Splinters.Count - 1].Count);
        }

        [Fact]
        public void DebrisManager_enforces_260_budget_evicts_oldest_and_freezes_slow_bodies_after_9s()
        {
            var debris = new UnityDebrisManager();

            // 1-е тело медленное (заморозится), 2-е быстрое (не заморозится)
            debris.SpawnDebris(new DebrisSpec
            {
                Position = Vec3.Zero,
                Size = new Vec3(0.3f, 0.3f, 0.2f),
                Mass = 5f,
                LinearVelocity = new Vec3(0.05f, 0f, 0f),
            });
            debris.SpawnDebris(new DebrisSpec
            {
                Position = Vec3.One,
                Size = new Vec3(0.3f, 0.3f, 0.2f),
                Mass = 5f,
                LinearVelocity = new Vec3(5f, 0f, 0f),
            });

            debris.StepBudget(DebrisBudget.FreezeAfter + 0.1f);
            Assert.Equal(1, debris.FrozenCount);

            // Превышаем лимит 260 тел -> старые вытесняются
            for (int i = 0; i < DebrisBudget.Max + 3; i++)
            {
                debris.SpawnDebris(new DebrisSpec
                {
                    Position = new Vec3(i, 0f, 0f),
                    Size = new Vec3(0.2f, 0.2f, 0.2f),
                    Mass = 2f,
                });
            }
            Assert.Equal(DebrisBudget.Max, debris.ActiveBodyCount);
            Assert.Equal(5, debris.EvictedCount);
        }

        [Fact]
        public void Coordinator_ApplyBlast_destroys_wall_shatters_window_kicks_prop_and_breaks_world_target()
        {
            var fx = new RecordingEffects();
            var debris = new UnityDebrisManager { Effects = fx };

            var wallModel = SchoolWall.Make(new Vec2(0f, 0f), new Vec2(3f, 0f), 0f, 3f, 0.2f, null, null, debris, new SeededRandom(5));
            var wall = new UnitySchoolWallBehaviour();
            wall.Bind(wallModel, null, fx, debris);

            var pane = new GlassPane { Position = new Vec3(1.5f, 1.5f, -1f), Inward = new Vec3(0f, 0f, -1f) };
            var window = new UnityGlassPaneBehaviour { paneVisual = new GameObject(), paneCollider = new BoxCollider() };
            window.Bind(pane, null, fx);

            var propGo = new GameObject("SchoolDesk");
            propGo.transform.position = new Vector3(1.5f, 0.5f, 1.5f); // Godot z=-1.5
            var propRb = propGo.AddComponent<Rigidbody>();
            propRb.mass = 14f;
            propRb.isKinematic = true;

            var wb = new WorldBreaker(new SeededRandom(3));
            wb.AddTarget("Bench", new OrientedBox(new Vec3(1.5f, 0.5f, -0.5f), Basis3.Identity, new Vec3(1.1f, 0.5f, 0.3f)));

            var coord = new UnitySchoolDestructionCoordinator
            {
                DebrisManager = debris,
                Effects = fx,
                WorldBreaker = wb,
                Random = new SeededRandom(9),
            };
            coord.RegisterWall(wall);
            coord.RegisterWindow(window);
            coord.RegisterProp(new UnitySchoolPropBinding(new PropRef(), propRb));

            int worldBroken = 0;
            coord.WorldTargetBroken += _ => worldBroken++;

            BlastResult res = coord.ApplyBlast(new Vector3(1.5f, 1.5f, 0f), power: 1.2f);

            Assert.True(res.Removed > 0);
            Assert.True(window.Broken);
            Assert.False(propRb.isKinematic);
            Assert.Equal(1, propRb.ForceCalls);
            Assert.Equal(1, propRb.TorqueCalls);
            Assert.Equal(1, worldBroken);
            Assert.NotEmpty(fx.Dusts);
        }

        [Fact]
        public void DebrisManager_expires_barricade_boards_after_20s_and_spawns_4_concrete_block_pieces()
        {
            var debris = new UnityDebrisManager();
            debris.SpawnBoard(new BoardSpec { Position = Vec3.Zero, LinearVelocity = Vec3.Zero });
            Assert.Equal(1, debris.ActiveBodyCount);

            debris.StepBudget(BoardSpec.Lifetime - 1f);
            Assert.Equal(1, debris.ActiveBodyCount);
            Assert.Equal(0, debris.ExpiredCount);

            debris.StepBudget(1.5f);
            Assert.Equal(0, debris.ActiveBodyCount);
            Assert.Equal(1, debris.ExpiredCount);

            // Взрыв по бетонному блоку должен породить 4 осколка через SpawnBlockPieces
            var wb = new WorldBreaker(new SeededRandom(12));
            wb.AddTarget("Blocks", new OrientedBox(new Vec3(0f, 0.6f, 0f), Basis3.Identity, new Vec3(1.2f, 0.6f, 0.3f)));
            var coord = new UnitySchoolDestructionCoordinator { DebrisManager = debris, WorldBreaker = wb };
            coord.ApplyBlast(new Vector3(0f, 0.6f, 0f), power: 1.5f);
            Assert.Equal(4, debris.ActiveBodyCount);
        }

        [Fact]
        public void WallBehaviour_Scorch_dispatches_Fire_request_to_IFractureProvider()
        {
            FractureCatalog catalog = LoadCatalogFromRepo();
            var provider = new DataFractureProvider(catalog, DataFractureProvider.ParityProfile);
            var fx = new RecordingEffects();
            var debris = new UnityDebrisManager { Effects = fx };

            var wall = SchoolWall.Make(new Vec2(0f, 0f), new Vec2(2f, 0f), 0f, 2f, 0.2f, null, null, debris, new SeededRandom(21));
            var behaviour = new UnitySchoolWallBehaviour();
            behaviour.Bind(wall, provider, fx, debris);

            Vec3 target = wall.CellWorld(1, 1);
            bool broken = behaviour.Scorch(DestructionAxes.ToUnity(target), loss: 1.0f);
            Assert.True(broken);
            Assert.NotNull(behaviour.LastFractureResult);
            Assert.True(behaviour.LastFractureResult.Handled);
        }
    }
}
