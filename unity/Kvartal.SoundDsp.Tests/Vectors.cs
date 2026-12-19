using Kvartal.Contracts;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Kvartal.SoundDsp;
using Xunit;

namespace Kvartal.SoundDsp.Tests
{
    /// <summary>Эталонные векторы из Godot (tools/unity-sound/export_vectors.sh) и общие проверки.</summary>
    public static class Vectors
    {
        static JsonDocument _doc;

        public static JsonElement Doc
        {
            get
            {
                if (_doc == null)
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "vectors.json");
                    Assert.True(File.Exists(path), "нет vectors.json: sh tools/unity-sound/export_vectors.sh");
                    _doc = JsonDocument.Parse(File.ReadAllText(path));
                }
                return _doc.RootElement;
            }
        }

        public static void Near(double expected, double actual, string what, double tol = 1e-9)
        {
            double limit = tol * Math.Max(1.0, Math.Abs(expected));
            Assert.True(Math.Abs(expected - actual) <= limit, what + ": ждали " + expected.ToString("R") + ", получили " + actual.ToString("R"));
        }

        /// <summary>Записывает вызовы звука в том же виде, что tools/unity-sound/rec_audio.gd.</summary>
        public sealed class Rec : IAudioOut
        {
            public readonly List<object[]> Calls = new List<object[]>();

            public void Layer(string clip, Vec3 at, double gain, double pitch)
            {
                Calls.Add(new object[] { "layer", clip, (double)at.X, (double)at.Y, (double)at.Z, gain, pitch, "" });
            }

            public void Shot(string clip, Vec3 at, double db, double pitch, string bus)
            {
                Calls.Add(new object[] { "shot", clip, (double)at.X, (double)at.Y, (double)at.Z, db, pitch, bus });
            }

            public void CompareWith(JsonElement expected, string what, double tol = 1e-9)
            {
                Assert.True(expected.GetArrayLength() == Calls.Count,
                    what + ": число вызовов, ждали " + expected.GetArrayLength() + ", получили " + Calls.Count);
                int i = 0;
                foreach (JsonElement e in expected.EnumerateArray())
                {
                    object[] c = Calls[i];
                    string ctx = what + " вызов " + i;
                    Assert.Equal(e[0].GetString(), (string)c[0]);
                    Assert.Equal(e[1].GetString(), (string)c[1]);
                    for (int k = 2; k <= 6; k++)
                        Near(e[k].GetDouble(), (double)c[k], ctx + " поле " + k, tol);
                    if (e.GetArrayLength() > 7)
                        Assert.Equal(e[7].GetString(), (string)c[7]);
                    i++;
                }
                Calls.Clear();
            }
        }
    }
}
