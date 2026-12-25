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
        const float DemonstrationDelay = .9f;
        static readonly WaitForEndOfFrame Rendered = new WaitForEndOfFrame();

        public static Func<OfficerLabStage, IOfficerLabMotion> MotionFactory { get; set; }
        public static string Variant { get; set; } = "D2";
        public static bool Pairs => Environment.GetCommandLineArgs().Contains("-kvOfficerPairs");

        OfficerLabStage stage;
        OfficerLabView view;
        OfficerLabFiles manualFiles;
        Texture2D captureBuffer;
        SimulationMode priorPhysics;
        float priorTimeScale, priorStep;
        int priorVsync, priorFrameRate;
        bool priorBackground, configured, batch, capturing, running, playerView, guides = true;
        int selectedCase, selectedVariant;
        float accumulator, demonstrationWait = -1;
        bool paused, slow;
        bool obstacle;
        float offset;
        OfficerPanel panel;
        static readonly OfficerTrial B50 = OfficerTrial.All.Single(t => t.Id == "B50");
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
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                panel = new OfficerPanel(transform);
                PickB50(MotionFactory == null ? 1 : 0, false);
                demonstrationWait = DemonstrationDelay;
                yield break;
            }

            var source = Option(args, "-kvOfficerSource", "local");
            var folder = Option(args, BatchFlag, Path.Combine(Application.persistentDataPath, SceneName));
            if (args.Contains("-kvB50"))
            {
                bool finished = false;
                try
                {
                    yield return Compare(folder, source, !args.Contains("-kvOfficerNoVideo"), args.Contains("-kvB50Full"));
                    finished = true;
                }
                finally
                {
                    if (captureBuffer != null) Destroy(captureBuffer);
                    Application.Quit(finished ? 0 : 1);
                }
                yield break;
            }
            using var files = new OfficerLabFiles(folder, Variant);
            bool completed = false;
            try
            {
                capturing = !args.Contains("-kvOfficerNoVideo");
                var mesh = stage.Actor.Rig.Skins[0].sharedMesh;
                view.SetView(false);
                ResetTrial(OfficerTrial.All[0]);
                files.RigAndSettings(stage, view, source);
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
                ResetTrial(B50);
                while (!stage.Complete && !stage.Actor.Body.Down) stage.Advance();
                files.Check("before_second_reset", stage.Actor.Body.Down, stage.Last.Mode);
                ResetCheck(files, reference, 2);

                capturing = false;
                yield return Performance(files, B50);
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

        void ResetTrial(OfficerTrial trial, bool active = false, float lateral = 0)
        {
            if (MotionFactory == null)
            {
                stage.Reset(trial, active, lateral);
                return;
            }
            // No joint, solver history or impulse may survive a replay.
            view.Dispose();
            stage.Dispose();
            stage = new OfficerLabStage(transform);
            view = new OfficerLabView(transform, stage);
            stage.Reset(trial, active, lateral);
            // Only one controller may drive the rig in a given take.
            if (!stage.Active) stage.UseMotion(MotionFactory(stage));
        }

        IEnumerator Compare(string folder, string source, bool video, bool full)
        {
            foreach (var take in new[]
            {
                (name: "d2-open", trial: B50, active: false, x: 0f),
                (name: "d2-block", trial: OfficerTrial.Obstacle, active: false, x: 0f),
                (name: "active-open", trial: B50, active: true, x: 0f),
                (name: "active-block", trial: OfficerTrial.Obstacle, active: true, x: 0f),
                (name: "active-offset", trial: OfficerTrial.Obstacle, active: true, x: -.45f)
            })
            {
                // Finish the startup FixedUpdate and let Unity remove the previous
                // rifle and motors. CSV-only runs otherwise reuse pending joints.
                yield return null;
                using var files = new OfficerLabFiles(Path.Combine(folder, take.name), "D2");
                stage.Reset(take.trial, take.active, take.x);
                view.SetView(false);
                bool capture = video && (full || take.x == 0);
                files.RigAndSettings(stage, view, source, capture ? 60 : 0, full);
                files.Input(stage);
                while (!stage.Complete)
                {
                    var f = stage.Advance();
                    files.Sample(take.trial.Id, f);
                    if (!capture || !full && f.Tick >= 144) continue;
                    view.Draw(f, true, ImpactMarker(f));
                    int number = f.Tick + OfficerTrial.PreRoll;
                    yield return SaveFrame(files, take.trial.Id, number, false);
                    if (full) yield return SaveFrame(files, take.trial.Id, number, true);
                }
                files.RecordEvents(stage);
                Debug.Log($"KV-I13 {take.name} mode={stage.Last.Mode} hits={stage.Last.Hits}");
            }
            Debug.Log("KV-I13 B50 COMPLETE");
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

        void Command(OfficerPanel.Action action)
        {
            switch (action)
            {
                case OfficerPanel.Action.Stock: PickB50(0, obstacle); break;
                case OfficerPanel.Action.Balance: PickB50(1, obstacle); break;
                case OfficerPanel.Action.Block: PickB50(selectedVariant, !obstacle); break;
                case OfficerPanel.Action.View: CameraManual(); break;
                case OfficerPanel.Action.Guides: guides = !guides; break;
                case OfficerPanel.Action.Previous: Select(-1); break;
                case OfficerPanel.Action.Next: Select(1); break;
                case OfficerPanel.Action.Run: RunManual(); break;
                case OfficerPanel.Action.Reset: ResetManual(); break;
                case OfficerPanel.Action.OpenImpulse: SelectCase("A01-open"); break;
                case OfficerPanel.Action.BlockImpulse: SelectCase("A01-block"); break;
                case OfficerPanel.Action.Control: SelectCase("A01-control"); break;
                case OfficerPanel.Action.Slow: slow = !slow; break;
                case OfficerPanel.Action.Pause:
                    if (running)
                    {
                        paused = !paused;
                        if (paused) Debug.Log($"KV-I13 MANUAL paused tick={stage.Last.Tick}");
                    }
                    break;
                case OfficerPanel.Action.Step:
                    if (running)
                    {
                        paused = true;
                        accumulator = OfficerTrial.Step;
                    }
                    break;
            }
        }

        static bool ManualKey(KeyCode keyCode, Key key)
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.GetKeyDown(keyCode);
#else
            return Keyboard.current?[key].wasPressedThisFrame == true;
#endif
        }

        void Update()
        {
            if (batch || panel == null || stage.Trial == null) return;
            view.Camera.rect = new Rect(0, panel.Height, 1, 1 - panel.Height);
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButtonDown(0)) Command(panel.ButtonAt(Input.mousePosition));
#else
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                Command(panel.ButtonAt(mouse.position.ReadValue()));
#endif
            if (ManualKey(KeyCode.Alpha1, Key.Digit1)) PickB50(0, obstacle);
            if (ManualKey(KeyCode.Alpha2, Key.Digit2)) PickB50(1, obstacle);
            if (ManualKey(KeyCode.B, Key.B)) PickB50(selectedVariant, !obstacle);
            if (ManualKey(KeyCode.Q, Key.Q)) MoveBlock(-.15f);
            if (ManualKey(KeyCode.E, Key.E)) MoveBlock(.15f);
            if (ManualKey(KeyCode.LeftArrow, Key.LeftArrow)) Select(-1);
            if (ManualKey(KeyCode.RightArrow, Key.RightArrow)) Select(1);
            if (ManualKey(KeyCode.R, Key.R) || ManualKey(KeyCode.Space, Key.Space)) RunManual();
            if (ManualKey(KeyCode.Backspace, Key.Backspace)) ResetManual();
            if (ManualKey(KeyCode.C, Key.C)) CameraManual();
            if (ManualKey(KeyCode.P, Key.P)) Command(OfficerPanel.Action.Pause);
            if (ManualKey(KeyCode.T, Key.T)) Command(OfficerPanel.Action.Slow);
            if (ManualKey(KeyCode.Period, Key.Period)) Command(OfficerPanel.Action.Step);

            if (demonstrationWait >= 0 && Application.isFocused)
            {
                demonstrationWait -= Mathf.Min(.1f, Time.unscaledDeltaTime);
                if (demonstrationWait <= 0) RunManual(automatic: true);
            }
            if (running)
            {
                if (!paused) accumulator += Mathf.Min(.25f, Time.unscaledDeltaTime) * (slow ? .25f : 1);
                while (!stage.Complete && accumulator >= OfficerTrial.Step)
                {
                    var previous = stage.Last;
                    var frame = stage.Advance();
                    if (paused) Debug.Log($"KV-I13 MANUAL step tick={frame.Tick}");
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
            panel.Draw(selectedVariant, obstacle, offset, playerView, guides, stage.Trial, stage.Last,
                manualOutput, ManualState(), slow, paused);
        }

        void StopManual()
        {
            running = false;
            manualFiles?.Dispose();
            manualFiles = null;
        }

        void MoveBlock(float delta)
        {
            offset = Mathf.Clamp(offset + delta, -.9f, .9f);
            PickB50(selectedVariant, true);
        }

        void PickB50(int variant, bool blocked)
        {
            selectedCase = OfficerTrial.All.ToList().IndexOf(B50);
            selectedVariant = variant;
            obstacle = blocked;
            if (!blocked) offset = 0;
            ResetManual();
        }

        void Select(int direction)
        {
            SelectCase(OfficerTrial.All[(selectedCase + direction + OfficerTrial.All.Count) % OfficerTrial.All.Count].Id);
        }

        void SelectCase(string id)
        {
            int index = OfficerTrial.All.ToList().FindIndex(t => t.Id == id);
            if (index < 0) throw new InvalidOperationException("Не найден сценарий стенда " + id);
            selectedVariant = 0;
            obstacle = false;
            offset = 0;
            selectedCase = index;
            ResetManual();
        }

        void ResetManual()
        {
            demonstrationWait = -1;
            paused = false;
            StopManual();
            manualOutput = "";
            ResetTrial(obstacle ? OfficerTrial.Obstacle : OfficerTrial.All[selectedCase], selectedVariant == 1, offset);
            accumulator = 0;
            view.SetView(playerView);
            view.Draw(stage.Last, guides, null);
            LogManualState("reset");
            if (stage.Trial == B50 || stage.Trial == OfficerTrial.Obstacle)
            {
                int x = Mathf.RoundToInt(stage.Block.transform.position.x * 100);
                string variant = stage.Active ? "active" : MotionFactory == null ? "stock" : Variant;
                string block = stage.Block.gameObject.activeInHierarchy ? x.ToString(CultureInfo.InvariantCulture) : "off";
                Debug.Log($"KV-I13 MANUAL config variant={variant} block_cm={block}");
            }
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
                manualFiles.RigAndSettings(stage, view, "local", 0);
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

        string ManualState()
        {
            if (demonstrationWait >= 0) return "Автопоказ";
            if (paused && running) return "Пауза";
            if (!running && stage.Complete) return "Дубль завершён";
            if (!running) return "Готов. Нажмите пробел";
            if (stage.Last.Tick >= 0 && stage.Trial.Impulse > 0 && stage.Last.Dynamic == 0)
                return "D2 кинематический";
            return stage.Last.Mode switch
            {
                "down" => "Сбит с ног",
                "rising" => "Поднимается",
                "stagger" => "Пошатнулся",
                "dead" => "Выведен из строя",
                _ => stage.Last.Hits > 0 ? "Управление восстановлено" : "Прицеливается"
            };
        }

        void OnDestroy()
        {
            StopManual();
            stage?.Dispose();
            view?.Dispose();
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
