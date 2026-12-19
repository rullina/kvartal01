using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Core.Controls;
using Kvartal.Core.State.UnityAdapters;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;
using Xunit;

namespace Kvartal.Core.State.Tests
{
    /// <summary>Тесты Unity-адаптера U-10 (Core/State: настройки, слоты, главы, цели, меню) против минимальных заглушек.</summary>
    [Collection("core-state-unity-statics")]
    public class CoreStateAdapterTests : IDisposable
    {
        readonly string _tempDir;

        public CoreStateAdapterTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "kvartal_core_state_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            Application.persistentDataPath = _tempDir;
            AudioListener.volume = 1f;
            Time.timeScale = 1f;
            Time.deltaTime = 1f / 60f;
            Screen.width = 1600;
            Screen.height = 900;
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
        }

        sealed class FakeSnapshotBridge : IWorldSnapshotBridge
        {
            public bool OpeningBlocksRetry { get; set; }
            public int RestoreCount;
            public bool LastCold;
            public int HideDownedCount;

            public CheckpointData Capture(string id, int wave, ChapterStats stats)
            {
                string phase = id == "yard" || id == "stairs" ? "sandbox" : id == "defense" ? "school" : "intro";
                string stage = id == "run" || id == "defense" ? id : "none";
                return new CheckpointData
                {
                    Version = CheckpointStore.Version,
                    Id = id,
                    Phase = phase,
                    Stage = stage,
                    Wave = wave,
                    Stats = stats.Clone(),
                    Position = new Vec3(1f, 2f, 3f),
                    Hp = 100.0,
                    Selected = "ak",
                    Inventory = { ["ak"] = new Vec2i(30, 90) },
                    Yarik = Xform.Identity,
                    Car = Xform.Identity,
                    Crate = "none",
                };
            }

            public void Restore(CheckpointData point, bool cold)
            {
                RestoreCount++;
                LastCold = cold;
            }

            public void HideDownedLabel() => HideDownedCount++;
        }

        sealed class FakeSceneLoader : ISceneLoader
        {
            public bool IsLoading { get; private set; }
            public float Progress { get; private set; }
            public string LastScene { get; private set; }
            Action _pendingDone;

            public void LoadSceneAsync(string sceneName, Action onCompleted = null)
            {
                LastScene = sceneName;
                IsLoading = true;
                Progress = 0.5f;
                _pendingDone = onCompleted;
            }

            public void Complete()
            {
                Progress = 1f;
                IsLoading = false;
                Action cb = _pendingDone;
                _pendingDone = null;
                cb?.Invoke();
            }
        }

        sealed class FakeTimeScale : ITimeScale { public float Scale { get; set; } = 1f; }
        sealed class FakeCursor : ICursor { public bool Captured { get; set; } = true; }

        [Fact]
        public void AudioMixer_adapter_maps_channels_effects_buses_and_mute_to_minus_80db()
        {
            var mixer = new AudioMixer();
            var adapter = new UnityAudioMixerAdapter(mixer);
            var settings = new Settings(adapter);

            settings.SetVolume("Master", 100.0);
            settings.SetVolume("Voice", 0.0);
            settings.SetVolume("Effects", 50.0);
            settings.SetVolume("Ambience", 100.0);

            Assert.InRange(mixer.ExposedFloats["MasterVolume"], -0.01f, 0.01f);
            Assert.Equal(-80f, mixer.ExposedFloats["VoiceVolume"]);
            Assert.InRange(mixer.ExposedFloats["NearVolume"], -6.1f, -5.9f);
            Assert.InRange(mixer.ExposedFloats["WorldVolume"], -6.1f, -5.9f);
            Assert.InRange(mixer.ExposedFloats["DistantVolume"], -6.1f, -5.9f);
            Assert.InRange(mixer.ExposedFloats["AmbienceVolume"], -1.01f, -0.99f);
        }

