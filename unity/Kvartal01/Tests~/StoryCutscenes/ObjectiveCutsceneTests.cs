using System;
using System.IO;
using Kvartal.Story.Cutscenes.UnityAdapters;
using UnityEngine;
using UnityEngine.InputSystem;
using Xunit;

namespace Kvartal.Story.Cutscenes.Tests
{
    [Collection("story-unity-statics")]
    public sealed class ObjectiveCutsceneTests : IDisposable
    {
        const string Profile = "KVARTAL_SETTINGS_DIR";
        readonly string previousProfile = Environment.GetEnvironmentVariable(Profile);
        readonly string profile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        readonly Keyboard previousKeyboard = Keyboard.current;
        readonly bool previousFocus = Application.isFocused, previousPause = AudioListener.pause;
        readonly float previousScale = Time.timeScale, previousDelta = Time.unscaledDeltaTime;
        readonly float previousCapture = Time.captureDeltaTime;
        readonly Vector3 eye = new Vector3(13f, 5f, 8f);
        readonly Quaternion rotation = new Quaternion { y = .6f, w = .8f };
        readonly Camera camera = new Camera { fieldOfView = 74f };
        readonly Transform line = new Transform { position = new Vector3(-1.9f, 0, 9.1f) };
        readonly ObjectiveCutscene scene;
        bool downed, menu, locked;
        int transitions;
        string objective = "A\nB";

        public ObjectiveCutsceneTests()
        {
            Environment.SetEnvironmentVariable(Profile, profile);
            Application.isFocused = true;
            Time.timeScale = .65f;
            Time.captureDeltaTime = 0f;
            AudioListener.pause = false;
            Keyboard.current = new Keyboard();
            camera.transform.position = eye;
            camera.transform.rotation = rotation;
            scene = Install();
        }

        ObjectiveCutscene Install() => ObjectiveCutscene.Install(camera, line, () => objective,
            () => downed || menu, value => { locked = value; transitions++; });

        public void Dispose()
        {
            scene.OnDestroy();
            Debug.Messages.Clear();
            Application.isFocused = previousFocus;
            AudioListener.pause = previousPause;
            Time.timeScale = previousScale;
            Time.unscaledDeltaTime = previousDelta;
            Time.captureDeltaTime = previousCapture;
            Keyboard.current = previousKeyboard;
            Environment.SetEnvironmentVariable(Profile, previousProfile);
            if (Directory.Exists(profile)) Directory.Delete(profile, true);
        }

        void Step(float dt)
        {
            Time.unscaledDeltaTime = dt;
            scene.Update();
            scene.AfterView(false);
        }

        void AssertReleased(bool paused = false)
        {
            Assert.False(scene.Active);
            Assert.False(locked);
            Assert.Equal(2, transitions);
            Assert.Equal(.65f, Time.timeScale);
            Assert.Equal(paused, AudioListener.pause);
            Assert.Equal(eye, camera.transform.position);
            Assert.Equal(rotation, camera.transform.rotation);
            Assert.Equal(74f, camera.fieldOfView);
        }

        [Theory]
        [InlineData("complete", "END")]
        [InlineData("skip", "END")]
        [InlineData("escape", "INTERRUPT")]
        [InlineData("external", "INTERRUPT")]
        public void Only_entry_and_terminal_state_are_logged(string reason, string action)
        {
            Time.captureDeltaTime = 1f / 60f;
            scene.Play();
            for (int i = 0; i < 30; i++) Step(.003f);
            Assert.StartsWith("KV-CUTSCENE BEGIN reason=objective ", Assert.Single(Debug.Messages));
            Assert.Contains("scale=0.000 audioPaused=True", Debug.Messages[0]);
            if (reason == "external") scene.Cancel();
            if (reason == "escape") Keyboard.current.escapeKey.wasPressedThisFrame = true;
            if (reason == "skip") Keyboard.current.spaceKey.isPressed = true;
            for (int i = 0; i < 900; i++) Step(.003f);
            scene.Cancel();
            scene.OnDisable();
            AssertReleased();
            Assert.Equal(2, Debug.Messages.Count);
            Assert.StartsWith($"KV-CUTSCENE {action} reason={reason} ", Debug.Messages[1]);
            Assert.Contains("capture=0.016667", Debug.Messages[1]);
            Assert.Contains("scale=0.650 audioPaused=False", Debug.Messages[1]);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(.003f)]
        [InlineData(.1f)]
        public void Capture_uses_the_recording_interval_while_the_world_is_frozen(float realDelta)
        {
            Time.captureDeltaTime = 1f / 60f;
            scene.Play();
            for (int i = 0; i < 209; i++) Step(realDelta);
            Assert.True(scene.Active);
            Assert.True(locked && AudioListener.pause);
            Assert.Equal(0f, Time.timeScale);
            Step(realDelta);
            if (scene.Active) Step(realDelta); // Float accumulation can require one extra tick.
            AssertReleased();
            Assert.Equal(1f / 60f, Time.captureDeltaTime);
        }

