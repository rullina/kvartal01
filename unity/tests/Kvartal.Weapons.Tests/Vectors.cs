using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons.Tests
{
    /// <summary>Чтение tests/vectors/weapons.json (его снимает Godot).</summary>
    static class Vectors
    {
        public static readonly JsonElement Root = Load();
        public const double Tol = 2e-5;

        static JsonElement Load()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "vectors", "weapons.json");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.Clone();
        }

        public static JsonElement Run(string id) =>
            Root.GetProperty("runs").EnumerateArray().First(r => r.GetProperty("id").GetString() == id);

        public static Vec3 V(JsonElement a) => new Vec3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble());

        public static double D(JsonElement e) => e.GetDouble();
    }
}