        [Fact]
        public void AudioMixer_adapter_uses_custom_map_and_falls_back_to_AudioListener_when_Master_missing()
        {
            var mixer = new AudioMixer { AllowedParams = new HashSet<string> { "VoiceDb" } };
            var missing = new List<string>();
            var adapter = new UnityAudioMixerAdapter(mixer, new Dictionary<string, string>
            {
                ["Voice"] = "VoiceDb",
                ["Master"] = "MissingMaster",
            });
            adapter.MissingParameter += (bus, param) => missing.Add(bus + ":" + param);

            adapter.SetBus("Voice", false, -6.0);
            Assert.True(adapter.LastSetSucceeded);
            Assert.Equal(-6f, mixer.ExposedFloats["VoiceDb"]);

            adapter.SetBus("Master", true, 0.0);
            Assert.False(adapter.LastSetSucceeded);
            Assert.Equal(1, adapter.MissingParamCount);
            Assert.Contains("Master:MissingMaster", missing);
            Assert.Equal(0f, AudioListener.volume);

            adapter.SetBus("Master", false, -6.0206);
            Assert.InRange(AudioListener.volume, 0.49f, 0.51f);
        }

        [Fact]
        public void CorePaths_loads_settings_migrates_legacy_quality_and_persists_checkpoint_slot()
        {
            File.WriteAllText(UnityCorePaths.LegacyQualityPath(_tempDir), "[q]\nlevel=1\nauto=false\n");
            var settings = new Settings();
            UnityCorePaths.ConfigureAndLoad(settings, _tempDir);

            Assert.True(settings.Subtitles); // правило владельца: субтитры включены по умолчанию
            Assert.Equal(1, settings.Quality);
            Assert.Equal(1, settings.AutoLevel);
            Assert.Equal(Path.Combine(_tempDir, Settings.DefaultFile), settings.ConfigPath);
            Assert.Equal(Path.Combine(_tempDir, CheckpointStore.DefaultFile), CheckpointStore.SlotPath);

            settings.Fov = 100;
            Assert.True(settings.Save());
            var reloaded = new Settings();
            UnityCorePaths.ConfigureAndLoad(reloaded, _tempDir);
            Assert.Equal(100, reloaded.Fov);

            var bridge = new FakeSnapshotBridge();
            var world = new UnityChapterWorld(bridge);
            var chapter = new Chapter(world);
            chapter.Setup(null, chapterLaunch: true);
            chapter.Checkpoint("yard", 0, playerDowned: false);

            CheckpointData fromDisk = CheckpointStore.Read();
            Assert.NotNull(fromDisk);
            Assert.Equal("yard", fromDisk.Id);
            Assert.Equal("Блок А", world.LastNotification);
            Assert.False(world.LastNotificationError);
        }

        [Fact]
        public void Settings_profile_defaults_repairs_and_reloads_listener_gain_without_moving_checkpoint()
        {
            string slot = CheckpointStore.SlotPath;
            string path = UnityCorePaths.SettingsPath(_tempDir);
            var settings = new Settings(new UnityAudioMixerAdapter());
            UnityCorePaths.LoadSettings(settings, _tempDir);

            Assert.False(File.Exists(path));
            Assert.Equal(1.0, settings.Sensitivity);
            Assert.Equal(1f, AudioListener.volume);

            File.WriteAllText(path, "[view]\nsensitivity=NaN\n[audio]\nMaster=broken\n");
            settings.Sensitivity = 2.0;
            settings.SetVolume("Master", 0.0);
            UnityCorePaths.LoadSettings(settings, _tempDir);
            Assert.Equal(1.0, settings.Sensitivity);
            Assert.Equal(100.0, settings.Volume("Master"));
            Assert.Equal(1f, AudioListener.volume);

            settings.Sensitivity = 2.5;
            settings.SetVolume("Master", 25.0);
            settings.SetVolume("Voice", 0.0);
            Assert.Equal(.25f, AudioListener.volume, 4);
            Assert.True(settings.Save());

            var reloaded = new Settings(new UnityAudioMixerAdapter());
            UnityCorePaths.LoadSettings(reloaded, _tempDir);
            Assert.Equal((2.5, 2.5), reloaded.MouseFactor());
            Assert.Equal(25.0, reloaded.Volume("Master"));
            Assert.Equal(.25f, AudioListener.volume, 4);
            Assert.Equal(slot, CheckpointStore.SlotPath);
            Assert.False(File.Exists(UnityCorePaths.CheckpointPath(_tempDir)));
        }

