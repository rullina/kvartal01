using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Story.Cutscenes.UnityAdapters;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Xunit;

namespace Kvartal.Story.Cutscenes.Tests
{
    /// <summary>Test U-80 / U-13 Unity adapters against minimal UnityEngine / uGUI / InputSystem stubs.</summary>
    [Collection("story-unity-statics")]
    public class StoryAdapterTests
    {
        sealed class FakeBridge : IStorySceneBridge
        {
            public int LockCount;
            public int RestoreCount;
            public object LastRestored;

            public object CaptureAndLockWorld()
            {
                LockCount++;
                return "world-snap-" + LockCount;
            }

            public void RestoreWorld(object worldSnapshot)
            {
                RestoreCount++;
                LastRestored = worldSnapshot;
            }
        }

        readonly Camera _playerCam;
        readonly Camera _storyCam;
        readonly FakeBridge _bridge;
        readonly AudioSource _voiceSource;
        readonly Dictionary<string, AudioClip> _voiceClips;
        readonly Dictionary<string, AudioClip> _sfxClips;
        readonly List<AudioSource> _spawnedSfx;
        readonly SpeechService _speech;
        readonly Timeline _timeline;
        readonly Keyboard _kb;

        public StoryAdapterTests()
        {
            Time.timeScale = 1f;
            Time.deltaTime = 1f / 60f;
            Time.fixedDeltaTime = 1f / 60f;
            Screen.width = 1280;
            Screen.height = 900;

            _playerCam = new Camera { nearClipPlane = 0.08f, farClipPlane = 800f, fieldOfView = 72f, enabled = true };
            _playerCam.transform.position = new Vector3(1f, 2f, 3f);
            Camera.main = _playerCam;
            _storyCam = new Camera();
            _bridge = new FakeBridge();

            _voiceSource = new AudioSource();
            _voiceClips = new Dictionary<string, AudioClip>();
            _sfxClips = new Dictionary<string, AudioClip>();
            _spawnedSfx = new List<AudioSource>();

            var host = new UnityTimelineHost(_storyCam, _playerCam, _bridge);
            var voice = new UnityVoiceOutput(_voiceSource, _voiceClips);
            var sfx = new UnityStorySfx(
                key => _sfxClips.TryGetValue(key, out AudioClip c) ? c : null,
                () => { var src = new AudioSource(); _spawnedSfx.Add(src); return src; });

            _speech = new SpeechService(voice);
            _timeline = new Timeline(host, sfx, _speech);
            _kb = new Keyboard();
            Keyboard.current = _kb;
        }

        KeyControl AddKey(Key k, bool pressed = false, bool released = false)
        {
            var ctrl = new KeyControl { keyCode = k, wasPressedThisFrame = pressed, wasReleasedThisFrame = released };
            _kb.allKeys.Add(ctrl);
            return ctrl;
        }

        [Fact]
        public void Host_switches_cameras_flips_Z_axis_and_restores_world_on_end()
        {
            _timeline.At(0f, () => _timeline.Frame(new Vec3(1f, 2f, -10f), new Vec3(4f, 1.5f, 6f), 55f));

            bool ended = false;
            _timeline.Play("intro", 1f, () => ended = true);

            Assert.True(_storyCam.enabled);
            Assert.False(_playerCam.enabled);
            Assert.Equal(0.08f, _storyCam.nearClipPlane);
            Assert.Equal(800f, _storyCam.farClipPlane);
            Assert.Equal(1, _bridge.LockCount);

            // Godot (1, 2, -10) -> Unity (1, 2, +10), focus (4, 1.5, 6) -> (4, 1.5, -6)
            Assert.Equal(1f, _storyCam.transform.position.x);
            Assert.Equal(2f, _storyCam.transform.position.y);
            Assert.Equal(10f, _storyCam.transform.position.z);
            Assert.True(_storyCam.transform.HasLookedAt);
            Assert.Equal(4f, _storyCam.transform.LastLookAtTarget.x);
            Assert.Equal(1.5f, _storyCam.transform.LastLookAtTarget.y);
            Assert.Equal(-6f, _storyCam.transform.LastLookAtTarget.z);
            Assert.Equal(55f, _storyCam.fieldOfView);

            _timeline.Tick(1f);

            Assert.True(ended);
            Assert.False(_storyCam.enabled);
            Assert.True(_playerCam.enabled);
            Assert.Equal(1, _bridge.RestoreCount);
            Assert.Equal("world-snap-1", _bridge.LastRestored);
        }

