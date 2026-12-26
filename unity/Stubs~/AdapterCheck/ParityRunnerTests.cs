using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kvartal.Parity;
using NUnit.Framework;
using UnityEngine;

namespace Kvartal.AdapterCheck
{
    /// <summary>Advance parity runner coroutines manually. Each yield stands for the next frame without rendering frames or images.</summary>
    public class ParityRunnerTests
    {
        string dir;

        [SetUp]
        public void Setup()
        {
            StubScene.Clear();
            dir = Path.Combine(Path.GetTempPath(), "kvartal-parity-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            ScreenCapture.Provider = null;
        }

        [TearDown]
        public void Teardown() { Directory.Delete(dir, true); ScreenCapture.Provider = null; }

        static void Drain(IEnumerator e)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(e);
            int guard = 0;
            while (stack.Count > 0)
            {
                if (++guard > 100000) throw new InvalidOperationException("coroutine never finishes");
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) stack.Push(inner);
            }
        }

        int RunWith(string pointsJson, string only = null)
        {
            string pts = Path.Combine(dir, "points.json");
            File.WriteAllText(pts, pointsJson);
            var go = new GameObject("runner");
            var runner = go.AddComponent<ParityRunner>();
            SetField(runner, "_outDir", Path.Combine(dir, "out"));
            SetField(runner, "_pointsPath", pts);
            if (only != null) SetField(runner, "_only", new HashSet<string>(only.Split(',')));
            int code = -99;
            Action<int> exit = c => code = c;
            Drain((IEnumerator)StubScene.Invoke(runner, "Run", exit));
            return code;
        }

        static void SetField(object o, string name, object v) =>
            o.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(o, v);

        const string OnePoint = "{\"schema\":1,\"size\":[1024,576],\"points\":[{\"id\":\"p1\",\"mode\":\"player\",\"pos\":[1,2,3],\"yaw\":0.1,\"pitch\":0.0,\"settle\":2}]}";

        [Test]
        public void SnapshotOfMissingFileFailsWithCodeOne()
        {
            var go = new GameObject("runner");
            var runner = go.AddComponent<ParityRunner>();
            SetField(runner, "_outDir", dir);
            SetField(runner, "_pointsPath", Path.Combine(dir, "nope.json"));
            int code = -99;
            Drain((IEnumerator)StubScene.Invoke(runner, "Run", (Action<int>)(c => code = c)));
            Assert.AreEqual(1, code);
        }

        [Test]
        public void PointWithoutPositionIsSkippedAndCountsAsFailure()
        {
            int code = RunWith("{\"points\":[{\"id\":\"p1\",\"mode\":\"player\",\"pos\":[]}]}");
            Assert.AreEqual(1, code);
            // parse the JSON because the stub's ToJson escapes non-ASCII characters, defeating substring searches
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "out", "metrics.json")));
            string status = doc.RootElement.GetProperty("points")[0].GetProperty("status").GetString();
            StringAssert.StartsWith("пропущено", status);
            StringAssert.Contains("Run export_points.sh", status);
        }

        [Test]
        public void SuccessfulPointWritesMetricsAndPng()
        {
            ScreenCapture.Provider = () => new Texture2D(1024, 576);
            int code = RunWith(OnePoint);
            Assert.AreEqual(0, code);
            Assert.IsTrue(File.Exists(Path.Combine(dir, "out", "p1.png")));
            string metrics = File.ReadAllText(Path.Combine(dir, "out", "metrics.json"));
            StringAssert.Contains("\"id\":\"p1\"", metrics.Replace(" ", "").Replace("\n", "").Replace("\r", ""));
            StringAssert.Contains("ok", metrics);
        }

        [Test]
        public void MissingHooksAndFrameSizeMismatchAddNotesWithoutFailing()
        {
            ScreenCapture.Provider = () => new Texture2D(800, 600);
            const string points = "{\"size\":[1024,576],\"points\":[{\"id\":\"p1\",\"mode\":\"player\",\"pos\":[1,2,3]," +
                "\"k\":0.25,\"prep\":{\"id\":\"lights\",\"note\":\"switch on\"}}]}";
            Assert.AreEqual(0, RunWith(points));
            var row = JsonUtility.FromJson<ParityMetrics>(File.ReadAllText(Path.Combine(dir, "out", "metrics.json"))).points[0];
            Assert.AreEqual("ok", row.status);
            Assert.AreEqual("time of day k=0.25 was not applied; prep «lights» did not complete: switch on; " +
                "frame 800×600, expected 1024×576", row.note);
        }

        [Test]
        public void NullScreenshotIsReportedNotThrown()
        {
            int code = RunWith(OnePoint);
            Assert.AreEqual(1, code);
            StringAssert.Contains("ScreenCapture returned null", File.ReadAllText(Path.Combine(dir, "out", "metrics.json")));
        }

        [Test]
        public void OnlyFilterSkipsOtherPoints()
        {
            ScreenCapture.Provider = () => new Texture2D(1024, 576);
            int code = RunWith(OnePoint, "other");
            Assert.AreEqual(0, code);
            Assert.IsFalse(File.Exists(Path.Combine(dir, "out", "p1.png")));
        }

        [Test]
        public void BatchBuildWithoutArgumentExitsWithTwo()
        {
            Kvartal.Parity.Editor.ParityBatch.Build();
            Assert.AreEqual(2, UnityEditor.EditorApplication.ExitCode);
        }
    }
}
