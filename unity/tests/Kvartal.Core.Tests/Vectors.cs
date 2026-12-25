using System;
using System.IO;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Core.Tests
{
    /// <summary>Read tests/vectors/ballistics.json captured by Godot and define comparison tolerances.</summary>
    static class Vectors
    {
        public static readonly JsonElement Root = Load();

        /// <summary>Coordinate tolerance in meters. Godot uses Jolt raycasts and float32. Match its operation order.</summary>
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
