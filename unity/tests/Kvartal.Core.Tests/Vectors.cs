using System;
using System.IO;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Core.Tests
{
    /// <summary>Чтение tests/vectors/ballistics.json (его снимает Godot) и допуски сравнения.</summary>
    static class Vectors
    {
        public static readonly JsonElement Root = Load();

        /// <summary>Допуск по координатам, м. Godot считает Jolt-лучи и float32, мы повторяем порядок операций.</summary>
        public const double Pos = 2e-5;
        public const double Tight = 1e-4;

        static JsonElement Load()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "vectors", "ballistics.json");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.Clone();
        }

        public static Vec3 V(JsonElement a) =>
            new Vec3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble());

        public static double D(JsonElement e) => e.GetDouble();
    }
}
