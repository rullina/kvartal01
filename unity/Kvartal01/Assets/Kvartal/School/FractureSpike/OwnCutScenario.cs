// Сценарии пробы на нашей нарезке: ячейки стены SchoolWall, стекло GlassPane и обломки UnityDebrisManager (U-23) с
// поставщиком данных DataFractureProvider. Это базовая линия для сравнения с RayFire (U-23c).
// Без пакета RayFire собирается и запускается: ключ -kvFractureSpike, поставщик own.
using System;
using System.Collections.Generic;
using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using Kvartal.School.Fracture;
using UnityEngine;
using ContractsVec3 = Kvartal.Contracts.Vec3;
using BulletHitInfo = Kvartal.Contracts.BulletHitInfo;

namespace Kvartal.School.Fracture.Spike
{
    /// <summary>Эффекты разрушения для пробы: ничего не рисуют, только считают (звук и частицы в замер не входят).</summary>
    public sealed class SpikeCountingEffects : IDestructionEffectsSink
    {
        public int Dusts, Shatters, Splinters, Sounds, FractureEvents, FloorShards;
        public void SpawnDust(Vector3 unityPosition, float radius) { Dusts++; }
        public void SpawnGlassShatter(Vector3 unityPosition, GlassShatter shatter, Vector3[] unityFloorTriangles)
        {
            Shatters++;
            if (unityFloorTriangles != null) FloorShards += unityFloorTriangles.Length / 3;
        }
        public void SpawnSplinters(Vector3 unityPosition, int count) { Splinters += count; }
        public void PlaySound(string soundName, float db, Vector3 unityPosition) { Sounds++; }
        public void EmitFractureEvent(FractureEvent ev, Vector3 unityPosition) { FractureEvents++; }
    }

    /// <summary>Поставщик сценариев «own». Каталог данных грузит делегат: в игре через JsonUtility, в тестах через System.Text.Json.</summary>
    public sealed class OwnCutScenarioSource : ISpikeScenarioSource
    {
        public static Func<string, FractureCatalog> CatalogLoader;
        public string ProviderId => "own";
        public string Version => "DataFractureProvider + SchoolWall (U-23)";

        public ISpikeScenario Create(string scenarioId)
        {
            switch (scenarioId)
            {
                case SpikeScenarios.WallBlast: return new WallScenario(false);
                case SpikeScenarios.WallShots: return new WallScenario(true);
                case SpikeScenarios.WindowShot: return new WindowScenario();
                default: return null;
            }
        }

        static FractureCatalog LoadCatalog(string dataDir)
        {
            if (CatalogLoader == null) throw new InvalidOperationException("OwnCutScenarioSource.CatalogLoader не задан: нечем читать materials.json, glass.json, furniture.json");
            return CatalogLoader(dataDir);
        }

        static BulletHitInfo Shot(float gx, float gy, float gz, string source, double damage = 0.0)
        {
            return new BulletHitInfo
            {
                Position = new ContractsVec3(gx, gy, gz),
                Velocity = new ContractsVec3(0, 0, -500),   // от камеры в стену (в осях Godot вперёд -Z)
                Source = source,
                Damage = damage,
            };
        }

        sealed class WallScenario : ISpikeScenario
        {
            readonly bool shots;
            UnityDebrisManager debris;
            UnitySchoolWallBehaviour behaviour;
            SchoolWall wall;
            int shotsFired;

            public WallScenario(bool shots) { this.shots = shots; }

            public void Build(Transform root, string dataDir)
            {
                FractureCatalog catalog = LoadCatalog(dataDir);
                var provider = new DataFractureProvider(catalog, DataFractureProvider.StagedProfile);
                var fx = new SpikeCountingEffects();
                var dgo = new GameObject("OwnDebris");
                debris = dgo.AddComponent<UnityDebrisManager>();
                debris.Effects = fx;
                // Стена в осях Godot: от (0,0) до (L,0), Y от 0 до H. Z Unity = -Z Godot, камера стоит на -Z Unity.
                wall = SchoolWall.Make(new Vec2(0f, 0f), new Vec2(SpikeGeometry.WallLength, 0f), 0f, SpikeGeometry.WallHeight,
                    SpikeGeometry.WallThickness, null, new Destruction.Vec3(0f, 0f, 1f), debris, new SeededRandom(7));
                var wgo = new GameObject("OwnWall");
                behaviour = wgo.AddComponent<UnitySchoolWallBehaviour>();
                behaviour.Bind(wall, provider, fx, debris);
            }

            public bool Step(int frame)
            {
                debris.StepBudget(Time.deltaTime);
                if (!shots)
                {
                    if (frame != 0) return false;
                    wall.Blast(new Destruction.Vec3(SpikeGeometry.WallLength * 0.5f, SpikeGeometry.WallHeight * 0.5f, 0.5f),
                        SpikeGeometry.BlastRadius, SpikeGeometry.BlastPower);
                    return true;
                }
                if (frame % SpikeGeometry.ShotEveryFrames != 0 || shotsFired >= SpikeGeometry.ShotCount) return false;
                shotsFired++;
                // Все выстрелы в одну точку (центр ячейки): винтовка 0,12 за выстрел, ячейка выбивается на девятом.
                Destruction.Vec3 cell = wall.CellWorld(5, 3);
                behaviour.BulletHit(Shot(cell.X, cell.Y, cell.Z, SpikeGeometry.ShotSource));
                return true;
            }

            public int CountBodies() { return debris == null ? 0 : debris.ActiveBodyCount; }
            public int CountFragments() { return debris == null ? 0 : debris.ActiveBodyCount; }
            public void Cleanup() { }
        }

        sealed class WindowScenario : ISpikeScenario
        {
            UnityGlassPaneBehaviour glass;
            SpikeCountingEffects fx;

            public void Build(Transform root, string dataDir)
            {
                FractureCatalog catalog = LoadCatalog(dataDir);
                var provider = new DataFractureProvider(catalog, DataFractureProvider.StagedProfile);
                fx = new SpikeCountingEffects();
                var pane = new GlassPane
                {
                    Size = new Vec2(SpikeGeometry.WindowWidth, SpikeGeometry.WindowHeight),
                    Position = new Destruction.Vec3(SpikeGeometry.WindowCenter.x, SpikeGeometry.WindowCenter.y, 0f),
                    Inward = new Destruction.Vec3(0f, 0f, -1f),
                    FloorY = 0f,
                };
                var go = new GameObject("OwnWindow");
                var visual = new GameObject("OwnWindowGlass");
                glass = go.AddComponent<UnityGlassPaneBehaviour>();
                glass.paneVisual = visual;
                glass.paneCollider = go.AddComponent<BoxCollider>();
                glass.Bind(pane, provider, fx);
            }

            public bool Step(int frame)
            {
                if (frame != 0) return false;
                glass.BulletHit(Shot(SpikeGeometry.WindowCenter.x, SpikeGeometry.WindowCenter.y, 0f, SpikeGeometry.ShotSource, 0.25));
                return true;
            }

            // Стекло у нас не тела, а частицы и треугольники осколков на полу: тел нет, число осколков на полу считаем как куски.
            public int CountBodies() { return 0; }
            public int CountFragments() { return fx == null ? 0 : fx.FloorShards; }
            public void Cleanup() { }
        }
    }
}
