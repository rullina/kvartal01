using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kvartal.School.Fracture;
using Kvartal.School.Fracture.Spike;
using Xunit;

namespace Kvartal.School.Fracture.Spike.Tests
{
    public class SpikeStatsTests
    {
        [Fact]
        public void Percentile_uses_rank_ceil_p_times_n()
        {
            var v = Enumerable.Range(1, 100).Select(i => (double)i).ToList();
            Assert.Equal(95, SpikeStats.Percentile(v, 0.95));
            Assert.Equal(99, SpikeStats.Percentile(v, 0.99));
            Assert.Equal(100, SpikeStats.Percentile(v, 1.0));
            Assert.Equal(5, SpikeStats.Percentile(new double[] { 5 }, 0.95));
            Assert.Equal(0, SpikeStats.Percentile(new double[0], 0.95));
        }

        [Fact]
        public void Median_even_and_odd()
        {
            Assert.Equal(2, SpikeStats.Median(new double[] { 3, 1, 2 }));
            Assert.Equal(2.5, SpikeStats.Median(new double[] { 4, 1, 2, 3 }));
        }

        [Fact]
        public void Fill_without_counters_marks_them_unavailable()
        {
            var r = new SpikeResult { ok = true };
            SpikeStats.Fill(r, new double[] { 16, 17, 40 }, null, null, new[] { 0, 30, 60 }, 0.0167);
            Assert.Equal(-1, r.physicsMedianMs);
            Assert.Equal(-1, r.gcBytesPerFrame);
            Assert.Equal(60, r.bodiesPeak);
            Assert.Equal(60, r.bodiesAfter);
            Assert.Equal(40, r.frameMaxMs);
            Assert.Equal(2 * 0.0167, r.settleSeconds, 6);
            Assert.Contains("н/д", SpikeStats.TableRow(r));
            Assert.Contains("физика не измерена", SpikeStats.VerdictS1(r));
        }

        [Fact]
        public void Table_row_for_failed_run_says_why()
        {
            var r = new SpikeResult { provider = "rayfire", scenario = "wall_blast", ok = false, note = "нет | пакета" };
            string row = SpikeStats.TableRow(r);
            Assert.StartsWith("| rayfire | wall_blast | не выполнено: нет / пакета", row);
            Assert.Equal("нет данных", SpikeStats.VerdictS1(r));
        }

        [Theory]
        [InlineData(null, true, true, "")]
        [InlineData(null, false, false, "сценарий не создал осколков за окно замера")]
        [InlineData("fixture error", true, false, "ошибка в кадре сценария: fixture error")]
        public void Completion_requires_fragments_and_no_error(string stepError, bool fragments, bool success, string note)
        {
            var result = new SpikeResult();
            result.Complete(stepError, fragments);
            Assert.Equal(success, result.ok);
            Assert.Equal(note, result.note);
        }

        [Fact]
        public void SpikeResult_roundtrips_as_json_with_public_fields()
        {
            var opts = new JsonSerializerOptions { IncludeFields = true };
            var r = new SpikeResult { provider = "own", scenario = "wall_shots", ok = true, frameP95Ms = 12.5, bodiesPeak = 7 };
            var back = JsonSerializer.Deserialize<SpikeResult>(JsonSerializer.Serialize(r, opts), opts);
            Assert.Equal("own", back.provider);
            Assert.Equal(12.5, back.frameP95Ms);
            Assert.Equal(7, back.bodiesPeak);
        }
    }

