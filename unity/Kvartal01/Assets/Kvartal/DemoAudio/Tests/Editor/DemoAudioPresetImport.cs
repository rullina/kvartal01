using System.IO;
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
        public void PackagedWavDecodesSignedMonoAndRejectsMalformedHeaders()
        {
            byte[] bytes;
            using (var buffer = new MemoryStream())
            {
                using (var w = new BinaryWriter(buffer, System.Text.Encoding.UTF8, true))
                {
                    w.Write(0x46464952u); w.Write(42u); w.Write(0x45564157u);
                    w.Write(0x20746D66u); w.Write(16u);
                    w.Write((ushort)1); w.Write((ushort)1);
                    w.Write(44100u); w.Write(88200u);
                    w.Write((ushort)2); w.Write((ushort)16);
                    w.Write(0x61746164u); w.Write(6u);
                    w.Write(short.MinValue); w.Write((short)0); w.Write(short.MaxValue);
                }
                bytes = buffer.ToArray();
            }
            using (var good = new MemoryStream(bytes))
            {
                Assert.IsTrue(PackagedAudio05E.TryDecode(good, out int rate, out float[] pcm));
                Assert.AreEqual(44100, rate);
                CollectionAssert.AreEqual(new[] { -1f, 0f, 32767f / 32768f }, pcm);
            }
            using (var truncated = new MemoryStream(bytes, 0, bytes.Length - 1))
                Assert.IsFalse(PackagedAudio05E.TryDecode(truncated, out _, out _));

            bytes[22] = 2;
            using (var stereo = new MemoryStream(bytes))
                Assert.IsFalse(PackagedAudio05E.TryDecode(stereo, out _, out _));
            using (var oversized = new MemoryStream(new byte[PackagedAudio05E.MaxFileBytes + 1]))
                Assert.IsFalse(PackagedAudio05E.TryDecode(oversized, out _, out _));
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