        [Fact]
        public void Voice_missing_clip_returns_null_without_synthesis_and_subtitles_still_show()
        {
            // Owner rule — without a voice recording, never synthesize speech. Subtitles remain mandatory.
            float len = _speech.Say("roll_1", "Let's go, keep moving.", 0f);

            Assert.Equal(0, _voiceSource.PlayCount);
            Assert.True(len > 1f);
            Assert.True(_timeline.Overlay.HasSubtitle);
            Assert.Equal("Yarik", _timeline.Overlay.Speaker);
            Assert.Equal("Let's go, keep moving.", _timeline.Overlay.Text);
        }

        [Fact]
        public void Voice_existing_clip_plays_yarik_prefixed_key_and_extends_duration()
        {
            _voiceClips["yarik_roll_1"] = new AudioClip { name = "yarik_roll_1", length = 4.5f };

            float len = _speech.Say("roll_1", "Open the door.", 2.0f);

            Assert.Equal(1, _voiceSource.PlayCount);
            Assert.Equal(4.5f, len);
            Assert.Equal("yarik_roll_1", _voiceSource.clip.name);
            Assert.Equal(0f, _voiceSource.spatialBlend);
            Assert.Equal("Open the door.", _timeline.Overlay.Text);
        }

        [Fact]
        public void Story_sfx_converts_db_and_3d_z_axis_and_stops_only_on_skip()
        {
            _sfxClips["door_slam"] = new AudioClip { name = "door_slam", length = 1.2f };
            _timeline.Sound(0f, "door_slam", -6f, new Vec3(2f, 3f, -5f));

            _timeline.Play("scene_sfx", 2f, () => { });

            Assert.Single(_spawnedSfx);
            AudioSource src = _spawnedSfx[0];
            Assert.Equal(1, src.PlayCount);
            Assert.Equal(1f, src.spatialBlend);
            Assert.Equal(5f, src.transform.position.z);
            Assert.InRange(src.volume, 0.49f, 0.51f); // -6 dB ~= 0.501
            Assert.Equal(0, src.StopCount);

            _timeline.Skip();
            Assert.Equal(1, src.StopCount);
        }

        [Fact]
        public void Story_sfx_is_not_stopped_on_natural_timeline_end()
        {
            _sfxClips["echo"] = new AudioClip { name = "echo", length = 3f };
            _timeline.Sound(0f, "echo", 0f, null);

            _timeline.Play("natural", 0.5f, () => { });
            _timeline.Tick(0.5f);

            Assert.Single(_spawnedSfx);
            Assert.Equal(0f, _spawnedSfx[0].spatialBlend);
            Assert.Equal(1f, _spawnedSfx[0].volume);
            Assert.Equal(0, _spawnedSfx[0].StopCount);
        }

        [Fact]
        public void Story_sfx_reuses_source_without_looping_or_stopping_the_next_clip()
        {
            var audio = new AudioSource();
            var clip = new AudioClip();
            int returns = 0;
            ISfxService sfx = new UnityStorySfx(_ => clip, () => audio, _ => returns++);
            ISoundHandle first = sfx.Play("loop", loop: true);
            Assert.True(audio.loop);
            Assert.True(first.IsPlaying);

            first.VolumeDb = -6f;
            Assert.InRange(audio.volume, 0.49f, 0.51f);
            Assert.InRange(first.VolumeDb, -6.01f, -5.99f);
            first.Stop();

            ISoundHandle second = sfx.PlayAt("once", Vec3.Zero);
            Assert.False(audio.loop);
            first.Stop();
            Assert.False(first.IsPlaying);
            Assert.True(second.IsPlaying);
            Assert.Equal(1, returns);
        }

        [Fact]
        public void Input_poller_drives_skip_hold_and_interact_prompt()
        {
            int interacted = 0;
            bool skipped = false;
            _timeline.Finished += (_, s) => skipped = s;
            _timeline.At(0f, () => _timeline.Prompt("E — open", () => interacted++));
            _timeline.Play("door", 10f, () => { });

            var poller = new StoryInputPoller(_timeline);

            AddKey(Key.E, pressed: true);
            Assert.True(poller.Poll(_kb));
            Assert.Equal(1, interacted);

            // Hold Space for 0.85 s to skip.
            _kb.allKeys.Clear();
            AddKey(Key.Space, pressed: true);
            Assert.True(poller.Poll(_kb));
            _timeline.Tick(0.85f, timeScale: 1f);

            Assert.False(_timeline.Active);
            Assert.True(skipped);
        }

