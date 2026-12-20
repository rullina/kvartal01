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
                selectedCase = OfficerTrial.All.ToList().IndexOf(B50);
                selectedVariant = 1;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                panel = new OfficerPanel(transform);
                ResetManual();
                yield break;
            }

            var source = Option(args, "-kvOfficerSource", "local");
            var folder = Option(args, BatchFlag, Path.Combine(Application.persistentDataPath, SceneName));
            if (args.Contains("-kvB50"))
            {
                bool finished = false;
                try
                {
                    yield return Compare(folder, source, !args.Contains("-kvOfficerNoVideo"));
                    finished = true;
                }
                finally
                {
                    if (captureBuffer != null) Destroy(captureBuffer);
                    Application.Quit(finished ? 0 : 1);
                }
                yield break;
            }
            using var files = new OfficerLabFiles(folder);
            bool completed = false;
            try
            {
                capturing = !args.Contains("-kvOfficerNoVideo");
                var mesh = stage.Actor.Rig.Skins[0].sharedMesh;
                view.SetView(false);
                stage.Reset(OfficerTrial.All[0]);
                files.RigAndSettings(stage, view, source);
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

        IEnumerator Compare(string folder, string source, bool video)
        {
            // Let Unity finish the startup frame (including any queued FixedUpdate)
            // before the first recorded pose, just as in subsequent manual repeats.
            if (video) yield return Rendered;
            foreach (var active in new[] { false, true })
            foreach (var trial in new[] { B50, OfficerTrial.Obstacle })
            {
                string name = (active ? "active" : "d2") + (trial.Blocked ? "-block" : "-open");
                using var files = new OfficerLabFiles(Path.Combine(folder, name));
                stage.Reset(trial, active);
                view.SetView(false);
                files.RigAndSettings(stage, view, source, video ? 60 : 0);
                files.Input(stage);
                while (!stage.Complete)
                {
                    var f = stage.Advance();
                    files.Sample(trial.Id, f);
                    if (video && f.Tick < 144)
                    {
                        view.Draw(f, true, ImpactMarker(f));
                        yield return SaveFrame(files, trial.Id, f.Tick + OfficerTrial.PreRoll, false);
                    }
                }
                files.RecordEvents(stage);
                Debug.Log($"KV-I13 {name} mode={stage.Last.Mode} hits={stage.Last.Hits}");
            }
            stage.Reset(OfficerTrial.Obstacle, true, -.45f);
            using (var shifted = new OfficerLabFiles(Path.Combine(folder, "active-offset")))
            {
                shifted.RigAndSettings(stage, view, source, 0);
                shifted.Input(stage);
                while (!stage.Complete) shifted.Sample(stage.Trial.Id, stage.Advance());
                shifted.RecordEvents(stage);
            }
            Debug.Log("KV-I13 B50 COMPLETE");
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

        void Command(int command)
        {
            switch (command)
            {
                case 0: PickB50(0, obstacle); break;
                case 1: PickB50(1, obstacle); break;
                case 2: PickB50(selectedVariant, !obstacle); break;
                case 3: CameraManual(); break;
                case 4: guides = !guides; break;
                case 5: Select(-1); break;
                case 6: Select(1); break;
                case 7: RunManual(); break;
                case 8: ResetManual(); break;
                case 9: MoveBlock(-.15f); break;
                case 10: MoveBlock(.15f); break;
            }
        }

        // Some Win64 players deliver window events but enumerate no raw input devices in Wine.
        readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        void OnApplicationFocus(bool focused)
        {
            if (!focused) held.Clear();
        }

        void OnGUI()
        {
            if (batch || panel == null) return;
            var e = Event.current;
            if (Mouse.current == null && e.type == EventType.MouseDown && e.button == 0)
                Command(panel.ButtonAt(new Vector2(e.mousePosition.x, Screen.height - e.mousePosition.y)));
            if (e.type == EventType.KeyUp) held.Remove(e.keyCode);
            if (Keyboard.current != null || e.type != EventType.KeyDown || !held.Add(e.keyCode)) return;
            Command(e.keyCode switch
            {
                KeyCode.Alpha1 => 0, KeyCode.Alpha2 => 1, KeyCode.B => 2, KeyCode.C => 3,
                KeyCode.LeftArrow => 5, KeyCode.RightArrow => 6,
                KeyCode.R or KeyCode.Space => 7, KeyCode.Backspace => 8,
                KeyCode.Q => 9, KeyCode.E => 10, _ => -1
            });
        }

        void Update()
        {
            if (batch || panel == null || stage.Trial == null) return;
            view.Camera.rect = new Rect(0, panel.Height, 1, 1 - panel.Height);
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                Command(panel.ButtonAt(mouse.position.ReadValue()));
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.digit1Key.wasPressedThisFrame) PickB50(0, obstacle);
                if (keys.digit2Key.wasPressedThisFrame) PickB50(1, obstacle);
                if (keys.bKey.wasPressedThisFrame) PickB50(selectedVariant, !obstacle);
                if (keys.qKey.wasPressedThisFrame) MoveBlock(-.15f);
                if (keys.eKey.wasPressedThisFrame) MoveBlock(.15f);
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
            var sample = stage.Last;
            panel.Draw(selectedVariant, obstacle, offset, playerView, guides, stage.Trial, sample, manualOutput);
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
            selectedVariant = 0;
            obstacle = false;
            offset = 0;
            selectedCase = (selectedCase + direction + OfficerTrial.All.Count) % OfficerTrial.All.Count;
            ResetManual();
        }

        void ResetManual()
        {
            StopManual();
            manualOutput = "";
            stage.Reset(obstacle ? OfficerTrial.Obstacle : OfficerTrial.All[selectedCase], selectedVariant == 1, offset);

            accumulator = 0;
            view.SetView(playerView);
            view.Draw(stage.Last, guides, null);
        }

        void RunManual()
        {
            ResetManual();
            manualFiles = new OfficerLabFiles(Path.Combine(Application.persistentDataPath, SceneName,
                DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff", CultureInfo.InvariantCulture)));
            manualFiles.Input(stage);
            manualFiles.RigAndSettings(stage, view, "local");
            running = true;
            Debug.Log($"KV-I13 MANUAL {stage.Trial.Id} active={stage.Active} blockX={offset:F2}");
        }

        void CameraManual()
        {
            playerView = !playerView;
            view.SetView(playerView);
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
