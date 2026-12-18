using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Kvartal.DemoAudio.Tests
{
    public sealed class DemoAudioPresetImport
    {
        const string Folder = "Assets/Kvartal/DemoAudio/Presets/";
        [Test]
        public void DefaultProfileLoadsAndUsesThreeDistinctMixerReturns()
        {
            var p = AssetDatabase.LoadAssetAtPath<DemoAudioProfile>("Assets/Kvartal/DemoAudio/Resources/Kvartal/DemoAudio/CourtyardPreview.asset");
            var m = AssetDatabase.LoadAssetAtPath<AudioMixer>(Folder + "DemoAudio.mixer");
            Assert.IsNotNull(p); Assert.IsNotNull(m);
            foreach (var group in new[] {p.ambienceGroup, p.footstepsGroup, p.vehicleGroup})
            {
                Assert.IsNotNull(group); Assert.AreSame(m, group.audioMixer);
            }
            Assert.AreEqual("Ambience", p.ambienceGroup.name);
            Assert.AreEqual("Footsteps", p.footstepsGroup.name);
            Assert.AreEqual("Vehicle", p.vehicleGroup.name);
            Assert.IsTrue(p.previewWhenMissing);
        }
        [Test]
        public void CourtyardSelectsTheLocalEditorProfileOnlyWhenPresent()
        {
            var local = AssetDatabase.LoadAssetAtPath<DemoAudioProfile>(DemoAudioProfile.LocalEditorPath);
            var preview = Resources.Load<DemoAudioProfile>(DemoAudioProfile.PreviewResourceKey);
            Assert.IsNotNull(preview);
            Assert.AreSame(local ? local : preview, DemoAudioProfile.LoadCourtyard());
            Assert.IsFalse(DemoAudioProfile.LocalEditorPath.Contains("/Resources/"));
        }
    }
}
