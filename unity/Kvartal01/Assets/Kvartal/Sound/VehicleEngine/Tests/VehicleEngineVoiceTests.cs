using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kvartal.Sound.VehicleEngine.Tests
{
    public sealed class VehicleEngineVoiceTests
    {
        [Test]
        public void OutputUsesMonoBankAndOnlyOwnedLoops()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var bank = VehicleEngineVoice.RequiredClips
                .Select(name => AudioClip.Create(name, 64, 1, 44100, false)).ToArray();
            var stereo = AudioClip.Create(bank[0].name, 64, 2, 44100, false);
            GameObject go = null;
            try
            {
                go = EditorUtility.CreateGameObjectWithHideFlags("Engine adapter test",
                    HideFlags.HideAndDontSave, typeof(VehicleEngineVoice), typeof(AudioSource));
                SceneManager.MoveGameObjectToScene(go, scene);
                var voice = go.GetComponent<VehicleEngineVoice>();
                var unrelated = go.GetComponent<AudioSource>();
                unrelated.volume = .37f;
                var invalid = (AudioClip[])bank.Clone();
                invalid[0] = stereo;
                Assert.Throws<ArgumentException>(() => voice.Configure(invalid));
                voice.Tick(true, 870, 0, 0, 0, .5);
                Assert.That(go.transform.childCount, Is.Zero, "No usable bank: no extra audio sources.");

                voice.Configure(bank);
                voice.Tick(true, 870, 0, 0, 0, .5);
                var sources = go.GetComponentsInChildren<AudioSource>().Where(source => source != unrelated).ToArray();
                Assert.That(sources.Length, Is.EqualTo(7));
                Assert.That(sources.All(source => source.loop && !source.playOnAwake && source.spatialBlend == 1), Is.True);
                var idle = sources.Single(source => source.clip.name == "idle");
                Assert.That(idle.transform.localPosition, Is.EqualTo(new Vector3(0f, .72f, 1.19f)));
                float outside = idle.volume;
                Assert.That(outside, Is.GreaterThan(0f));

                voice.Tick(true, 870, 0, 0, 1, .5);
                Assert.That(idle.volume, Is.LessThan(outside));
                Assert.That(idle.GetComponent<AudioLowPassFilter>().enabled, Is.True);
                voice.Tick(true, 4300, 1, 0, 0, .5);
                Assert.That(go.GetComponentsInChildren<AudioSource>().Length, Is.EqualTo(8));
                var power = sources.Single(source => source.clip.name == "power");
                Assert.That(power.volume, Is.GreaterThan(idle.volume));
                Assert.That(sources.All(source => source.pitch >= .62f && source.pitch <= 1.65f), Is.True);

                voice.Tick(true, 4300, 0, 0, 0, .5);
                Assert.That(sources.Single(source => source.clip.name == "overrun").volume, Is.GreaterThan(power.volume));
                voice.Tick(false, 0, 0, 0, 0, .5);
                Assert.That(sources.All(source => source.volume == 0f && !source.isPlaying), Is.True);
                Assert.That(unrelated.volume, Is.EqualTo(.37f));
            }
            finally
            {
                if (go) Object.DestroyImmediate(go);
                EditorSceneManager.ClosePreviewScene(scene);
                foreach (var clip in bank) Object.DestroyImmediate(clip);
                Object.DestroyImmediate(stereo);
            }
        }
    }
}
