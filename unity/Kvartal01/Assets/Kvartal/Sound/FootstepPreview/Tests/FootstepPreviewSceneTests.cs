#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Kvartal.Core.Player.Adapter;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Kvartal.Sound.FootstepPreview.Tests
{
    public sealed class FootstepPreviewSceneTests
    {
        const string StartSceneKey = "Kvartal.Sound.FootstepPreview.Tests.StartScene";
        const string ScenePath = "Assets/Kvartal/Sound/FootstepPreview/Generated/FootstepPreview.unity";
        const string Menu = "Kvartal/Audio/Open footstep test scene";

        [UnityTest]
        public IEnumerator MenuTrackRoutesFootstepsToItsAudioSource()
        {
            if (!Application.isBatchMode) Assert.Ignore("The menu replaces open scenes. Run in a batch editor.");

            SessionState.SetBool(StartSceneKey + ".Own", true);
            SessionState.SetString(StartSceneKey,
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Assert.That(EditorApplication.ExecuteMenuItem(Menu), Is.True);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ScenePath));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);

            yield return new EnterPlayMode();
            yield return WalkTrack();
            yield return new ExitPlayMode();
        }

        static IEnumerator WalkTrack()
        {
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(ScenePath));
            var preview = Object.FindFirstObjectByType<FootstepPreviewPlayer>();
            Assert.That(preview, Is.Not.Null);
            var player = preview.GetComponent<PlayerAdapter>();
            var steps = preview.GetComponent<PlayerFootsteps>();
            var audio = preview.GetComponent<AudioSource>();
            Assert.That(player.InputSource, Is.SameAs(preview));
            Assert.That(audio, Is.Not.Null);
            Assert.That(audio.playOnAwake, Is.False);
            Assert.That(player.cam.GetComponent<AudioListener>().enabled, Is.True);
            var binding = new SerializedObject(preview);
            Assert.That(binding.FindProperty("source").objectReferenceValue, Is.SameAs(audio));
            var bank = binding.FindProperty("clips");
            Assert.That(bank.arraySize, Is.EqualTo(12));
            var clips = new Dictionary<string, AudioClip>();
            for (int i = 0; i < bank.arraySize; i++)
            {
                var clip = bank.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
                Assert.That(clip, Is.Not.Null);
                clips.Add(clip.name, clip);
            }

            var play = steps.LocalFootstepOutput;
            Assert.That(play, Is.Not.Null);
            Assert.That(play.Target, Is.SameAs(preview));
            var overlay = typeof(FootstepPreviewPlayer).GetField("last", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(overlay, Is.Not.Null);
            var counts = new Dictionary<string, int> { ["grass"] = 0, ["metal"] = 0, ["gravel"] = 0 };
            var keys = new HashSet<string>();
            int requests = 0;
            bool sourcePlayed = false;
            steps.LocalFootstepOutput = (key, db) =>
            {
                string surface = steps.GroundKind();
                Assert.That(counts.ContainsKey(surface), Is.True, surface);
                Assert.That(key, Does.Match("^step_" + surface + "[0-3]$"));
                Assert.That(clips.ContainsKey(key), Is.True, key);
                play(key, db);
                Assert.That((string)overlay.GetValue(preview), Does.StartWith(key + " ("));
                sourcePlayed |= audio.isPlaying;
                counts[surface]++;
                keys.Add(key);
                requests++;
            };

            var input = new WalkInput();
            player.InputSource = input;
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(requests, Is.Zero, "Standing at the start");

            input.Forward = true;
            float deadline = Time.realtimeSinceStartup + 15f;
            while (player.transform.position.z < 16f && Time.realtimeSinceStartup < deadline)
                yield return null;
            input.Forward = false;
            Assert.That(player.transform.position.z, Is.GreaterThanOrEqualTo(16f), "The player did not cross the track.");
            foreach (var entry in counts)
                Assert.That(entry.Value, Is.GreaterThan(0), entry.Key);

            yield return new WaitForSecondsRealtime(.5f);
            int afterStopping = requests;
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(requests, Is.EqualTo(afterStopping), "Standing after the walk");
            TestContext.WriteLine($"I-20 grass={counts["grass"]} metal={counts["metal"]} gravel={counts["gravel"]}; " +
                $"clips={string.Join(", ", keys)}; AudioSource.isPlaying observed={sourcePlayed}; no requests while standing.");
        }

        [UnityTearDown]
        public IEnumerator RestoreEditorState()
        {
            if (!SessionState.GetBool(StartSceneKey + ".Own", false)) yield break;
            if (Application.isPlaying) yield return new ExitPlayMode();

            string prior = SessionState.GetString(StartSceneKey, "");
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(prior)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(prior);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.EraseString(StartSceneKey);
            SessionState.EraseBool(StartSceneKey + ".Own");
        }

        sealed class WalkInput : IPlayerInputSource
        {
            public bool Forward { get; set; }
            public bool Back => false;
            public bool Left => false;
            public bool Right => false;
            public bool Run => false;
            public bool Crouch => false;
            public bool Jump => false;
            public bool Aim => false;
            public bool ToggleProneDown => false;
            public bool LookLeft => false;
            public bool LookRight => false;
            public bool LookUp => false;
            public bool LookDown => false;
            public void MouseDelta(out float x, out float y) => x = y = 0f;
        }
    }
}
#endif