        [Fact]
        public void Capture_skip_rejects_a_carried_brake_and_times_a_fresh_hold()
        {
            Time.captureDeltaTime = 1f / 60f;
            Keyboard.current.spaceKey.isPressed = true;
            scene.Play();
            for (int i = 0; i < 60; i++) Step(0);
            Assert.True(scene.Active);
            Keyboard.current.spaceKey.isPressed = false;
            Step(0);
            Keyboard.current.spaceKey.isPressed = true;
            for (int i = 0; i < 50; i++) Step(0);
            Assert.True(scene.Active);
            Step(0);
            if (scene.Active) Step(0);
            AssertReleased();
        }

        [Fact]
        public void Uncaptured_playback_keeps_real_seconds_independent_of_frame_count()
        {
            scene.Play();
            for (int i = 0; i < 900; i++) Step(.003f);
            Assert.True(scene.Active);
            Step(.81f);
            AssertReleased();
        }

        [Fact]
        public void Uses_unscaled_clock_and_world_anchor_then_restores_nondefault_settings()
        {
            AudioListener.pause = true;
            scene.Play();
            scene.Play();
            scene.AfterView(false);
            Vector3 first = camera.transform.position;
            Assert.Equal(58f, camera.fieldOfView);
            Step(1.2f);
            Assert.True(locked);
            Assert.Equal(0f, Time.timeScale);
            Assert.True(AudioListener.pause);
            Assert.NotEqual(first, camera.transform.position);
            Assert.Equal(48f, camera.fieldOfView);
            Assert.Equal(line.position, camera.transform.LastLookAtTarget);
            camera.transform.rotation = Quaternion.identity;
            Step(3f);
            AssertReleased(true);
        }

        [Theory]
        [InlineData("escape")]
        [InlineData("menu")]
        [InlineData("death")]
        [InlineData("restart")]
        [InlineData("unfocus")]
        [InlineData("suspend")]
        [InlineData("disable")]
        [InlineData("destroy")]
        [InlineData("setting")]
        [InlineData("disabledCamera")]
        [InlineData("unexpectedReady")]
        public void Interruptions_release_once_and_clear_pending_frames(string reason)
        {
            scene.Play();
            Step(.4f);
            Assert.True(scene.Active && locked && AudioListener.pause);
            switch (reason)
            {
                case "escape": Keyboard.current.escapeKey.wasPressedThisFrame = true; break;
                case "restart": Keyboard.current.bKey.wasPressedThisFrame = true; break;
                case "menu": menu = true; break;
                case "death": downed = true; break;
                case "unfocus": scene.OnApplicationFocus(false); break;
                case "suspend": scene.OnApplicationPause(true); break;
                case "disable": scene.OnDisable(); break;
                case "destroy": scene.OnDestroy(); break;
                case "setting": scene.SetCutscenesEnabled(false); break;
                case "disabledCamera": camera.enabled = false; break;
                case "unexpectedReady": scene.AfterView(true); break;
            }
            Step(.1f);
            AssertReleased();
            scene.Cancel();
            Step(1f);
            AssertReleased();
        }

        [Fact]
        public void Brake_does_not_skip_and_Escape_precedes_the_pilot_pause_snapshot()
        {
            Keyboard.current.spaceKey.isPressed = true;
            scene.Play();
            Step(1f);
            Assert.True(scene.Active);
            Keyboard.current.spaceKey.isPressed = false;
            Step(.01f);
            Keyboard.current.spaceKey.isPressed = true;
            Step(SkipHold.HoldSeconds);
            AssertReleased();
            var order = (DefaultExecutionOrder)Attribute.GetCustomAttribute(
                typeof(ObjectiveCutscene), typeof(DefaultExecutionOrder));
            Assert.True(order.order < -10);
        }

        [Fact]
        public void Suppressed_starts_do_not_own_player_or_world_state()
        {
            menu = true;
            scene.Play();
            menu = false;
            downed = true;
            scene.Play();
            downed = false;
            Application.isFocused = false;
            scene.Play();
            Application.isFocused = true;
            Time.timeScale = 0;
            scene.Play();
            Time.timeScale = 1;
            objective = "";
            scene.Play();
            Assert.Equal(0, transitions);
            Assert.False(scene.Active);
        }

        [Fact]
        public void Preference_survives_reinstall_and_teardown_detaches_once()
        {
            int detaches = 0;
            scene.Detach = () => detaches++;
            scene.SetCutscenesEnabled(false);
            scene.OnDestroy();
            scene.OnDestroy();
            Assert.Equal(1, detaches);
            var next = Install();
            next.Play();
            Assert.False(next.Active);
            next.SetCutscenesEnabled(true);
            Assert.True(Install().CutscenesEnabled);
            next.OnDestroy();
        }
    }
}
