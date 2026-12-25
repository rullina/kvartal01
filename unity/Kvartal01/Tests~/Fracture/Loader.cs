using System;
using System.IO;
using System.Text.Json;

namespace Kvartal.School.Fracture.Tests
{
    /// <summary>Находит папки данных и репозитория, разбирает JSON так же, как это сделает адаптер (поля, без свойств).</summary>
    public static class Loader
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true, ReadCommentHandling = JsonCommentHandling.Disallow };

        public static string FindUp(string[] args, string relative, string flag)
        {
            foreach (var a in args)
                if (a.StartsWith(flag)) return a.Substring(flag.Length);
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 12 && dir != null; i++, dir = dir.Parent)
            {
                string probe = Path.Combine(dir.FullName, relative);
                if (File.Exists(probe) || Directory.Exists(probe)) return probe;
            }
            return null;
        }

        public static string DataDir(string[] args)
        {
            return FindUp(args, Path.Combine("unity", "Kvartal01", "Assets", "Kvartal", "School", "Fracture", "Data"), "--data=");
        }

        public static string RepoRoot(string[] args)
        {
            string p = FindUp(args, Path.Combine("tests", "reference", "scripts", "school", "dwall.gd.txt"), "--repo=");
            return p == null ? null : (p.EndsWith("dwall.gd.txt") ? Path.GetFullPath(Path.Combine(p, "..", "..", "..", "..", "..")) : p);
        }

        public static T Read<T>(string dir, string name) { return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(dir, name)), Options); }

        public static FractureCatalog Load(TestContext t, string[] args)
        {
            string dir = DataDir(args);
            if (dir == null) { t.Check(false, "data dir not found"); return null; }
            return new FractureCatalog(Read<MaterialsFile>(dir, "materials.json"), Read<GlassFile>(dir, "glass.json"), Read<FurnitureFile>(dir, "furniture.json"));
        }
    }
}