        [Fact]
        public void CameraFovSync_updates_camera_on_settings_change()
        {
            var settings = new Settings();
            var cam = new Camera { aspect = 16f / 9f };
            var sync = new UnityCameraFovSync(settings, cam);
            sync.Apply();
            float fov94 = cam.fieldOfView;
            Assert.InRange(fov94, 61.5f, 62.5f);

            settings.Fov = 106;
            sync.Apply();
            Assert.True(cam.fieldOfView > fov94);
        }

        [Fact]
        public void MarkerCamera_flips_screen_Y_and_ObjectivesOverlay_renders_caption_and_distance()
        {
            var cam = new Camera
            {
                WorldToScreenPointHandler = _ => new Vector3(800f, 600f, 10f), // Unity Y=600 -> Godot Y=900-600=300
            };
            cam.transform.position = new Vector3(0f, 0f, 0f);
            cam.transform.forward = new Vector3(0f, 0f, 1f);

            var markerCam = new UnityMarkerCamera(cam);
            var targetTf = new Transform { position = new Vector3(0f, 0f, 15f) }; // Unity +Z=15 -> Core -Z=-15
            var goalTarget = new UnityGoalTarget(targetTf);

            Assert.True(goalTarget.IsValid);
            Assert.Equal(-15f, goalTarget.Position.Z);
            Assert.False(markerCam.IsBehind(goalTarget.Position));

            var objectives = new Objectives();
            objectives.Set(new Goal("Войдите в кабинет 203", goalTarget, cinematic: false));

            var view = new ObjectivesOverlayBehaviour
            {
                panelRoot = new GameObject(),
                panelRect = new RectTransform(),
                captionText = new Text(),
                markerRoot = new GameObject(),
                markerRect = new RectTransform(),
                markerDistanceText = new Text(),
            };

            view.Refresh(objectives, markerCam, 1600f, 900f, markerEnabled: true);
            Assert.True(view.panelRoot.activeSelf);
            Assert.Equal("Войдите в кабинет 203", view.captionText.text);
            Assert.Equal(-30f, view.panelRect.anchoredPosition.y);
            Assert.True(view.markerRoot.activeSelf);
            Assert.Equal("15 м", view.markerDistanceText.text);
            Assert.Equal(800f, view.markerRect.anchoredPosition.x);
            Assert.Equal(-300f, view.markerRect.anchoredPosition.y);
        }

        [Fact]
        public void CoreStateBehaviour_ticks_realtime_under_slowmo_freezes_on_pause_and_defers_retry()
        {
            var settings = new Settings();
            UnityCorePaths.ConfigureAndLoad(settings, _tempDir);
            var objectives = new Objectives();
            var route = new Route(objectives);
            var bridge = new FakeSnapshotBridge();
            var chWorld = new UnityChapterWorld(bridge);
            var chapter = new Chapter(chWorld);
            chapter.Setup(null, chapterLaunch: true);

            var menuUi = new UnityMenuUiBehaviour
            {
                titleRoot = new GameObject(),
                confirmRoot = new GameObject(),
                pauseRoot = new GameObject(),
                deathRoot = new GameObject(),
                endRoot = new GameObject(),
                optionsRoot = new GameObject(),
                summaryText = new Text(),
                statusText = new Text(),
                InGame = true,
            };
            var actions = new ActionState(settings);
            var gate = new TimeScaleGate(new FakeTimeScale());
            var menu = new MenuFlow(new PauseHost(menuUi, gate, new FakeCursor(), actions), settings);
            menuUi.Bind(chapter, objectives, menu);

            var input = new RouteInput
            {
                Mode = RouteMode.FreeRoam,
                Walking = true,
                Room = "203",
                PlayerPos = new Vec3(0f, 5.6f, 0f),
            };

            var behaviour = new CoreStateBehaviour();
            behaviour.Bind(settings, objectives, route, chapter, chWorld, menu, null, null, null, menuUi, () => input);

            // Точка маршрута -> сохранение слота
            route.OnFoot();
            Assert.True(chapter.HasPoint);

            // Замедление Q (timeScale = 0.25): 0.25 с игрового dt = 1.0 с реального времени главы
            behaviour.StepFrame(deltaTime: 0.25f, timeScale: 0.25f, 1600f, 900f);
            Assert.InRange(chapter.Stats.Seconds, 0.99, 1.01);

            // Пауза по Esc: часы главы стоят, цель скрыта, экран паузы показан
            Assert.True(menu.HandleKey(K.Escape, pressed: true, echo: false));
            Assert.True(menu.Paused);
            Assert.False(objectives.Visible);
            Assert.True(menuUi.pauseRoot.activeSelf);

            behaviour.StepFrame(deltaTime: 1.0f, timeScale: 0f, 1600f, 900f);
            Assert.InRange(chapter.Stats.Seconds, 0.99, 1.01);

            // Повтор с контрольной точки откладывается до следующего кадра (Defer -> FlushDeferred)
            menu.Retry();
            Assert.Equal(0, bridge.RestoreCount);
            Assert.Equal(1, chWorld.PendingDeferredCount);

            behaviour.StepFrame(deltaTime: 1f / 60f, timeScale: 1f, 1600f, 900f);
            Assert.Equal(1, bridge.RestoreCount);
            Assert.False(bridge.LastCold);
            Assert.False(chapter.Restoring);
        }

