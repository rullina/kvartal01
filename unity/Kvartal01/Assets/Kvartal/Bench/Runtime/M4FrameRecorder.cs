using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[assembly: InternalsVisibleTo("Kvartal.Bench.Tests")]

namespace Kvartal.Bench
{
    // W-11. One passive observer for both passes. No camera, input or per-frame logging.
    [DefaultExecutionOrder(10000)]
    public sealed class M4FrameRecorder : MonoBehaviour
    {
        [Serializable]
        internal struct Sample
        {
            public string run;
            public int scene, frame;
            public float ms;
            public bool paused;
        }

        [Serializable]
        internal sealed class Capture
        {
            public string run;
            public int firstFrame, endFrame, endScene;
            public double startupMs;
            public string unity, os, cpu, gpu, api, pipeline, quality;
            public int width, height, vSync, targetFrameRate, msaa;
            public List<Sample> frames = new List<Sample>(32768);
        }

        Capture capture;
        Sample previous;
        int reloads;
        bool suspended;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (Environment.GetEnvironmentVariable("KVARTAL_M4_FRAMES") != "1" ||
                Environment.GetEnvironmentVariable("KVARTAL_ROUTE_TRACE") != "1") return;
            StartRecording(Environment.GetEnvironmentVariable("KVARTAL_ROUTE_RUN"),
                Environment.GetCommandLineArgs());
        }

        internal static M4FrameRecorder StartRecording(string run, string[] args)
        {
            if (!Guid.TryParseExact(run, "N", out _) || Array.IndexOf(args, BenchRunner.Flag) >= 0)
                return null;

            var host = new GameObject("M4FrameRecorder");
            DontDestroyOnLoad(host);
            var recorder = host.AddComponent<M4FrameRecorder>();
            recorder.capture = new Capture
            {
                run = run,
                startupMs = Time.realtimeSinceStartupAsDouble * 1000,
                unity = Application.unityVersion,
                os = SystemInfo.operatingSystem,
                cpu = SystemInfo.processorType,
                gpu = SystemInfo.graphicsDeviceName,
                api = SystemInfo.graphicsDeviceType.ToString(),
                pipeline = GraphicsSettings.currentRenderPipeline
                    ? GraphicsSettings.currentRenderPipeline.name : "Built-in",
                quality = QualitySettings.names[QualitySettings.GetQualityLevel()],
                vSync = QualitySettings.vSyncCount,
                targetFrameRate = Application.targetFrameRate,
                msaa = QualitySettings.antiAliasing,
                width = Screen.width,
                height = Screen.height
            };
            return recorder;
        }

        void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (paused) previous.paused = true;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) previous.paused = true;
        }

        void LateUpdate()
        {
            int scene = SceneManager.GetActiveScene().handle;
            int frame = Time.frameCount;
            bool paused = suspended || !Application.isFocused || Time.timeScale <= 0f;
            if (previous.run == null)
                capture.firstFrame = frame;
            else
            {
                // In frame N+1 the unscaled interval measures frame N, including its PhysX contact.
                previous.ms = Time.unscaledDeltaTime * 1000f;
                previous.paused |= paused;
                capture.frames.Add(previous);

                // Write once, outside gameplay, after the second B and before the glazing drive.
                if (previous.scene != scene && ++reloads == 2)
                {
                    enabled = false;
                    capture.endFrame = frame;
                    capture.endScene = scene;
                    string path = Path.Combine(Application.persistentDataPath, $"m4-{capture.run}.json");
                    File.WriteAllText(path, JsonUtility.ToJson(capture));
                    Destroy(gameObject);
                    return;
                }
            }
            previous = new Sample { run = capture.run, scene = scene, frame = frame, paused = paused };
        }
    }
}
