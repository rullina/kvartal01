using System;
using System.IO;
using System.Linq;
using Kvartal.DemoAudio.Editor;
using NUnit.Framework;
using UnityEditor.Build;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.DemoAudio.Tests
{
    public sealed class CombatRecordingTests
    {
        static string Repository => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        [Test]
        public void VerifiedBankRendersSevenCuesAndKeepsGlassDebrisInOneClip()
        {
            CourtyardWin64Wavs.CheckApprovedNotice(Path.Combine(Repository, CombatWin64Wavs.Notice),
                CombatWin64Wavs.NoticeSha);
            Assert.AreEqual(5, CombatRecordingBank.Sources.Length);
            foreach (var file in CombatRecordingBank.Sources)
                CourtyardWin64Wavs.CheckOriginal(Path.Combine(Repository, file.Path), file.Sha256);

            foreach (var cue in new[] { CombatCue.Mechanism, CombatCue.MagOut, CombatCue.MagIn,
                CombatCue.Slide, CombatCue.Reload, CombatCue.Metal, CombatCue.Glass })
            {
                Assert.IsTrue(CombatRecordingBank.TryRender(cue, Repository, false, out var pcm), cue.ToString());
                Assert.That(pcm.Max(v => Math.Abs(v)), Is.EqualTo(.88f).Within(.0001f));
                Assert.AreEqual(0f, pcm[0]);
                Assert.AreEqual(0f, pcm[pcm.Length - 1]);
                if (cue == CombatCue.Glass)
                {
                    Assert.Greater(pcm.Take(441).Max(v => Math.Abs(v)), .7f);
                    Assert.Greater(pcm.Skip(22050).Max(v => Math.Abs(v)), .1f);
                    Assert.Less(pcm.Skip(52920).Max(v => Math.Abs(v)), .01f);
                }
                var clip = CombatRecordings.Load(cue);
                try
                {
                    Assert.IsTrue(clip, cue.ToString());
                    Assert.AreEqual(pcm.Length, clip.samples);
                    Assert.AreEqual(1, clip.channels);
                    Assert.AreEqual(CombatRecordingBank.Rate, clip.frequency);
                }
                finally { if (clip) Object.DestroyImmediate(clip); }
            }
        }

        [Test]
        public void FlatPackageChecksHashesAndFallsBackOnlyForDependentCues()
        {
            string root = Path.Combine(Path.GetTempPath(), "05e2-bank-" + Guid.NewGuid().ToString("N"));
            string folder = Path.Combine(root, CombatRecordingBank.Folder.ToLowerInvariant());
            Directory.CreateDirectory(folder);
            try
            {
                Assert.Throws<BuildFailedException>(() =>
                    CourtyardWin64Wavs.RequireFreePackagePath(root, CombatRecordingBank.Folder));
                foreach (var file in CombatRecordingBank.Sources)
                    File.Copy(Path.Combine(Repository, file.Path), Path.Combine(folder, Path.GetFileName(file.Path)));
                Assert.IsTrue(CombatRecordingBank.TryRender(CombatCue.Metal, folder, true, out var packed));
                Assert.IsTrue(CombatRecordingBank.TryRender(CombatCue.Metal, Repository, false, out var editor));
                Assert.IsTrue(packed.SequenceEqual(editor));

                File.Delete(Path.Combine(folder, "dent.wav"));
                Assert.IsFalse(CombatRecordingBank.TryRender(CombatCue.Metal, folder, true, out _));
                File.Copy(Path.Combine(folder, "shift.wav"), Path.Combine(folder, "select.wav"), true);
                Assert.IsFalse(CombatRecordingBank.TryRender(CombatCue.Reload, folder, true, out _));
                Assert.IsTrue(CombatRecordingBank.TryRender(CombatCue.MagIn, folder, true, out _));
                Assert.IsTrue(CombatRecordingBank.TryRender(CombatCue.Glass, folder, true, out _));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
