using System;
using System.IO;
using System.Text.Json;

namespace Kvartal.Sound.Tests
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            var t = new TestContext();
            BusTests.Run(t);
            RoutingTests.Run(t);
            MixTests.Run(t);
            ContractTests.Run(t);
            Console.WriteLine("[sound_cs] checks=" + t.Checks + " failures=" + t.Failures);
            return t.Failures == 0 ? 0 : 1;
        }
    }

    public sealed class TestContext
    {
        public int Failures, Checks;

        public void Check(bool ok, string label)
        {
            Checks++;
            if (ok) return;
            Failures++;
            Console.Error.WriteLine("[check] FAIL " + label);
        }

        public void Near(double actual, double expected, double tolerance, string label)
        {
            Check(Math.Abs(actual - expected) <= tolerance, label + " (" + actual.ToString("R") + " vs " + expected.ToString("R") + ")");
        }
    }

    public static class Data
    {
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };

        public static string Path(string rel) { return System.IO.Path.Combine(AppContext.BaseDirectory, rel); }

        public static T Load<T>(string rel)
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(Path(rel)), Options);
        }

        public static JsonDocument Doc(string rel) { return JsonDocument.Parse(File.ReadAllText(Path(rel))); }
    }
}
