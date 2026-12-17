// Замер кадра для сравнения URP и HDRP (задача U-00c, docs/unity/render-bench.md).
// Запускается только по флагу командной строки -kvBench, в обычной игре ничего не делает.
//
//   Kvartal01.exe -kvBench -kvVariant urp63 -kvScenes Bench_A_Room,Bench_B_Night -kvOut C:\out -kvSeconds 60 -kvWarmup 5
//
// На каждую сцену пишет <kvOut>/<variant>__<сцена>.json и три снимка .png. По окончании закрывает игру.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Kvartal.Bench
{
    public sealed class BenchRunner : MonoBehaviour
    {
        public const string Flag = "-kvBench";

        string[] scenes = new string[0];
        string outDir = ".";
        string variant = "dev";
        float seconds = 60f;
        float warmup = 5f;
        bool vsync;
        bool quitWhenDone = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Flag) < 0) return;
            var go = new GameObject("KvartalBench");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<BenchRunner>();
            runner.Configure(args);
            runner.StartCoroutine(runner.RunAll());
        }

        void Configure(string[] args)
        {
            string s = Arg(args, "-kvScenes");
            if (!string.IsNullOrEmpty(s)) scenes = s.Split(',');
            outDir = Arg(args, "-kvOut") ?? outDir;
            variant = Arg(args, "-kvVariant") ?? variant;
            float f;
            if (float.TryParse(Arg(args, "-kvSeconds"), NumberStyles.Float, CultureInfo.InvariantCulture, out f)) seconds = f;
            if (float.TryParse(Arg(args, "-kvWarmup"), NumberStyles.Float, CultureInfo.InvariantCulture, out f)) warmup = f;
            vsync = Array.IndexOf(args, "-kvVsync") >= 0;
            quitWhenDone = Array.IndexOf(args, "-kvNoQuit") < 0;
        }

        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator RunAll()
        {
            Directory.CreateDirectory(outDir);
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = vsync ? -1 : 1000;
            var summary = new StringBuilder();
            var failed = false;
            if (scenes.Length == 0) scenes = new[] { SceneManager.GetActiveScene().name };
            foreach (string sceneName in scenes)
            {
                if (SceneManager.GetActiveScene().name != sceneName)
                {
                    if (!Application.CanStreamedLevelBeLoaded(sceneName))
                    {
                        Debug.LogError("KVARTAL-BENCH: сцены нет в сборке: " + sceneName);
                        failed = true;
                        continue;
                    }
                    SceneManager.LoadScene(sceneName);
                    yield return null;
                }
                yield return null;
                yield return null;
                yield return MeasureScene(sceneName);
                summary.AppendLine(sceneName);
            }
            File.WriteAllText(Path.Combine(outDir, variant + "__done.txt"), summary.ToString());
            Debug.Log("KVARTAL-BENCH: готово, сцен: " + scenes.Length);
            if (quitWhenDone) Application.Quit(failed ? 1 : 0);
        }

        IEnumerator MeasureScene(string sceneName)
        {
            Camera cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                Debug.LogError("KVARTAL-BENCH: в сцене " + sceneName + " нет камеры");
                yield break;
            }
            var path = new BenchPath(sceneName);
            var wall = new List<float>(4096);
            var cpuMain = new List<float>(4096);
            var cpuRender = new List<float>(4096);
            var gpu = new List<float>(4096);

            ProfilerRecorder draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            ProfilerRecorder setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            ProfilerRecorder tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            ProfilerRecorder mem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            long drawSum = 0, setPassSum = 0, trisSum = 0, drawMax = 0, trisMax = 0, memMax = 0, counterFrames = 0;

            var timings = new FrameTiming[1];
            float t = 0f;
            float total = warmup + seconds;
            int shots = 0;
            while (t < total)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                t += dt;
                path.Apply(cam.transform, t, 20f);
                FrameTimingManager.CaptureFrameTimings();
                uint got = FrameTimingManager.GetLatestTimings(1, timings);
                if (t < warmup) continue;
                wall.Add(dt * 1000f);
                if (got > 0)
                {
                    if (timings[0].cpuMainThreadFrameTime > 0) cpuMain.Add((float)timings[0].cpuMainThreadFrameTime);
                    if (timings[0].cpuRenderThreadFrameTime > 0) cpuRender.Add((float)timings[0].cpuRenderThreadFrameTime);
                    if (timings[0].gpuFrameTime > 0) gpu.Add((float)timings[0].gpuFrameTime);
                }
                if (draw.Valid)
                {
                    long d = draw.LastValue, tr = tris.Valid ? tris.LastValue : 0;
                    drawSum += d; trisSum += tr; counterFrames++;
                    if (d > drawMax) drawMax = d;
                    if (tr > trisMax) trisMax = tr;
                    if (setPass.Valid) setPassSum += setPass.LastValue;
                }
                if (mem.Valid && mem.LastValue > memMax) memMax = mem.LastValue;
                if (shots < 3 && t >= warmup + seconds * (shots + 1) / 4f)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, variant + "__" + sceneName + "__" + (shots + 1) + ".png"));
                    shots++;
                }
            }
            bool countersOk = draw.Valid;
            draw.Dispose(); setPass.Dispose(); tris.Dispose(); mem.Dispose();
            yield return null; // дать дописаться снимкам

            var sb = new StringBuilder(2048);
            sb.Append("{\n");
            Str(sb, "variant", variant); Str(sb, "scene", sceneName);
            Str(sb, "unity", Application.unityVersion);
            Str(sb, "pipeline", GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.GetType().Name : "Built-in");
            Str(sb, "gpu", SystemInfo.graphicsDeviceName);
            Str(sb, "api", SystemInfo.graphicsDeviceType.ToString());
            Num(sb, "vramMB", SystemInfo.graphicsMemorySize);
            Str(sb, "cpu", SystemInfo.processorType);
            Num(sb, "ramMB", SystemInfo.systemMemorySize);
            Str(sb, "os", SystemInfo.operatingSystem);
            Num(sb, "width", Screen.width); Num(sb, "height", Screen.height);
            Num(sb, "seconds", seconds); Num(sb, "warmup", warmup);
            Num(sb, "frames", wall.Count);
            Stats(sb, "wallMs", wall);
            Stats(sb, "cpuMainMs", cpuMain);
            Stats(sb, "cpuRenderMs", cpuRender);
            Stats(sb, "gpuMs", gpu);
            Num(sb, "countersAvailable", countersOk ? 1 : 0);
            if (countersOk && counterFrames > 0)
            {
                Num(sb, "drawCallsAvg", drawSum / (double)counterFrames); Num(sb, "drawCallsMax", drawMax);
                Num(sb, "setPassAvg", setPassSum / (double)counterFrames);
                Num(sb, "trianglesAvg", trisSum / (double)counterFrames); Num(sb, "trianglesMax", trisMax);
            }
            Num(sb, "usedMemoryMB", memMax / 1048576.0, true);
            sb.Append("}\n");
            File.WriteAllText(Path.Combine(outDir, variant + "__" + sceneName + ".json"), sb.ToString());
            Debug.Log("KVARTAL-BENCH: " + sceneName + " кадров " + wall.Count + ", медиана " + Percentile(wall, 50).ToString("F2", CultureInfo.InvariantCulture) + " мс");
        }

        // ----- статистика и JSON без зависимостей -----

        static void Stats(StringBuilder sb, string key, List<float> v)
        {
            sb.Append("  \"").Append(key).Append("\": ");
            if (v.Count == 0) { sb.Append("null,\n"); return; }
            double sum = 0;
            for (int i = 0; i < v.Count; i++) sum += v[i];
            sb.Append("{\"n\": ").Append(v.Count)
              .Append(", \"avg\": ").Append(F(sum / v.Count))
              .Append(", \"p50\": ").Append(F(Percentile(v, 50)))
              .Append(", \"p95\": ").Append(F(Percentile(v, 95)))
              .Append(", \"p99\": ").Append(F(Percentile(v, 99)))
              .Append(", \"max\": ").Append(F(Percentile(v, 100)))
              .Append("},\n");
        }

        public static float Percentile(List<float> values, float p)
        {
            if (values.Count == 0) return 0f;
            var s = new List<float>(values);
            s.Sort();
            float rank = p / 100f * (s.Count - 1);
            int lo = (int)Mathf.Floor(rank), hi = (int)Mathf.Ceil(rank);
            return s[lo] + (s[hi] - s[lo]) * (rank - lo);
        }

        static string F(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        static void Str(StringBuilder sb, string key, string v)
        {
            sb.Append("  \"").Append(key).Append("\": \"")
              .Append((v ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""))
              .Append("\",\n");
        }

        static void Num(StringBuilder sb, string key, double v, bool last = false)
        {
            sb.Append("  \"").Append(key).Append("\": ").Append(F(v)).Append(last ? "\n" : ",\n");
        }
    }

    /// <summary>
    /// Путь камеры: дочерние объекты "BenchPath" по порядку имён (позиция и поворот), замкнутый круг.
    /// Если пути в сцене нет, камера обходит начало координат по кругу.
    /// </summary>
    public sealed class BenchPath
    {
        readonly List<Transform> points = new List<Transform>();

        public BenchPath(string sceneName)
        {
            GameObject root = GameObject.Find("BenchPath");
            if (root != null)
            {
                for (int i = 0; i < root.transform.childCount; i++) points.Add(root.transform.GetChild(i));
            }
            if (points.Count < 2) points.Clear();
        }

        /// <summary>Ставит камеру на путь за время t (секунды); полный круг за loopSeconds.</summary>
        public void Apply(Transform cam, float t, float loopSeconds)
        {
            if (points.Count == 0)
            {
                float a = t / loopSeconds * Mathf.PI * 2f;
                cam.position = new Vector3(Mathf.Sin(a) * 6f, 1.7f, Mathf.Cos(a) * 6f);
                cam.LookAt(new Vector3(0f, 1.2f, 0f));
                return;
            }
            float u = Mathf.Repeat(t / loopSeconds, 1f) * points.Count;
            int i0 = Mathf.Min((int)u, points.Count - 1);
            int i1 = (i0 + 1) % points.Count;
            float f = Mathf.SmoothStep(0f, 1f, u - i0);
            cam.position = Vector3.Lerp(points[i0].position, points[i1].position, f);
            cam.rotation = Quaternion.Slerp(points[i0].rotation, points[i1].rotation, f);
        }
    }
}
