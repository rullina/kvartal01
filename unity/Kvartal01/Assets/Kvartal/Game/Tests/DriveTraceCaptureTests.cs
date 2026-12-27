using System;
using System.IO;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public class DriveTraceCaptureTests
    {
        string directory;

        [SetUp]
        public void SetUp() => directory = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

        [TearDown]
        public void TearDown() => Directory.Delete(directory, true);

        [Test, SetCulture("fr-FR")]
        public void PreservesSourceFrameAndOrderThroughTapCatchUpAndInterruption()
        {
            string framesPath, drivePath;
            using (var frames = new FrameTimeCapture(directory, "test", message => Assert.Fail(message)))
            using (var trace = new DriveTraceCapture(frames.PathLabel, "test", message => Assert.Fail(message)))
            {
                framesPath = frames.PathLabel;
                drivePath = trace.PathLabel;
                Assert.AreEqual(Path.ChangeExtension(framesPath, ".drive.csv"), drivePath);
                frames.Sample(.5f, true);
                frames.Sample(.125f, true);
                trace.Record("sample", 1, 1, 21.25, 20, 8.5, true, true, false, false, true, true,
                    -.5f, 1, false, 0, 0, 1, 2, -42);
                trace.Record("sample", 2, 2, 30, 20, 8.75, true, true, false, false, true, true,
                    0, 0, false, 0, 0, 1, 2, -42);
                trace.Record("apply", 3, 1, 155, 40, 20, true, true, false, false, true, true,
                    -.5f, 1, false, 0, 0, 1, 2, -42);
                trace.Record("apply", 3, 2, 155.125, 60, 20, true, true, false, false, true, true,
                    0, 0, false, .25f, 0, 1, 2.005f, -42);
                trace.Record("reset", 3, -1, 156, 60, 125, false, false, true, true, true, false,
                    0, 0, true, .25f, 0, 1, 2.005f, -42);
            }
            CollectionAssert.AreEqual(new[]
            {
                "revision,event,frame,sample_frame,real_ms,fixed_ms,dt_ms,focus,locked,menu,paused,seated,accepted,steer,pedal,brake,speed_mps,cx,cy,cz,car_id",
                "test,sample,1,1,21.250,20.000,8.500,1,1,0,0,1,1,-0.500,1.000,0,0.000,0.000,1.000,2.000,-42",
                "test,sample,2,2,30.000,20.000,8.750,1,1,0,0,1,1,0.000,0.000,0,0.000,0.000,1.000,2.000,-42",
                "test,apply,3,1,155.000,40.000,20.000,1,1,0,0,1,1,-0.500,1.000,0,0.000,0.000,1.000,2.000,-42",
                "test,apply,3,2,155.125,60.000,20.000,1,1,0,0,1,1,0.000,0.000,0,0.250,0.000,1.000,2.005,-42",
                "test,reset,3,-1,156.000,60.000,125.000,0,0,1,1,1,0,0.000,0.000,1,0.250,0.000,1.000,2.005,-42"
            }, File.ReadAllLines(drivePath));
            CollectionAssert.AreEqual(new[]
            {
                "revision,active_ms,frames,fps,mean_ms,p95_ms,max_ms",
                "test,125.000,1,8.00,125.000,125.000,125.000"
            }, File.ReadAllLines(framesPath));
        }

        [Test]
        public void ExistingTraceSurvivesAndFrameCaptureContinues()
        {
            int warnings = 0;
            string path;
            using (var frames = new FrameTimeCapture(directory, "test", message => Assert.Fail(message)))
            {
                path = frames.PathLabel;
                string existing = Path.ChangeExtension(path, ".drive.csv");
                File.WriteAllText(existing, "keep");
                using var trace = new DriveTraceCapture(path, "test", _ => warnings++);
                trace.Record("sample", 1, 1, 20, 20, 20, true, true, false, false, true, true,
                    0, 0, true, 0, 0, 1, 2, -42);
                Assert.IsNull(trace.PathLabel);
                Assert.AreEqual("keep", File.ReadAllText(existing));
                frames.Sample(.01f, true);
                frames.Sample(.01f, true);
            }
            Assert.AreEqual(1, warnings);
            Assert.AreEqual(2, File.ReadAllLines(path).Length);
        }
    }
}
