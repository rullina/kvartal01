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
        static readonly string[] Variants = { "D2", "Active Ragdoll Creator", "PuppetMaster + Final IK" };
        static readonly WaitForEndOfFrame Rendered = new WaitForEndOfFrame();

        OfficerLabStage stage;
        OfficerLabView view;
        OfficerLabFiles manualFiles;
        Texture2D captureBuffer;
        SimulationMode priorPhysics;
        float priorTimeScale, priorStep;
        int priorVsync, priorFrameRate;
        bool priorBackground, configured, batch, capturing, running, playerView, guides = true;
        int selectedCase, selectedVariant;
        float accumulator;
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
                ResetManual();
                yield break;
            }

            var source = Option(args, "-kvOfficerSource", "local");
            var folder = Option(args, BatchFlag, Path.Combine(Application.persistentDataPath, SceneName));
            using var files = new OfficerLabFiles(folder);
            bool completed = false;
            try
            {
                capturing = !args.Contains("-kvOfficerNoVideo");
                var mesh = stage.Actor.Rig.Skins[0].sharedMesh;
                view.SetView(false);
                files.RigAndSettings(stage, view, source);
                stage.Reset(OfficerTrial.All[0]);
                var reference = stage.Last;
                foreach (var trial in OfficerTrial.All)
                {
                    bool recordVideo = capturing && trial.Capture;
                    stage.Reset(trial);
                    files.Input(stage);
                    int number = 0;
                    while (!stage.Complete)
                    {
                        var frame = stage.Advance();
                        files.Sample(trial.Id, frame);
                        if (recordVideo && (frame.Tick + OfficerTrial.PreRoll) % OfficerLabFiles.CaptureStride == 0)
                        {
                            view.Draw(frame, true, ImpactMarker(frame));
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
                var threshold = OfficerTrial.All.Single(c => c.Id == "B50");
                stage.Reset(threshold);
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

        void ResetCheck(OfficerLabFiles files, OfficerLabStage.Frame reference, int take)
        {
            stage.Reset(OfficerTrial.All[0]);
            var actual = stage.Last;
            float error = Vector3.Distance(reference.Pelvis, actual.Pelvis);
            bool clean = actual.Dynamic == 0 && actual.Hp == reference.Hp && actual.Hits == 0 &&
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
            stage.Reset(trial);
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
                $"D2,{trial.Id},{samples.Count},{Percentile(.50f):F4},{Percentile(.95f):F4},{Percentile(.99f):F4},0"));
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
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame) Select(-1);
                if (keys.rightArrowKey.wasPressedThisFrame) Select(1);
                if (keys.rKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) RunManual();
                if (keys.backspaceKey.wasPressedThisFrame) ResetManual();
                if (keys.cKey.wasPressedThisFrame) CameraManual();
            }

            if (running)
            {
                accumulator += Mathf.Min(.25f, Time.unscaledDeltaTime);
                while (!stage.Complete && accumulator >= OfficerTrial.Step)
                {
                    manualFiles.Sample(stage.Trial.Id, stage.Advance());
                    accumulator -= OfficerTrial.Step;
                }
                if (stage.Complete)
                {
                    manualFiles.RecordEvents(stage);
                    manualOutput = manualFiles.Folder;
                    StopManual();
                }
            }
            view.Draw(stage.Last, guides, ImpactMarker(stage.Last));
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

        void ResetManual()
        {
            StopManual();
            stage.Reset(OfficerTrial.All[selectedCase]);
            accumulator = 0;
            view.SetView(playerView);
            view.Draw(stage.Last, guides, null);
        }

        void RunManual()
        {
            if (selectedVariant != 0) return;
            ResetManual();
            manualFiles = new OfficerLabFiles(Path.Combine(Application.persistentDataPath, SceneName,
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff", CultureInfo.InvariantCulture)));
            manualFiles.Input(stage);
            manualFiles.RigAndSettings(stage, view, "local");
            running = true;
        }

        void CameraManual()
        {
            playerView = !playerView;
            view.SetView(playerView);
        }

        void OnGUI()
        {
            if (batch || stage?.Trial == null) return;
            GUILayout.BeginArea(new Rect(16, 16, Mathf.Min(510, Screen.width - 32), 230), GUI.skin.box);
            int variant = GUILayout.Toolbar(selectedVariant, Variants);
            if (variant != selectedVariant)
            {
                selectedVariant = variant;
                ResetManual();
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀", GUILayout.Width(34))) Select(-1);
            GUILayout.Label(stage.Trial.Label);
            if (GUILayout.Button("▶", GUILayout.Width(34))) Select(1);
            GUILayout.EndHorizontal();
            if (selectedVariant != 0) GUILayout.Label("Пакет не импортирован");
            GUILayout.BeginHorizontal();
            GUI.enabled = selectedVariant == 0;
            if (GUILayout.Button("Запуск / повтор (Space / R)")) RunManual();
            GUI.enabled = true;
            if (GUILayout.Button("Сброс (Backspace)")) ResetManual();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(playerView ? "Сбоку (C)" : "От игрока (C)")) CameraManual();
            guides = GUILayout.Toggle(guides, "Метки замеров");
            GUILayout.EndHorizontal();
            var f = stage.Last;
            float gripCm = Vector3.Distance(f.Wrist, f.Grip) * 100;
            GUILayout.Label($"{f.Tick / 60f:+0.00;-0.00;0.00} с · HP {f.Hp:0.#} · Попадания {f.Hits} · Выстрелы {f.Rounds} · Кисть {gripCm:0.0} см");
            if (!string.IsNullOrEmpty(manualOutput)) GUILayout.Label(manualOutput);
            GUILayout.EndArea();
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
