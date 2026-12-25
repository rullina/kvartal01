using System;
using System.IO;
using System.Text.Json;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Crowd.Tests
{
    public static class V
    {
        static JsonDocument _crowd, _clips;
        public static JsonElement Crowd { get { return (_crowd ?? (_crowd = Load("crowd.json"))).RootElement; } }
        public static JsonElement Clips { get { return (_clips ?? (_clips = Load("clips.json"))).RootElement; } }

        static JsonDocument Load(string name)
        {
            string path = Path.Combine(AppContext.BaseDirectory, name);
            return JsonDocument.Parse(File.ReadAllText(path));
        }

        public static void Near(double expected, double actual, string what, double tol)
        {
            Assert.True(Math.Abs(expected - actual) <= tol, what + ": ждали " + expected.ToString("R") + ", получили " + actual.ToString("R"));
        }

        /// <summary>Compare angles modulo 2π. Godot normalizes rotation.y to (−π, π].</summary>
        public static void NearAngle(double expected, double actual, string what, double tol)
        {
            double d = Math.IEEERemainder(expected - actual, 2 * Math.PI);
            Assert.True(Math.Abs(d) <= tol, what + ": ждали " + expected.ToString("R") + ", получили " + actual.ToString("R"));
        }

        public static Vec3 Vec(JsonElement e) { return new Vec3((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble()); }

        public static Quat Q(JsonElement e)
        {
            return new Quat((float)e[0].GetDouble(), (float)e[1].GetDouble(), (float)e[2].GetDouble(), (float)e[3].GetDouble());
        }

        public static void NearVec(JsonElement expected, Vec3 actual, string what, double tol)
        {
            Near(expected[0].GetDouble(), actual.X, what + ".x", tol);
            Near(expected[1].GetDouble(), actual.Y, what + ".y", tol);
            Near(expected[2].GetDouble(), actual.Z, what + ".z", tol);
        }

        public static void NearQ(JsonElement expected, Quat actual, string what, double tol)
        {
            Near(expected[0].GetDouble(), actual.X, what + ".x", tol);
            Near(expected[1].GetDouble(), actual.Y, what + ".y", tol);
            Near(expected[2].GetDouble(), actual.Z, what + ".z", tol);
            Near(expected[3].GetDouble(), actual.W, what + ".w", tol);
        }

        /// <summary>Quaternions q and −q represent the same rotation.</summary>
        public static void NearQSign(JsonElement expected, Quat actual, string what, double tol)
        {
            double dot = expected[0].GetDouble() * actual.X + expected[1].GetDouble() * actual.Y + expected[2].GetDouble() * actual.Z + expected[3].GetDouble() * actual.W;
            double sign = dot < 0 ? -1.0 : 1.0;
            Near(expected[0].GetDouble(), sign * actual.X, what + ".x", tol);
            Near(expected[1].GetDouble(), sign * actual.Y, what + ".y", tol);
            Near(expected[2].GetDouble(), sign * actual.Z, what + ".z", tol);
            Near(expected[3].GetDouble(), sign * actual.W, what + ".w", tol);
        }

        public static RectXZ Rect(JsonElement room)
        {
            return new RectXZ((float)room.GetProperty("x").GetDouble(), (float)room.GetProperty("z").GetDouble(),
                (float)room.GetProperty("w").GetDouble(), (float)room.GetProperty("d").GetDouble());
        }
    }
}
