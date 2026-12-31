using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.Game.Checks
{
    // Native Win64 replay only. Keep the real simulation clock and a bounded desktop render rate.
    internal sealed class ReplayTiming : IDisposable
    {
        readonly string path;
        readonly int previousTarget;
        readonly DriveTraceCapture drive;
        readonly List<(int frame, ReplayRoute.Stage stage, float ms, bool focus, bool active)> frames = new(4096);
        ReplayRoute.Stage previousStage;
        bool previousFocus, previousActive;

        internal ReplayTiming(string profile, string revision)
        {
            path = Path.Combine(profile, "timing.csv");
            if (File.Exists(path)) throw new IOException("Timing report already exists");
            drive = new DriveTraceCapture(path, revision, Debug.LogWarning);
            if (drive.PathLabel == null) throw new IOException("Unable to record drive input");
            previousTarget = Application.targetFrameRate;
            Application.targetFrameRate = 120;
            NivaPilot.DriveTraced += Record;
            Debug.Log($"KV-TIMING START sha={revision} resolution={Screen.width}x{Screen.height} " +
                $"quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} api={SystemInfo.graphicsDeviceType} " +
                $"vsync={QualitySettings.vSyncCount} target={Application.targetFrameRate} " +
                $"gpu={SystemInfo.graphicsDeviceName} cpu={SystemInfo.processorType} input=virtual");
        }

        // A frame interval belongs to the preceding rendered frame. Keep focus loss visible.
        internal void Sample(ReplayRoute.Stage stage)
        {
            if (frames.Count >= 32768 || Time.captureDeltaTime != 0f)
                throw new InvalidOperationException("invalid timed replay length or clock");
            bool focus = Application.isFocused;
            bool active = Time.timeScale > 0f;
            if (Time.frameCount > 0)
                frames.Add((Time.frameCount - 1, previousStage, Time.unscaledDeltaTime * 1000,
                    previousFocus && focus, previousActive && active));
            previousStage = stage;
            previousFocus = focus;
            previousActive = active;
        }

        void Record(NivaPilot pilot, string kind, int source, Vector2 move, bool brake, bool accepted)
        {
            var car = pilot.ActiveCar;
            if (!car) return;
            var p = car.transform.position;
            drive.Record(kind, Time.frameCount, source, Time.realtimeSinceStartupAsDouble * 1000d,
                Time.fixedTimeAsDouble * 1000d, Time.unscaledDeltaTime * 1000d, Application.isFocused,
                Cursor.lockState == CursorLockMode.Locked, pilot.MenuPaused, Time.timeScale <= 0f,
                pilot.IsDriving, accepted, move.x, move.y, brake, pilot.VehicleSpeed, p.x, p.y, p.z, car.GetInstanceID());
        }

        internal void Save()
        {
            using var output = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
            output.WriteLine("frame,stage,ms,focus,active");
            foreach (var f in frames)
                output.WriteLine(FormattableString.Invariant($"{f.frame},{f.stage},{f.ms:F4},{f.focus},{f.active}"));
            Debug.Log($"KV-TIMING END intervals={frames.Count} capture={Time.captureDeltaTime}");
        }

        public void Dispose()
        {
            NivaPilot.DriveTraced -= Record;
            drive.Dispose();
            Application.targetFrameRate = previousTarget;
        }
    }
}
