using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Xunit;

namespace Kvartal.Doors.Tests
{
    public static class V
    {
        static JsonDocument _doc;

        public static JsonElement Doc
        {
            get
            {
                if (_doc == null)
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "vectors.json");
                    Assert.True(File.Exists(path), "нет vectors.json: sh tools/unity-doors/export_vectors.sh");
                    _doc = JsonDocument.Parse(File.ReadAllText(path));
                }
                return _doc.RootElement;
            }
        }

        public static void Near(double expected, double actual, string what, double tol = 1e-5)
        {
            double limit = tol * Math.Max(1.0, Math.Abs(expected));
            Assert.True(Math.Abs(expected - actual) <= limit, what + ": ждали " + expected.ToString("R") + ", получили " + actual.ToString("R"));
        }

        public static Vec3 Vec(JsonElement a) { return new Vec3((float)a[0].GetDouble(), (float)a[1].GetDouble(), (float)a[2].GetDouble()); }

        public static void NearVec(JsonElement e, Vec3 a, string what, double tol = 1e-5)
        {
            Near(e[0].GetDouble(), a.X, what + ".x", tol);
            Near(e[1].GetDouble(), a.Y, what + ".y", tol);
            Near(e[2].GetDouble(), a.Z, what + ".z", tol);
        }

        public static void NearXf(JsonElement e, Xf t, string what, double tol = 1e-5)
        {
            NearVec(e.GetProperty("o"), t.Origin, what + " origin", tol);
            NearVec(e.GetProperty("x"), t.Basis.X, what + " x", tol);
            NearVec(e.GetProperty("y"), t.Basis.Y, what + " y", tol);
            NearVec(e.GetProperty("z"), t.Basis.Z, what + " z", tol);
        }

        public static Basis3 Basis(JsonElement b) { return new Basis3(Vec(b[0]), Vec(b[1]), Vec(b[2])); }
    }

    public sealed class Host : IDoorHost
    {
        public readonly List<string> Sounds = new List<string>();
        public int ChipCount;
        public double ShakeTotal;
        /// <summary>В Godot каждый CPUParticles3D берёт одно 32-битное число из глобального генератора; здесь воспроизводим это.</summary>
        public GdRandom Burner;
        public void Play(string sound, Vec3 at, double db) { Sounds.Add(sound + "@" + db.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)); }
        public void Chips(Vec3 at, int count) { ChipCount += count; if (Burner != null) Burner.Burn(); }
        public void Shake(double amount) { ShakeTotal += amount; }
    }

    /// <summary>Глобальный randf_range GDScript (double) через PCG Godot из Kvartal.SoundDsp.</summary>
    public sealed class GdRandom : IRandom
    {
        readonly Kvartal.SoundDsp.GodotRandom _r;
        public GdRandom(ulong seed) { _r = new Kvartal.SoundDsp.GodotRandom(seed); }
        public double RandfRange(double from, double to) { return _r.RandfRangeGlobal(from, to); }
        public void Burn() { _r.Randi(); }
    }
}