        [Fact]
        public void Input_poller_routes_keys_to_choice_panel_before_timeline()
        {
            var choice = new ChoicePanelState();
            choice.Show(rollcall: true);
            _timeline.Play("bg", 10f, () => { });
            var poller = new StoryInputPoller(_timeline, choice);

            AddKey(Key.Enter, pressed: true);
            Assert.True(poller.Poll(_kb));
            Assert.True(choice.Checked);
            Assert.False(_timeline.Overlay.Skip.Counting);
        }

        [Fact]
        public void Overlay_behaviour_applies_letterbox_skip_subtitle_prompt_and_objective()
        {
            var view = new StoryOverlayBehaviour
            {
                topLetterbox = new RectTransform(),
                bottomLetterbox = new RectTransform(),
                skipRoot = new GameObject(),
                skipLabel = new Text(),
                skipFillBar = new Image(),
                objectiveRoot = new GameObject(),
                objectiveText = new Text(),
                promptRoot = new GameObject(),
                promptText = new Text(),
                subtitleRoot = new GameObject(),
                speakerText = new Text(),
                subtitleText = new Text(),
            };

            // Outside cutscenes, show objectives and subtitles. Hide bars and skip.
            _timeline.Overlay.Objective = "Enter the school";
            _speech.Say("missing_clip", "Keep up.", 3f);

            OverlayRenderState outside = view.Refresh(_timeline.Overlay, 1280f, 900f);
            Assert.False(outside.ShowLetterbox);
            Assert.False(view.skipRoot.activeSelf);
            Assert.True(view.objectiveRoot.activeSelf);
            Assert.Equal("OBJECTIVE   /   Enter the school", view.objectiveText.text);
            Assert.True(view.subtitleRoot.activeSelf);
            Assert.Equal("YARIK", view.speakerText.text);
            Assert.Equal("Keep up.", view.subtitleText.text);

            // During cutscenes, show bars, skip and prompt. Hide objectives.
            _timeline.At(0f, () => _timeline.Prompt("E — hatch", () => { }));
            _timeline.Play("cutscene", 5f, () => { });
            _timeline.HandleKey(StoryKey.Space, true, false);
            _timeline.Tick(0.425f, 1f);

            OverlayRenderState inside = view.Refresh(_timeline.Overlay, 1280f, 900f);
            Assert.True(inside.ShowLetterbox);
            Assert.True(view.topLetterbox.gameObject.activeSelf);
            Assert.True(view.skipRoot.activeSelf);
            Assert.InRange(view.skipFillBar.fillAmount, 0.49f, 0.51f);
            Assert.False(view.objectiveRoot.activeSelf);
            Assert.True(view.promptRoot.activeSelf);
            Assert.Equal("E — hatch", view.promptText.text);
        }

        [Fact]
        public void Director_and_choice_behaviour_drive_single_tick_without_double_stepping()
        {
            var choice = new ChoicePanelState();
            int confirmed = 0;
            choice.Confirmed += () => confirmed++;

            var choiceView = new ChoicePanelBehaviour
            {
                panelRoot = new GameObject(),
                titleText = new Text(),
                confirmToggle = new Toggle(),
                optionLabel = new Text(),
            };
            var director = new StoryDirectorBehaviour();
            director.Bind(_timeline, choice, null, choiceView);

            Assert.False(choiceView.tickInUpdate);

            choice.Show(rollcall: false);
            choiceView.SyncView();
            Assert.Equal("YARIK", choiceView.titleText.text);
            Assert.Equal("KILL THEM ALL", choiceView.optionLabel.text);
            Assert.True(choiceView.panelRoot.activeSelf);

            // User clicked a uGUI Toggle.
            choiceView.confirmToggle.isOn = true;
            Assert.True(choice.PendingConfirm);

            // Still unconfirmed after 0.20 s.
            director.StepFrame(0.20f, _kb, 1280f, 900f);
            Assert.Equal(0, confirmed);

            // Confirm and hide after another 0.08 s.
            director.StepFrame(0.08f, _kb, 1280f, 900f);
            Assert.Equal(1, confirmed);
            Assert.False(choiceView.panelRoot.activeSelf);
        }
    }
}
