using System;
using System.IO;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public class FrameTimeCaptureTests
    {
        string directory;

        [SetUp]
        public void SetUp() => directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        static string ReadOpenLog(string path)
        {
            using var reader = new StreamReader(File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            return reader.ReadToEnd().Replace("\r", "");
        }

        [Test]
        public void PublishesRealFrameDurationsAndFlushesTheLastPartialWindow()
        {
            string path;
            using (var capture = new FrameTimeCapture(directory, "test", message => Assert.Fail(message)))
            {
                path = capture.PathLabel;
                capture.Sample(3f, true); // Interval before F7.
                capture.Sample(.24f, true);
                for (int i = 0; i < 19; i++) capture.Sample(.04f, true);
                StringAssert.Contains("50.00 ms avg   40.00 p95   240.00 max   20.0 FPS", capture.Display);
                StringAssert.Contains(path, capture.Display);
                StringAssert.EndsWith("240.000\n", ReadOpenLog(path));
                capture.Sample(.01f, true);
            }
            CollectionAssert.AreEqual(new[]
            {
                "revision,active_ms,frames,fps,mean_ms,p95_ms,max_ms",
                "test,1000.000,20,20.00,50.000,40.000,240.000",
                "test,1010.000,1,100.00,10.000,10.000,10.000"
            }, File.ReadAllLines(path));
        }

        [Test]
        public void SkipsBothPauseEdgesFocusGapsAndInvalidIntervalsButCountsGameplayStalls()
        {
            using var capture = new FrameTimeCapture(directory, "test", message => Assert.Fail(message));
            capture.Sample(.5f, true);
            capture.Sample(.01f, true);
            capture.Sample(5, false);
            capture.Sample(5, false);
            capture.Sample(5, true);
            capture.Sample(.02f, true);
            capture.Interrupt(); // Focus lost and regained between updates.
            capture.Sample(5, true);
            capture.Sample(float.NaN, true);
            capture.Sample(float.PositiveInfinity, true);
            capture.Sample(-1, true);
            capture.Sample(0, true);
            capture.Sample(1.5f, true);
            Assert.AreEqual("test,1530.000,3,1.96,510.000,1500.000,1500.000",
                ReadOpenLog(capture.PathLabel).Split('\n')[1]);
        }

        [Test]
        public void NoSamplesDuringPauseAndNoOverwriteOnRestart()
        {
            string path;
            using (var capture = new FrameTimeCapture(directory, "first", message => Assert.Fail(message)))
            {
                path = capture.PathLabel;
                capture.Sample(9, false);
                capture.Sample(2, true);
            }
            using var next = new FrameTimeCapture(directory, "next", message => Assert.Fail(message));
            Assert.AreNotEqual(path, next.PathLabel);
            Assert.AreEqual(1, File.ReadAllLines(path).Length);
        }

        [Test]
        public void UnwritableDirectoryKeepsDisplayAndWarnsOnce()
        {
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory, "file");
            File.WriteAllText(file, "unchanged");
            int warnings = 0;
            using var capture = new FrameTimeCapture(file, "test", _ => warnings++);
            for (int i = 0; i < 10; i++) capture.Sample(.25f, true);
            Assert.AreEqual(1, warnings);
            StringAssert.Contains("CSV unavailable", capture.Display);
            StringAssert.Contains("4.0 FPS", capture.Display);
            Assert.AreEqual("unchanged", File.ReadAllText(file));
        }
    }
}