        [Fact]
        public void ChapterWorld_requests_async_scene_load_and_invokes_completion()
        {
            var bridge = new FakeSnapshotBridge();
            var loader = new FakeSceneLoader();
            var world = new UnityChapterWorld(bridge, sceneLoader: loader);

            bool completed = false;
            string requested = null;
            world.SceneLoadRequested += s => requested = s;

            world.RequestSceneLoad("SchoolScene", () => completed = true);
            Assert.Equal("SchoolScene", requested);
            Assert.Equal("SchoolScene", loader.LastScene);
            Assert.True(world.IsLoadingScene);
            Assert.InRange(world.SceneLoadProgress, 0.49f, 0.51f);
            Assert.False(completed);

            loader.Complete();
            Assert.False(world.IsLoadingScene);
            Assert.Equal(1f, world.SceneLoadProgress);
            Assert.True(completed);
        }

        [Fact]
        public void Corrupted_checkpoint_slot_and_pause_reentry_do_not_crash()
        {
            var settings = new Settings();
            UnityCorePaths.ConfigureAndLoad(settings, _tempDir);
            File.WriteAllText(CheckpointStore.SlotPath, "{ broken-json !!!");

            Assert.Null(CheckpointStore.Read());

            var bridge = new FakeSnapshotBridge();
            var chWorld = new UnityChapterWorld(bridge);
            var chapter = new Chapter(chWorld);
            chapter.Setup(null, chapterLaunch: true);

            var menuUi = new UnityMenuUiBehaviour
            {
                titleRoot = new GameObject(),
                confirmRoot = new GameObject(),
                pauseRoot = new GameObject(),
                deathRoot = new GameObject(),
                endRoot = new GameObject(),
                optionsRoot = new GameObject(),
                summaryText = new Text(),
                statusText = new Text(),
                InGame = true,
            };
            var actions = new ActionState(settings);
            var gate = new TimeScaleGate(new FakeTimeScale());
            var menu = new MenuFlow(new PauseHost(menuUi, gate, new FakeCursor(), actions), settings);
            menuUi.Bind(chapter, new Objectives(), menu);

            // Повторный вход/выход в паузу по Esc
            Assert.True(menu.HandleKey(K.Escape, pressed: true, echo: false));
            Assert.True(menu.Paused);
            Assert.True(menuUi.pauseRoot.activeSelf);

            Assert.True(menu.HandleKey(K.Escape, pressed: true, echo: false));
            Assert.False(menu.Paused);
            Assert.False(menuUi.pauseRoot.activeSelf);

            Assert.True(menu.HandleKey(K.Escape, pressed: true, echo: false));
            Assert.True(menu.Paused);
            Assert.True(menuUi.pauseRoot.activeSelf);
        }
    }
}
