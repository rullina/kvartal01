using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;

namespace Kvartal.Vehicles.Police.Tests
{
    /// <summary>Чтение tests/vectors/police.json (его снимает Godot).</summary>
    static class Vectors
    {
        public static readonly JsonElement Root = Load();
        public const double Dt = 1.0 / 60.0;

        static JsonElement Load()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "vectors", "police.json");
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.Clone();
        }

        public static JsonElement Car(string id) => Root.GetProperty("cars").EnumerateArray().First(r => r.GetProperty("id").GetString() == id);
        public static JsonElement CarHit(string id) => Root.GetProperty("car_hits").EnumerateArray().First(r => r.GetProperty("id").GetString() == id);
        public static JsonElement Heli(string id) => Root.GetProperty("heli").EnumerateArray().First(r => r.GetProperty("id").GetString() == id);

        public static Vec3 V(JsonElement a) => new Vec3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble());
    }
}
