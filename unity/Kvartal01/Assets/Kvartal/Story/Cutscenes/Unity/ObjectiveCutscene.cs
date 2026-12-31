using System;
using System.IO;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    // Release the clock and listener before NivaPilot (-10) snapshots them for Escape.
    [DefaultExecutionOrder(-200)]
    public sealed class ObjectiveCutscene : MonoBehaviour
    {
        readonly ObjectiveCaption caption = new ObjectiveCaption();
        ObjectiveSequence sequence;
        Timeline timeline;
        PreviewHost host;
        Func<string> objective;
        Func<bool> blocked;
        Transform line;
        string preferenceFile;

        public Action Detach { private get; set; }
        public bool Active => sequence != null && sequence.Active;
        public bool CutscenesEnabled { get; private set; } = true;

        public static ObjectiveCutscene Install(Camera view, Transform firingLine, Func<string> objective,
            Func<bool> blocked, Action<bool> setLocked)
        {
            if (view == null || firingLine == null || objective == null || blocked == null || setLocked == null)
                throw new ArgumentException("Objective preview needs a camera, firing line, mission and pilot gates.");
            var scene = view.gameObject.AddComponent<ObjectiveCutscene>();
            scene.line = firingLine;
            scene.objective = objective;
            scene.blocked = blocked;
            scene.host = new PreviewHost(view, setLocked);
            scene.timeline = new Timeline(scene.host, null, new SpeechService(null));
            scene.timeline.Finished += scene.Finished;
            scene.sequence = new ObjectiveSequence(scene.timeline, scene.host.Sample);
            scene.Preference(null);
            return scene;
        }

        // An isolated replay profile must not change the player's settings.
        void Preference(bool? save)
        {
            try
            {
                if (preferenceFile == null)
                {
                    string dir = Environment.GetEnvironmentVariable("KVARTAL_SETTINGS_DIR");
                    if (string.IsNullOrWhiteSpace(dir)) dir = Application.persistentDataPath;
                    preferenceFile = Path.Combine(dir, "objective-cutscenes.txt");
                }
                if (save.HasValue)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(preferenceFile));
                    File.WriteAllText(preferenceFile, save.Value ? "1" : "0");
                }
                else CutscenesEnabled = !File.Exists(preferenceFile) || File.ReadAllText(preferenceFile).Trim() != "0";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is NotSupportedException)
            {
                Debug.LogWarning("KV-CUTSCENE settings unavailable: " + error.Message);
            }
        }

        public void SetCutscenesEnabled(bool value)
        {
            CutscenesEnabled = value;
            if (!value) Interrupt("setting");
            Preference(value);
        }

        string Interruption()
        {
            if (!ReplayWindow.Focused) return "focus";
            if (line == null || !host.HasView) return "view";
            if (blocked()) return "blocked";
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) return "escape";
            if (Keyboard.current?.bKey.wasPressedThisFrame == true) return "restart";
            return null;
        }

        void Trace(string action, string reason) => Debug.Log(FormattableString.Invariant(
            $"KV-CUTSCENE {action} reason={reason} frame={Time.frameCount} elapsed={timeline.Elapsed:F3} capture={Time.captureDeltaTime:F6} unscaled={Time.unscaledDeltaTime:F6} scale={Time.timeScale:F3} audioPaused={AudioListener.pause}"));

        // Timeline raises Finished after restoring the view, clock, listener and pilot gate.
        void Finished(string id, bool skipped) => Trace("END", skipped ? "skip" : "complete");

        public void Play()
        {
            if (Active || sequence == null) return;
            string reason = !isActiveAndEnabled || !CutscenesEnabled ? "disabled" :
                Time.timeScale <= 0f ? "paused" : Interruption();
            if (reason != null) { Trace("BYPASS", reason); return; }
            host.Line = line.position;
            sequence.Play(objective());
            if (!Active) { Trace("BYPASS", "empty"); return; }
            Trace("BEGIN", "objective");
            sequence.Tick(0f, Keyboard.current?.spaceKey.isPressed == true);
        }

        internal void Update()
        {
            if (!Active) return;
            string reason = Interruption();
            if (reason != null) { Interrupt(reason); return; }
            // Gameplay and the pilot's exit blend always see the original player pose.
            host.RestoreView();
            // Capture advances one recorded frame per Update, independent of render speed.
            // Both Timeline and SkipHold consume this interval once, even at timeScale zero.
            float capture = Time.captureDeltaTime;
            float seconds = capture > 0f && !float.IsInfinity(capture) ? capture : Time.unscaledDeltaTime;
            sequence.Tick(seconds, Keyboard.current?.spaceKey.isPressed == true);
        }

        // Subscribed after the range, so the pose applies only after its normal view and weapon pass.
        public void AfterView(bool ready)
        {
            if (!Active) return;
            string reason = ready ? "ready" : Interruption();
            if (reason != null) { Interrupt(reason); return; }
            host.Apply();
        }

        internal void OnGUI()
        {
            if (!Active || Event.current.type != EventType.Repaint || Interruption() != null) return;
            caption.Draw(sequence.Subtitle, sequence.SkipProgress, host.Visibility, host.ScreenPoint);
        }

        void Interrupt(string reason)
        {
            if (!Active) return;
            sequence.Cancel();
            Trace("INTERRUPT", reason);
        }

        public void Cancel() => Interrupt("external");
        internal void OnApplicationFocus(bool focused) { if (!focused && !ReplayWindow.Virtual) Interrupt("focus"); }
        internal void OnApplicationPause(bool paused) { if (paused) Interrupt("suspend"); }
        internal void OnDisable() => Interrupt("disable");
        internal void OnDestroy()
        {
            Interrupt("destroy");
            if (timeline != null) timeline.Finished -= Finished;
            Detach?.Invoke();
            Detach = null;
        }

        // Use the existing camera, listener and rendering stack. Freeze combat during the reveal.
        sealed class PreviewHost : ITimelineHost
        {
            readonly Camera view;
            readonly Action<bool> setLocked;
            Vector3 position;
            Quaternion rotation;
            float fov, scale, travel;
            bool audioPaused, acquired;
            public Vector3 Line;
            public float Visibility { get; private set; }
            public bool HasView => view != null && view.isActiveAndEnabled;
            public Vector3 ScreenPoint => view.WorldToScreenPoint(Line);

            public PreviewHost(Camera view, Action<bool> setLocked)
            {
                this.view = view;
                this.setLocked = setLocked;
            }

            public object Begin()
            {
                position = view.transform.position;
                rotation = view.transform.rotation;
                fov = view.fieldOfView;
                scale = Time.timeScale;
                audioPaused = AudioListener.pause;
                acquired = true;
                setLocked(true);
                Time.timeScale = 0f;
                AudioListener.pause = true;
                return this;
            }

            public void Sample(float amount, float visibility)
            {
                travel = amount;
                Visibility = visibility;
            }

            public void Apply()
            {
                // Track in over the open road between Stop and FiringLine, keeping the plate in context.
                Vector3 eye = Line + new Vector3(-1.3f + travel, 3.6f - travel, -3.6f + .7f * travel);
                Vector3 focus = Line + new Vector3(.95f * (1f - travel), 0f, .65f * (1f - travel));
                SetCamera(StoryAxes.ToStory(eye), StoryAxes.ToStory(focus), 58f - 10f * travel);
            }

            public void SetCamera(Vec3 eye, Vec3 focus, float fieldOfView)
            {
                view.transform.position = StoryAxes.ToUnity(eye);
                view.transform.LookAt(StoryAxes.ToUnity(focus));
                view.fieldOfView = fieldOfView;
            }

            public void RestoreView()
            {
                if (view == null || !acquired) return;
                view.transform.position = position;
                view.transform.rotation = rotation;
                view.fieldOfView = fov;
            }

            public void End(object snapshot)
            {
                if (!acquired) return;
                RestoreView();
                acquired = false;
                Visibility = 0f;
                Time.timeScale = scale;
                AudioListener.pause = audioPaused;
                setLocked(false);
            }
        }
    }
}