    public class OwnCutScenarioTests
    {
        static string DataDir()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "unity", "Kvartal01", "Assets", "Kvartal", "School", "Fracture", "Data");
                if (Directory.Exists(p)) return p;
            }
            throw new DirectoryNotFoundException("нет unity/Kvartal01/Assets/Kvartal/School/Fracture/Data выше " + AppContext.BaseDirectory);
        }

        static OwnCutScenarioSource Source()
        {
            var opts = new JsonSerializerOptions { IncludeFields = true };
            OwnCutScenarioSource.CatalogLoader = dir => new FractureCatalog(
                JsonSerializer.Deserialize<MaterialsFile>(File.ReadAllText(Path.Combine(dir, "materials.json")), opts),
                JsonSerializer.Deserialize<GlassFile>(File.ReadAllText(Path.Combine(dir, "glass.json")), opts),
                JsonSerializer.Deserialize<FurnitureFile>(File.ReadAllText(Path.Combine(dir, "furniture.json")), opts));
            return new OwnCutScenarioSource();
        }

        static (List<int> ActFrames, ISpikeScenario Sc) Run(string id, int frames = 300)
        {
            ISpikeScenario sc = Source().Create(id);
            Assert.NotNull(sc);
            sc.Build(new UnityEngine.GameObject("root").transform, DataDir());
            var acts = new List<int>();
            for (int f = 0; f < frames; f++) if (sc.Step(f)) acts.Add(f);
            return (acts, sc);
        }

        [Fact]
        public void Every_scenario_id_is_supported_by_own_provider()
        {
            var src = Source();
            foreach (string id in SpikeScenarios.All) Assert.NotNull(src.Create(id));
            Assert.Null(src.Create("нет_такого"));
        }

        [Fact]
        public void Wall_blast_acts_once_and_leaves_debris()
        {
            var (acts, sc) = Run(SpikeScenarios.WallBlast);
            Assert.Equal(new[] { 0 }, acts.ToArray());
            Assert.True(sc.CountBodies() > 0, "взрыв должен оставить обломки в менеджере обломков");
            Assert.True(sc.CountBodies() <= 260, "бюджет обломков 260 (DEBRIS_MAX)");
        }

        [Fact]
        public void Wall_shots_fire_twelve_times_every_fifth_frame_and_break_a_cell()
        {
            var (acts, sc) = Run(SpikeScenarios.WallShots);
            Assert.Equal(SpikeGeometry.ShotCount, acts.Count);
            Assert.Equal(0, acts[0]);
            Assert.Equal(SpikeGeometry.ShotEveryFrames, acts[1]);
            Assert.True(sc.CountBodies() >= 1, "винтовка 0,12: на девятом выстреле ячейка выбита, обломок должен быть");
        }

        [Fact]
        public void Window_breaks_with_one_shot_and_reports_floor_shards()
        {
            var (acts, sc) = Run(SpikeScenarios.WindowShot);
            Assert.Equal(new[] { 0 }, acts.ToArray());
            Assert.Equal(0, sc.CountBodies());
            Assert.Equal(34, sc.CountFragments());   // осколки на полу из glass.json
        }
    }

    /// <summary>Проверки «без пакета проект собирается»: код RayFire только за define и отдельной сборкой, пакета в Git нет.
    /// Смотрят только исходники проекта (Assets/Kvartal и пакеты unity/Kvartal.*): копия пробы, Library, Build и Reports на ПК владельца в проверку не входят.</summary>
    public class WithoutPackageTests
    {
        static string RepoRoot()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(d.FullName, "unity"))) return d.FullName;
            throw new DirectoryNotFoundException("корень репозитория не найден");
        }

        static readonly string[] SkipDirs = { "Library", "Temp", "Build", "Builds", "Reports", "Logs", "bin", "obj", ".dotnet-obj", "Kvartal01.RayFireSpike", "RayFire" };

        static IEnumerable<string> Files(string pattern)
        {
            string unity = Path.Combine(RepoRoot(), "unity");
            var stack = new Stack<string>();
            stack.Push(unity);
            while (stack.Count > 0)
            {
                string dir = stack.Pop();
                foreach (string f in Directory.EnumerateFiles(dir, pattern)) yield return f;
                foreach (string sub in Directory.EnumerateDirectories(dir))
                    if (Array.IndexOf(SkipDirs, Path.GetFileName(sub)) < 0) stack.Push(sub);
            }
        }

        [Fact]
        public void Only_the_spike_asmdef_references_RayFire_and_it_is_behind_the_define()
        {
            int referencing = 0;
            foreach (string f in Files("*.asmdef"))
            {
                string text = File.ReadAllText(f);
                if (!text.Contains("RayFireAssembly")) continue;
                referencing++;
                Assert.EndsWith("Kvartal.School.Fracture.SpikeRayFire.asmdef", f.Replace('\\', '/'));
                using (JsonDocument doc = JsonDocument.Parse(text))
                {
                    var constraints = doc.RootElement.GetProperty("defineConstraints").EnumerateArray().Select(e => e.GetString()).ToArray();
                    Assert.Contains("KVARTAL_RAYFIRE", constraints);
                }
            }
            Assert.Equal(1, referencing);
        }

        [Fact]
        public void No_csharp_outside_the_spike_folder_uses_RayFire_namespace()
        {
            foreach (string f in Files("*.cs"))
            {
                string rel = f.Replace('\\', '/');
                if (rel.Contains("/School/FractureSpikeRayFire/") || rel.Contains("/Tests~/FractureSpike/")) continue;
                string text = File.ReadAllText(f);
                Assert.False(text.Contains("using RayFire;"), "файл использует RayFire без define: " + rel);
            }
        }

        [Fact]
        public void Gitignore_keeps_the_paid_package_and_the_spike_copy_out_of_git()
        {
            string root = RepoRoot();
            string rootIgnore = File.ReadAllText(Path.Combine(root, ".gitignore"));
            string unityIgnore = File.ReadAllText(Path.Combine(root, "unity", ".gitignore"));
            Assert.Contains("*.unitypackage", rootIgnore);
            Assert.Contains("*.unitypackage", unityIgnore);
            Assert.Contains("Kvartal01.RayFireSpike/", unityIgnore);
            Assert.Contains("Kvartal01/Assets/RayFire/", unityIgnore);
            string ps = Path.Combine(root, "unity", "Kvartal01", "ProjectSettings", "ProjectSettings.asset");
            if (File.Exists(ps)) Assert.DoesNotContain("KVARTAL_RAYFIRE", File.ReadAllText(ps));
        }
    }
}
