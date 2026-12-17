using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace Kvartal.Parity
{
    /// <summary>
    /// Паритетный раннер: по points.json ставит камеру в каждую точку, ждёт, снимает кадр 1024×576 в PNG и пишет
    /// metrics.json в формате Godot (tools/unity-parity/compare.py читает оба).
    /// Запуск: собранный плеер с ключами
    ///   -parity-out ПАПКА -parity-points ФАЙЛ.json [-parity-only id1,id2] -screen-width 1024 -screen-height 576 -screen-fullscreen 0
    /// Ключ -parity-out включает раннер сам (RuntimeInitializeOnLoadMethod), в обычной игре его нет.
    /// Не проверено: код написан без запуска Unity, имена счётчиков профайлера и работа ScreenCapture в URP не проверены.
    /// Счётчики отрисовки доступны только в Development Build и в редакторе.
    /// </summary>
    public class ParityRunner : MonoBehaviour
    {
        const int Measure = 6;          // кадров для среднего времени кадра (как MEASURE в tests/shots.gd)
        const int DefaultSettle = 40;   // как SETTLE у точек без своего значения (в Godot 30 у базы, 40 у AGENTS.md; берём из points.json)

        string _outDir;
        string _pointsPath;
        HashSet<string> _only;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Arg("-parity-out") == null)
                return;
            var go = new GameObject("KvartalParity");
            DontDestroyOnLoad(go);
            go.AddComponent<ParityRunner>();
        }

        static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name)
                    return args[i + 1];
            return null;
        }

        IEnumerator Start()
        {
            _outDir = Arg("-parity-out");
            _pointsPath = Arg("-parity-points");
            string only = Arg("-parity-only");
            if (!string.IsNullOrEmpty(only))
                _only = new HashSet<string>(only.Split(','));
            int code = 0;
            yield return Run(c => code = c);
            Debug.Log("[parity] exit " + code);
            Application.Quit(code);
        }

        IEnumerator Run(Action<int> exit)
        {
            ParityPointsFile file;
            try
            {
                if (string.IsNullOrEmpty(_pointsPath))
                    throw new FormatException("нужен ключ -parity-points ФАЙЛ.json");
                file = ParityPointsFile.Parse(File.ReadAllText(_pointsPath));
                Directory.CreateDirectory(_outDir);
            }
            catch (Exception e)
            {
                Debug.LogError("[parity] " + e.Message);
                exit(1);
                yield break;
            }

            // как --fixed-fps 60 в Godot: время идёт по шагам, повторяемость от запуска к запуску
            Time.captureFramerate = 60;
            Time.fixedDeltaTime = 1f / 60f;
            if (Screen.width != file.Width || Screen.height != file.Height)
            {
                Screen.SetResolution(file.Width, file.Height, false);
                yield return null;
                yield return null;
            }

            var hooks = FindHooks();
            if (hooks == null)
                Debug.LogWarning("[parity] в сцене нет IParityHooks: время суток и подготовка точек не повторяются");

            var camObj = new GameObject("ParityCamera");
            var cam = camObj.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1500f;
            cam.depth = 1000f;

            // снимать должна только наша камера
            var others = new List<Camera>();
            foreach (var c in Camera.allCameras)
                if (c != cam && c.enabled)
                {
                    others.Add(c);
                    c.enabled = false;
                }

            var results = new List<ParityResult>();
            int failures = 0;
            foreach (var p in file.points)
            {
                if (_only != null && !_only.Contains(p.id))
                    continue;
                var r = new ParityResult { id = p.id, src = p.src, title = p.title };
                if (!ParityMath.TryCameraPose(p, file, out var pos, out var rot, out var fov))
                {
                    r.status = "пропущено: нет позиции (points.json без resolve; запустить export_points.sh)";
                    failures++;
                    results.Add(r);
                    Debug.LogWarning("[parity] " + p.id + ": " + r.status);
                    continue;
                }
                yield return Shoot(p, file, hooks, cam, pos, rot, fov, r);
                if (r.status != "ok")
                    failures++;
                results.Add(r);
            }

            foreach (var c in others)
                if (c != null)
                    c.enabled = true;
            Destroy(camObj);

            var metrics = new ParityMetrics
            {
                unity = Application.unityVersion,
                adapter = SystemInfo.graphicsDeviceName,
                size = new[] { file.Width, file.Height },
                points = results.ToArray(),
            };
            File.WriteAllText(Path.Combine(_outDir, "metrics.json"), JsonUtility.ToJson(metrics, true));
            Debug.Log("[parity] done: " + results.Count + " points, failures=" + failures + " → " + _outDir);
            exit(failures == 0 ? 0 : 1);
        }

        IEnumerator Shoot(ParityPoint p, ParityPointsFile file, IParityHooks hooks, Camera cam,
                          Vector3 pos, Quaternion rot, float fov, ParityResult r)
        {
            var notes = new List<string>();
            if (hooks != null)
            {
                hooks.SetTimeOfDay(p.k);
            }
            else
            {
                notes.Add("время суток k=" + p.k.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " не применено");
            }
            if (p.HasPrep)
            {
                bool ok = false;
                if (hooks != null)
                    yield return hooks.Prep(p, v => ok = v);
                if (!ok)
                    notes.Add("prep «" + p.PrepId + "» не выполнен" + (p.prep != null && !string.IsNullOrEmpty(p.prep.note) ? ": " + p.prep.note : ""));
            }

            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
            cam.enabled = true;

            int settle = p.settle > 0 ? p.settle : DefaultSettle;
            for (int i = 0; i < settle; i++)
                yield return new WaitForFixedUpdate();
            yield return null;

            using (var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
            using (var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            {
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < Measure; i++)
                    yield return null;
                sw.Stop();
                r.ms = (float)(sw.Elapsed.TotalMilliseconds / Measure);

                yield return new WaitForEndOfFrame();
                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex == null)
                {
                    r.status = "ScreenCapture вернул null";
                    yield break;
                }
                if (tex.width != file.Width || tex.height != file.Height)
                    notes.Add("кадр " + tex.width + "×" + tex.height + ", ожидалось " + file.Width + "×" + file.Height);
                File.WriteAllBytes(Path.Combine(_outDir, p.id + ".png"), ImageConversion.EncodeToPNG(tex));
                Destroy(tex);
                r.draws = draws.Valid ? draws.LastValue : -1;
                r.prims = tris.Valid ? tris.LastValue : -1;
            }
            r.mem_mb = Profiler.GetTotalAllocatedMemoryLong() / 1048576f;
            r.status = "ok";
            r.note = notes.Count > 0 ? string.Join("; ", notes) : null;
            Debug.Log("[parity] " + p.id + " " + r.ms.ToString("0.0") + " ms draws=" + r.draws + " prims=" + r.prims +
                      (r.note != null ? " (" + r.note + ")" : ""));
        }

        static IParityHooks FindHooks()
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb is IParityHooks h)
                    return h;
            return null;
        }
    }
}
