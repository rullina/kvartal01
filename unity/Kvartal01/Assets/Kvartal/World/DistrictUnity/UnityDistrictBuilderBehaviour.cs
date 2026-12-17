using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.World.District.UnityAdapters
{
    /// <summary>Метки генератора случайных чисел на входе в этапы <see cref="DistrictBuilder"/> (из <c>district_data.json</c>).</summary>
    public sealed class DistrictRngMarks
    {
        public uint Start;
        public uint Fences;
        public uint Stadium;
        public uint Cars;
        public uint FireEscape;
        public uint RoofProps;
    }

    /// <summary>Сводный отчёт о сборке района в Unity.</summary>
    public sealed class DistrictBuildSummary
    {
        public int StagesBuilt;
        public int TotalInstances;
        public int BatchCount;
        public int GroundPlanes;
        public int Solids;
        public int Covers;
        public int CoverMoves;
        public int CoverModels;
        public int Signs;
        public int Lamps;
        public int Lights;
        public int Bulbs;
        public int HouseBlocksCount;
    }

    /// <summary>
    /// Компонент Unity для сборки портированных этапов района U-20 (<see cref="DistrictBuilder"/>)
    /// и подключения данных домов (<see cref="DistrictBlocksData.All"/>) через <see cref="UnityDistrictSink"/>.
    /// </summary>
    public sealed class UnityDistrictBuilderBehaviour : MonoBehaviour
    {
        public bool assetsOk = true;

        public UnityDistrictSink Sink { get; private set; }
        public DistrictBuildSummary LastSummary { get; private set; }
        public IReadOnlyList<HouseBlock> HouseBlocks => DistrictBlocksData.All;

        public event Action<DistrictBuildSummary> Built;

        /// <summary>Собирает все 6 портированных этапов района с заданными метками RNG и планами домов.</summary>
        public DistrictBuildSummary BuildAll(DistrictRngMarks marks, IReadOnlyList<PlanRect> treeAvoidPlans, UnityDistrictSink sink = null)
        {
            if (marks == null) throw new ArgumentNullException(nameof(marks));
            Sink = sink ?? new UnityDistrictSink(transform);

            int stages = 0;
            BuildStage("ground", marks.Start, () => new DistrictBuilder(new DistrictRng(marks.Start), Sink, assetsOk).GroundAndRoads());
            stages++;
            BuildStage("stadium", marks.Fences, () => new DistrictBuilder(new DistrictRng(marks.Fences), Sink, assetsOk).Stadium());
            stages++;
            BuildStage("yard", marks.Stadium, () => new DistrictBuilder(new DistrictRng(marks.Stadium), Sink, assetsOk).Yard());
            stages++;
            BuildStage("trees", marks.Cars, () => new DistrictBuilder(new DistrictRng(marks.Cars), Sink, assetsOk).Trees(treeAvoidPlans ?? Array.Empty<PlanRect>()));
            stages++;
            BuildStage("cover_props", marks.FireEscape, () => new DistrictBuilder(new DistrictRng(marks.FireEscape), Sink, assetsOk).CoverProps());
            stages++;
            BuildStage("lamps", marks.RoofProps, () => new DistrictBuilder(new DistrictRng(marks.RoofProps), Sink, assetsOk).Lamps());
            stages++;

            var summary = new DistrictBuildSummary
            {
                StagesBuilt = stages,
                TotalInstances = Sink.InstanceCount,
                BatchCount = Sink.Batches.Count,
                GroundPlanes = Sink.GroundPlaneCount,
                Solids = Sink.SolidCount,
                Covers = Sink.CoverCount,
                CoverMoves = Sink.CoverMovedCount,
                CoverModels = Sink.CoverModels.Count,
                Signs = Sink.Signs.Count,
                Lamps = Sink.LampCount,
                Lights = Sink.LightCount,
                Bulbs = Sink.BulbCount,
                HouseBlocksCount = DistrictBlocksData.All.Length,
            };
            LastSummary = summary;
            Built?.Invoke(summary);
            return summary;
        }

        void BuildStage(string name, uint seed, Action run)
        {
            Sink.BeginStage(name);
            run();
        }
    }
}
