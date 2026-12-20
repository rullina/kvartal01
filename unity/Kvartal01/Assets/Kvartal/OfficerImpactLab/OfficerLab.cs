using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Kvartal.OfficerImpactLab
{
    [DisallowMultipleComponent]
    public sealed class OfficerLab : MonoBehaviour
    {
        public const string ScenePath = "Assets/Kvartal/OfficerImpactLab/OfficerImpactLab.unity";
        const string SceneName = "OfficerImpactLab";
        const string BatchFlag = "-kvOfficerCheck";
        const string Demonstration = "B50";
        const float DemonstrationDelay = .9f;
        static readonly WaitForEndOfFrame Rendered = new WaitForEndOfFrame();

        public static Func<OfficerLabStage, IOfficerLabMotion> MotionFactory { get; set; }
        public static string Variant { get; set; } = "D2";
        public static bool Pairs => Environment.GetCommandLineArgs().Contains("-kvOfficerPairs");

        OfficerLabStage stage;
        OfficerLabView view;
        OfficerLabFiles manualFiles;
        GUISkin panelSkin;
        Texture2D captureBuffer;
        SimulationMode priorPhysics;
        float priorTimeScale, priorStep;
        int priorVsync, priorFrameRate;
        bool priorBackground, configured, batch, capturing, running, playerView, guides = true;
        int selectedCase;
        float accumulator, demonstrationWait = -1;
        string manualOutput = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void LoadForPlayer()
        {
            var args = Environment.GetCommandLineArgs();
            if (!(args.Contains("-kvOfficerLab") || args.Contains(BatchFlag)) ||
                SceneManager.GetActiveScene().name == SceneName) return;
            if (Application.CanStreamedLevelBeLoaded(SceneName)) SceneManager.LoadScene(SceneName);
            else
            {
                Debug.LogError("I-13: плеер собран без OfficerImpactLab.");
                Application.Quit(2);
            }
        }

        void Awake()
        {
            priorPhysics = Physics.simulationMode;
            priorTimeScale = Time.timeScale;
            priorStep = Time.fixedDeltaTime;
            priorVsync = QualitySettings.vSyncCount;
            priorFrameRate = Application.targetFrameRate;
            priorBackground = Application.runInBackground;
            configured = true;
            // Keep the stock FixedUpdate and BulletSystem idle. The lab advances the same
            // actor methods, physics and bullet world in one explicit 60 Hz sequence.
            Physics.simulationMode = SimulationMode.Script;
            Time.fixedDeltaTime = OfficerTrial.Step;
            Time.timeScale = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Application.runInBackground = true;
            stage = new OfficerLabStage(transform);
            view = new OfficerLabView(transform, stage);
        }

        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            batch = args.Contains(BatchFlag);
            if (!batch)
            {
                SelectCase(Demonstration);
                demonstrationWait = DemonstrationDelay;
                LayoutManualCamera();
                yield break;
            }

            var source = Option(args, "-kvOfficerSource", "local");
            var folder = Option(args, BatchFlag, Path.Combine(Application.persistentDataPath, SceneName));
            using var files = new OfficerLabFiles(folder, Variant);
            bool completed = false;
            try
            {
                capturing = !args.Contains("-kvOfficerNoVideo");
                var mesh = stage.Actor.Rig.Skins[0].sharedMesh;
                view.SetView(false);
                files.RigAndSettings(stage, view, source);
                ResetTrial(OfficerTrial.All[0]);
                var reference = stage.Last;
                foreach (var trial in OfficerTrial.All)
                {
                    bool recordVideo = capturing && (Pairs
                        ? trial.Id is "A01-control" or "A01-open" or "B50"
                        : trial.Capture);
                    ResetTrial(trial);
                    files.Input(stage);
                    int number = 0;
                    while (!stage.Complete)
                    {
                        var frame = stage.Advance();
                        files.Sample(trial.Id, frame);
                        if (recordVideo && (!Pairs || frame.Tick <= 144) && (frame.Tick + OfficerTrial.PreRoll) % OfficerLabFiles.CaptureStride == 0)
                        {
                            view.Draw(frame, !Pairs, ImpactMarker(frame));
                            yield return SaveFrame(files, trial.Id, number, false);
                            yield return SaveFrame(files, trial.Id, number, true);
                            number++;
                        }
                        else if (frame.Tick % 60 == 0 && !recordVideo)
                        {
                            view.Draw(frame, false, null);
                            yield return null;
                        }
                    }
                    files.RecordEvents(stage);
                    Debug.Log($"KV-I13 {trial.Id} mode={stage.Last.Mode} hits={stage.Last.Hits} shots={stage.Last.Rounds} capture={number}");
                }

                view.SetView(false);
                var cameraBefore = view.Camera.transform.position;
                var before = stage.Last;
                var hip = stage.Actor.Rig.Bone("Bip01 Pelvis");
                view.SetView(true);
                yield return Rendered;
                yield return Rendered;
                float cameraTravel = Vector3.Distance(cameraBefore, view.Camera.transform.position);
                float bodyShift = Mathf.Max(Vector3.Distance(before.Root, stage.Actor.transform.position),
                    Vector3.Distance(before.Pelvis, hip.position));
                bool sameMesh = mesh == stage.Actor.Rig.Skins[0].sharedMesh;
                files.Check("camera_shift", cameraTravel > 1 && bodyShift < .001f && sameMesh,
                    FormattableString.Invariant($"camera_m={cameraTravel:F4} body_m={bodyShift:F5} same_mesh={sameMesh}"));

                ResetCheck(files, reference, 1);
                var threshold = OfficerTrial.All.Single(c => c.Id == Demonstration);
                ResetTrial(threshold);
                while (!stage.Complete && !stage.Actor.Body.Down) stage.Advance();
                files.Check("before_second_reset", stage.Actor.Body.Down, stage.Last.Mode);
                ResetCheck(files, reference, 2);

                capturing = false;
                yield return Performance(files, threshold);
                Debug.Log($"KV-I13 COMPLETE sha={source} trials={OfficerTrial.All.Count} out={files.Folder}");
                completed = true;
            }
            finally
            {
                view.SetView(false);
                if (captureBuffer != null) Destroy(captureBuffer);
                Application.Quit(completed ? 0 : 1);
            }
        }

        void ResetTrial(OfficerTrial trial)
        {
            if (MotionFactory == null)
            {
                stage.Reset(trial);
                return;
            }
            // No joint, solver history or impulse may survive a replay.
            view.Dispose();
            stage.Dispose();
            stage = new OfficerLabStage(transform);
            view = new OfficerLabView(transform, stage);
            stage.Reset(trial);
            stage.UseMotion(MotionFactory(stage));
        }

        void ResetCheck(OfficerLabFiles files, OfficerLabStage.Frame reference, int take)
        {
            ResetTrial(OfficerTrial.All[0]);
            var actual = stage.Last;
            float error = Vector3.Distance(reference.Pelvis, actual.Pelvis);
            bool clean = actual.Dynamic == reference.Dynamic && actual.Hp == reference.Hp && actual.Hits == 0 &&
                actual.Marks == 0 && actual.Rounds == 0 && actual.Mode == reference.Mode &&
                actual.Root == reference.Root && Vector3.Distance(actual.Grip, reference.Grip) < .001f;
            files.Check("reset_" + take, clean && error < .001f,
                FormattableString.Invariant($"pelvis_m={error:F5} hp={actual.Hp} bodies={actual.Dynamic} hits={actual.Hits} marks={actual.Marks} rounds={actual.Rounds}"));
        }

        IEnumerator SaveFrame(OfficerLabFiles files, string id, int number, bool player)
        {
            view.SetView(player);
            yield return Rendered;
            string directory = Path.Combine(files.Folder, "frames", id, player ? "player" : "side");
            Directory.CreateDirectory(directory);
            if (captureBuffer == null)
                captureBuffer = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            captureBuffer.ReadPixels(new Rect(0, 0, captureBuffer.width, captureBuffer.height), 0, 0, false);
            captureBuffer.Apply(false);
            File.WriteAllBytes(Path.Combine(directory, $"{number:D4}.jpg"), captureBuffer.EncodeToJPG(82));
        }

        IEnumerator Performance(OfficerLabFiles files, OfficerTrial trial)
        {
            view.Draw(stage.Last, false, null);
            view.SetView(false);
            // Warm up rendering without readback. Measure the same gameplay timeline once.
            for (int i = 0; i < 30; ++i) yield return null;
            ResetTrial(trial);
            float pending = 0;
            var samples = new List<float>();
            while (!stage.Complete)
            {
                yield return null;
                float dt = Time.unscaledDeltaTime;
                if (stage.Tick >= 0) samples.Add(dt * 1000);
                pending += dt;
                while (pending >= OfficerTrial.Step && !stage.Complete)
                {
                    stage.Advance();
                    pending -= OfficerTrial.Step;
                }
            }
            samples.Sort();
            float Percentile(float p) => samples[Mathf.Clamp(Mathf.CeilToInt(p * samples.Count) - 1, 0, samples.Count - 1)];
            using var output = new StreamWriter(Path.Combine(files.Folder, "frame-time.csv"));
            output.WriteLine("variant,scenario,samples,p50_ms,p95_ms,p99_ms,recording");
            if (samples.Count > 0) output.WriteLine(FormattableString.Invariant(
                $"{Variant},{trial.Id},{samples.Count},{Percentile(.50f):F4},{Percentile(.95f):F4},{Percentile(.99f):F4},0"));
        }

        static string Option(string[] args, string name, string fallback)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length && !args[index + 1].StartsWith("-", StringComparison.Ordinal)
                ? args[index + 1] : fallback;
        }

        Vector3? ImpactMarker(OfficerLabStage.Frame frame)
        {
            for (int i = stage.Events.Count - 1; i >= 0; --i)
            {
                var e = stage.Events[i];
                if (frame.Tick - e.Tick > 18) break;
                if (e.Kind == "hit" || (e.Kind == "input" && e.Detail is "ignored_kinematic" or "applied"))
                    return e.Point;
            }
            return null;
        }

        void Update()
        {
            if (batch || stage.Trial == null) return;
            LayoutManualCamera();
            if (ManualKey(KeyCode.LeftArrow, Key.LeftArrow)) Select(-1);
            if (ManualKey(KeyCode.RightArrow, Key.RightArrow)) Select(1);
            if (ManualKey(KeyCode.R, Key.R) || ManualKey(KeyCode.Space, Key.Space)) RunManual();
            if (ManualKey(KeyCode.Backspace, Key.Backspace)) ResetManual();
            if (ManualKey(KeyCode.C, Key.C)) CameraManual();
            if (demonstrationWait >= 0 && Application.isFocused)
            {
                demonstrationWait -= Mathf.Min(.1f, Time.unscaledDeltaTime);
                if (demonstrationWait <= 0) RunManual(automatic: true);
            }

            if (running)
            {
                accumulator += Mathf.Min(.25f, Time.unscaledDeltaTime);
                while (!stage.Complete && accumulator >= OfficerTrial.Step)
                {
                    var previous = stage.Last;
                    var frame = stage.Advance();
                    manualFiles?.Sample(stage.Trial.Id, frame);
                    if (frame.Mode != previous.Mode || frame.Hits != previous.Hits)
                        LogManualState("state");
                    accumulator -= OfficerTrial.Step;
                }
                if (stage.Complete)
                {
                    if (manualFiles != null)
                    {
                        manualFiles.RecordEvents(stage);
                        manualOutput = "CSV: " + manualFiles.Folder;
                    }
                    LogManualState("complete");
                    StopManual();
                }
            }
            view.Draw(stage.Last, guides, ImpactMarker(stage.Last));
        }

        static bool ManualKey(KeyCode keyCode, Key key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.GetKeyDown(keyCode);
#else
            return Keyboard.current?[key].wasPressedThisFrame == true;
#endif
        }

        void StopManual()
        {
            running = false;
            manualFiles?.Dispose();
            manualFiles = null;
        }

        void Select(int offset)
        {
            selectedCase = (selectedCase + offset + OfficerTrial.All.Count) % OfficerTrial.All.Count;
            ResetManual();
        }

        void SelectCase(string id)
        {
            for (int i = 0; i < OfficerTrial.All.Count; i++)
            {
                if (OfficerTrial.All[i].Id != id) continue;
                selectedCase = i;
                ResetManual();
                return;
            }
            throw new InvalidOperationException("Не найден сценарий стенда " + id);
        }

        void ResetManual()
        {
            demonstrationWait = -1;
            StopManual();
            manualOutput = "";
            ResetTrial(OfficerTrial.All[selectedCase]);
            accumulator = 0;
            view.SetView(playerView);
            view.Draw(stage.Last, guides, null);
            LogManualState("reset");
        }

        void RunManual(bool automatic = false)
        {
            ResetManual();
            if (!automatic) OpenManualRecording();
            running = true;
            Debug.Log($"KV-I13 MANUAL start={(automatic ? "auto" : "input")} trial={stage.Trial.Id}");
        }

        void OpenManualRecording()
        {
            try
            {
                manualFiles = new OfficerLabFiles(Path.Combine(Application.persistentDataPath, SceneName,
                    DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff", CultureInfo.InvariantCulture)), Variant);
                manualFiles.Input(stage);
                manualFiles.RigAndSettings(stage, view, "local");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                manualFiles?.Dispose();
                manualFiles = null;
                manualOutput = "Ошибка записи CSV";
                Debug.LogWarning("I-13: " + error.Message);
            }
        }

        void LogManualState(string action)
        {
            var sample = stage.Last;
            Debug.Log($"KV-I13 MANUAL {action} trial={stage.Trial.Id} mode={sample.Mode} hits={sample.Hits}");
        }

        void CameraManual()
        {
            playerView = !playerView;
            view.SetView(playerView);
        }

        float PanelHeight => Screen.height < 500 ? 155 : 175;

        void LayoutManualCamera()
        {
            float bottom = Mathf.Min(.55f, PanelHeight / Screen.height);
            view.Camera.rect = new Rect(0, bottom, 1, 1 - bottom);
        }

        string ManualState()
        {
            if (demonstrationWait >= 0) return "Сейчас покажем попадание и подъём бойца";
            if (!running && stage.Complete) return "Дубль завершён";
            if (!running) return "Готов. Нажмите пробел";
            if (stage.Last.Tick >= 0 && stage.Trial.Impulse > 0 && stage.Last.Dynamic == 0)
                return "Импульс подан. Тела D2 кинематические, шаг сохранён";
            return stage.Last.Mode switch
            {
                "down" => "Сбит с ног",
                "rising" => "Поднимается",
                "stagger" => "Пошатнулся",
                "dead" => "Выведен из строя",
                _ => stage.Last.Hits > 0 ? "Управление восстановлено" : "Прицеливается"
            };
        }

        void OnGUI()
        {
            if (batch || stage?.Trial == null) return;
            if (panelSkin == null)
            {
                panelSkin = Instantiate(GUI.skin);
                panelSkin.font = Resources.Load<Font>("KvartalPauseFont");
            }

            GUI.skin = panelSkin;
            GUILayout.BeginArea(new Rect(8, Screen.height - PanelHeight + 4, Screen.width - 16, PanelHeight - 8), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Variant);
            if (GUILayout.Button(playerView ? "Сбоку (C)" : "От игрока (C)", GUILayout.Width(160))) CameraManual();
            guides = GUILayout.Toggle(guides, "Метки замеров");
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Игровое попадание")) SelectCase(Demonstration);
            if (GUILayout.Button("Импульс без тумбы")) SelectCase("A01-open");
            if (GUILayout.Button("Импульс с тумбой")) SelectCase("A01-block");
            if (GUILayout.Button("Контроль")) SelectCase("A01-control");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(34))) Select(-1);
            GUILayout.Label(stage.Trial.Label.Replace(" · ", " - ").Replace("Н·с", "Н*с"));
            if (GUILayout.Button(">", GUILayout.Width(34))) Select(1);
            if (GUILayout.Button("Запуск / повтор (Пробел)")) RunManual();
            if (GUILayout.Button("Сброс (Backspace)")) ResetManual();
            GUILayout.EndHorizontal();
            var f = stage.Last;
            float gripCm = Vector3.Distance(f.Wrist, f.Grip) * 100;
            GUILayout.Label($"{ManualState()} | {f.Tick / 60f:+0.00;-0.00;0.00} с | HP {f.Hp:0.#} | Хват {gripCm:0.0} см");
            if (!string.IsNullOrEmpty(manualOutput)) GUILayout.Label(manualOutput);
            GUILayout.EndArea();
        }

        void OnDestroy()
        {
            StopManual();
            stage?.Dispose();
            view?.Dispose();
            if (panelSkin != null) Destroy(panelSkin);
            if (!configured) return;
            Physics.simulationMode = priorPhysics;
            Time.fixedDeltaTime = priorStep;
            Time.timeScale = priorTimeScale;
            QualitySettings.vSyncCount = priorVsync;
            Application.targetFrameRate = priorFrameRate;
            Application.runInBackground = priorBackground;
        }
    }
}
