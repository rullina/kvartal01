// Прогон пробы разрушения (U-23c). Запускается только по флагу командной строки -kvFractureSpike, в обычной игре молчит.
//
//   Kvartal01-spike.exe -kvFractureSpike -kvSpikeOut C:\out -kvSpikeRun r1 -kvSpikeProviders own,rayfire
//        [-kvSpikeScenarios wall_blast,wall_shots,window_shot] [-kvSpikeFrames 300] [-kvSpikeWarmup 60] [-kvSpikeData C:\data]
//
// На каждый сценарий пишет <out>/<run>__<поставщик>__<сценарий>.json и .csv (время каждого кадра). Затем закрывает игру.
// Поставщик rayfire виден, только если пакет RayFire подключён (First-Run.ps1 -RayFire): иначе в файл пишется «не выполнено».
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Kvartal.School.Fracture;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Kvartal.School.Fracture.Spike
{
    /// <summary>Каталог данных разрушения из JSON-файлов каталога (JsonUtility читает те же публичные поля, что и тесты).</summary>
    public static class SpikeCatalogLoader
    {
        public static FractureCatalog Load(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                throw new DirectoryNotFoundException("нет каталога данных разрушения: " + dir + " (ключ -kvSpikeData или StreamingAssets/FractureData)");
            MaterialsFile m = JsonUtility.FromJson<MaterialsFile>(File.ReadAllText(Path.Combine(dir, "materials.json")));
            GlassFile g = JsonUtility.FromJson<GlassFile>(File.ReadAllText(Path.Combine(dir, "glass.json")));
            FurnitureFile f = JsonUtility.FromJson<FurnitureFile>(File.ReadAllText(Path.Combine(dir, "furniture.json")));
            return new FractureCatalog(m, g, f);
        }
    }

    /// <summary>Земля, камера и свет для сцен пробы: одни и те же у обоих поставщиков.</summary>
    public sealed class SpikeWorld
    {
        public GameObject Root;
        public Camera Cam;

        public static SpikeWorld Create()
        {
            var w = new SpikeWorld();
            w.Root = new GameObject("SpikeWorld");
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "SpikeGround";
            ground.transform.SetParent(w.Root.transform);
            ground.transform.position = new Vector3(SpikeGeometry.WallLength * 0.5f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            var camGo = new GameObject("SpikeCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(w.Root.transform);
            camGo.transform.position = SpikeGeometry.CameraPosition;
            camGo.transform.LookAt(SpikeGeometry.WallCenter);
            w.Cam = camGo.AddComponent<Camera>();
            w.Cam.fieldOfView = 60f;
            w.Cam.clearFlags = CameraClearFlags.SolidColor;
            w.Cam.backgroundColor = new Color(0.55f, 0.65f, 0.8f);
            var lightGo = new GameObject("SpikeLight");
            lightGo.transform.SetParent(w.Root.transform);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.shadows = LightShadows.Soft;
            return w;
        }
    }

    public sealed class SpikeRunner : MonoBehaviour
    {
        public const string Flag = "-kvFractureSpike";
        const string WatchFlag = "-kvSpikeWatch";
        // RayFire 2.13: 0,2 с до разрушения после инициализации и до 0,05 с сдвига birthTime.
        const float WarmupSeconds = 0.25f;

        string outDir = ".", runId = "r1", dataDir;
        string[] providers = { "own", "rayfire" };
        string[] scenarios = SpikeScenarios.All;
        int frames = 300, warmup = 60;
        bool watch;
        string watchTitle = "", watchStatus = "";
        GUIStyle watchLabel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Flag) < 0) return;
            OwnCutScenarioSource.CatalogLoader = SpikeCatalogLoader.Load;
            if (SpikeRegistry.Find("own") == null) SpikeRegistry.Register(new OwnCutScenarioSource());
            var go = new GameObject("KvartalFractureSpike");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<SpikeRunner>();
            runner.Configure(args);
            runner.StartCoroutine(runner.RunAll());
        }

        void Configure(string[] args)
        {
            watch = Array.IndexOf(args, WatchFlag) >= 0;
            outDir = Arg(args, "-kvSpikeOut") ?? outDir;
            runId = Arg(args, "-kvSpikeRun") ?? runId;
            dataDir = Arg(args, "-kvSpikeData") ?? Path.Combine(Application.streamingAssetsPath, "FractureData");
            string p = Arg(args, "-kvSpikeProviders");
            if (!string.IsNullOrEmpty(p)) providers = p.Split(',');
            string s = Arg(args, "-kvSpikeScenarios");
            if (!string.IsNullOrEmpty(s)) scenarios = s.Split(',');
            int n;
            if (int.TryParse(Arg(args, "-kvSpikeFrames"), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n > 0) frames = n;
            if (int.TryParse(Arg(args, "-kvSpikeWarmup"), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 0) warmup = n;
            if (watch) warmup = 90;
        }

        void OnGUI()
        {
            if (!watch) return;
            if (watchLabel == null) watchLabel = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            GUILayout.BeginArea(new Rect(16, 16, Mathf.Min(520, Screen.width - 32), 108), GUI.skin.box);
            GUILayout.Label(watchTitle, watchLabel);
            GUILayout.Label(watchStatus, watchLabel);
            GUILayout.EndArea();
        }

        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator RunAll()
        {
            if (!watch) Directory.CreateDirectory(outDir);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = watch ? 60 : 1000;
            ClearScene();
            int failed = 0;
            foreach (string providerId in providers)
            {
                foreach (string scenarioId in scenarios)
                {
                    SpikeResult result = null;
                    yield return RunScenario(providerId.Trim(), scenarioId.Trim(), r => result = r);
                    if (result == null || !result.ok) failed++;
                }
            }
            if (!watch) File.WriteAllText(Path.Combine(outDir, runId + "__done.txt"), "ошибок: " + failed + "\n");
            Debug.Log("KVARTAL-SPIKE: готово, не выполнено сценариев: " + failed);
            Application.Quit(0);   // «не выполнено» (например, нет пакета) не ошибка запуска: итог смотрит First-Run.ps1 по JSON
        }

        IEnumerator RunScenario(string providerId, string scenarioId, Action<SpikeResult> done)
        {
            var result = new SpikeResult { provider = providerId, scenario = scenarioId, run = runId };
            if (watch)
            {
                watchTitle = scenarioId switch
                {
                    SpikeScenarios.WallBlast => "Стена · импульс",
                    SpikeScenarios.WallShots => "Стена · серия попаданий",
                    SpikeScenarios.WindowShot => "Окно · попадание",
                    _ => scenarioId
                };
                watchStatus = "Подготовка сцены";
            }
            ISpikeScenarioSource source = SpikeRegistry.Find(providerId);
            if (source == null)
            {
                result.note = "поставщик не зарегистрирован (пакет RayFire не подключён или сборка без KVARTAL_RAYFIRE)";
                Save(result, null);
                if (watch) { watchStatus = result.note; yield return new WaitForSecondsRealtime(3f); }
                done(result);
                yield break;
            }
            result.providerVersion = source.Version;
            ISpikeScenario sc = source.Create(scenarioId);
            if (sc == null)
            {
                result.note = "сценарий не поддержан поставщиком";
                Save(result, null);
                done(result);
                yield break;
            }

            SpikeWorld world = SpikeWorld.Create();
            string buildError = null;
            try { sc.Build(world.Root.transform, dataDir); }
            catch (Exception e) { buildError = e.GetType().Name + ": " + e.Message; Debug.LogException(e); }
            if (buildError != null)
            {
                result.note = "сборка сцены: " + buildError;
                Save(result, null);
                if (watch) { watchStatus = result.note; yield return new WaitForSecondsRealtime(3f); }
                yield return Teardown(sc);
                done(result);
                yield break;
            }

            float warmupUntil = Time.time + WarmupSeconds;
            for (int i = 0; i < warmup || Time.time < warmupUntil; i++) yield return null;
            GC.Collect();
            yield return null;

            result.bodiesBefore = sc.CountBodies();
            int fragmentsBefore = sc.CountFragments();
            bool producedFragments = false;
            var frameMs = new List<double>(frames);
            var physicsMs = new List<double>(frames);
            var gcBytes = new List<double>(frames);
            var bodies = new List<int>(frames);
            ProfilerRecorder physics = ProfilerRecorder.StartNew(ProfilerCategory.Physics, "Physics.Simulate");
            ProfilerRecorder gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            var sw = new Stopwatch();
            string stepError = null;
            double trigger = 0;
            int visibleFragments = -1;
            for (int f = 0; f < frames; f++)
            {
                yield return null;
                frameMs.Add(Time.unscaledDeltaTime * 1000.0);
                if (physics.Valid && physics.LastValue > 0) physicsMs.Add(physics.LastValue / 1e6);
                if (gc.Valid) gcBytes.Add(gc.LastValue);
                sw.Restart();
                bool acted = false;
                try { acted = sc.Step(f); }
                catch (Exception e) { stepError = e.GetType().Name + ": " + e.Message; Debug.LogException(e); }
                sw.Stop();
                if (acted) trigger += sw.Elapsed.TotalMilliseconds;
                bodies.Add(sc.CountBodies());
                if (watch || !producedFragments)
                {
                    int fragments = sc.CountFragments();
                    producedFragments |= fragments > fragmentsBefore;
                    if (watch && visibleFragments != fragments)
                    {
                        visibleFragments = fragments;
                        watchStatus = "Осколки: " + fragments;
                    }
                }
                if (stepError != null) break;
            }
            physics.Dispose();
            gc.Dispose();

            double avgDt = SpikeStats.Mean(frameMs) / 1000.0;
            SpikeStats.Fill(result, frameMs, physicsMs, gcBytes, bodies, avgDt);
            result.triggerMs = trigger;
            result.fragmentsAfter = sc.CountFragments();
            result.Complete(stepError, producedFragments);
            Save(result, frameMs);
            if (watch && !result.ok) { watchStatus = result.note; yield return new WaitForSecondsRealtime(3f); }
            Debug.Log("KVARTAL-SPIKE: " + providerId + " / " + scenarioId + " p95 " + result.frameP95Ms.ToString("0.00", CultureInfo.InvariantCulture) + " мс, тел " + result.bodiesPeak);
            yield return Teardown(sc);
            done(result);
        }

        IEnumerator Teardown(ISpikeScenario sc)
        {
            try { sc.Cleanup(); } catch (Exception e) { Debug.LogException(e); }
            ClearScene();
            for (int i = 0; i < 3; i++) yield return null;
            GC.Collect();
        }

        static void ClearScene()
        {
            // Раннер живёт в DontDestroyOnLoad, а камера, свет и стенд — в активной сцене.
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                root.SetActive(false);
                Destroy(root);
            }
        }

        void Save(SpikeResult r, List<double> frameMs)
        {
            if (watch) return;
            string stem = Path.Combine(outDir, runId + "__" + r.provider + "__" + r.scenario);
            File.WriteAllText(stem + ".json", JsonUtility.ToJson(r, true), new UTF8Encoding(false));
            if (frameMs != null)
            {
                var sb = new StringBuilder("frameMs\n");
                for (int i = 0; i < frameMs.Count; i++) sb.Append(frameMs[i].ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
                File.WriteAllText(stem + ".csv", sb.ToString(), new UTF8Encoding(false));
            }
        }
    }
}
