using System;
using System.IO;
using System.Text;
using Kvartal.DemoAudio.Editor;
using NUnit.Framework;
using UnityEditor.Build;
using UnityEngine;

namespace Kvartal.DemoAudio.Tests
{
    public sealed class Win64BuildInputsTests
    {
        const string Courtyard = "Assets/Kvartal/Vehicles/NivaPilot/Generated/CourtyardNiva.unity";
        const string WrongScene = "Assets/Other/CourtyardNiva.unity";

        [Test]
        public void OnlyTheCanonicalCourtyardSceneIsAccepted()
        {
            Assert.IsTrue(CourtyardWin64Wavs.IncludesCourtyard(new[] { WrongScene, Courtyard }, ""));
            Assert.IsFalse(CourtyardWin64Wavs.IncludesCourtyard(new[] { WrongScene }, Courtyard));
            Assert.IsTrue(CourtyardWin64Wavs.IncludesCourtyard(Array.Empty<string>(), Courtyard));
            Assert.IsFalse(CourtyardWin64Wavs.IncludesCourtyard(Array.Empty<string>(), WrongScene));
            Assert.IsFalse(CourtyardWin64Wavs.IncludesCourtyard(null, ""));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReservedChildNameConflictsRegardlessOfCase(bool directory)
        {
            WithTempPath(root =>
            {
                string streaming = Path.Combine(root, "StreamingAssets");
                Directory.CreateDirectory(streaming);
                string child = Path.Combine(streaming, "kVaRtAl05e");
                if (directory) Directory.CreateDirectory(child);
                else File.WriteAllText(child, "leave me");

                var error = Assert.Throws<BuildFailedException>(
                    () => CourtyardWin64Wavs.RequireFreePackagePath(streaming));
                Assert.That(error.Message, Does.Contain("kVaRtAl05e"));
                if (directory) Assert.IsTrue(Directory.Exists(child));
                else Assert.AreEqual("leave me", File.ReadAllText(child));
            });
        }

        [Test]
        public void NoCollisionForMissingParentOrNestedNameButFileParentFails()
        {
            WithTempPath(root =>
            {
                string streaming = Path.Combine(root, "StreamingAssets");
                Assert.DoesNotThrow(() => CourtyardWin64Wavs.RequireFreePackagePath(streaming));
                File.WriteAllText(streaming, "not a directory");
                Assert.Throws<BuildFailedException>(() => CourtyardWin64Wavs.RequireFreePackagePath(streaming));
                File.Delete(streaming);
                Directory.CreateDirectory(Path.Combine(streaming, "Other", "Kvartal05E"));
                Assert.DoesNotThrow(() => CourtyardWin64Wavs.RequireFreePackagePath(streaming));
            });
        }

        [Test]
        public void ApprovedNoticeAcceptsLfAndCrLfButNotAbsentOrChangedText()
        {
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
            string approved = File.ReadAllText(Path.Combine(repo, "credits/demo-audio-05-win64-NOTICE.txt"),
                new UTF8Encoding(false, true)).Replace("\r\n", "\n");
            WithTempPath(root =>
            {
                string target = Path.Combine(root, "NOTICE.txt");
                Assert.Catch<IOException>(() => CourtyardWin64Wavs.CheckApprovedNotice(target));
                var utf8 = new UTF8Encoding(false, true);
                File.WriteAllText(target, "draft", utf8);
                Assert.Throws<InvalidDataException>(() => CourtyardWin64Wavs.CheckApprovedNotice(target));
                File.WriteAllText(target, approved + "different", utf8);
                Assert.Throws<InvalidDataException>(() => CourtyardWin64Wavs.CheckApprovedNotice(target));
                File.WriteAllText(target, approved, utf8);
                Assert.DoesNotThrow(() => CourtyardWin64Wavs.CheckApprovedNotice(target));
                File.WriteAllText(target, approved.Replace("\n", "\r\n"), utf8);
                Assert.DoesNotThrow(() => CourtyardWin64Wavs.CheckApprovedNotice(target));
                File.WriteAllBytes(target, new byte[] { 0xFF });
                Assert.Throws<InvalidDataException>(() => CourtyardWin64Wavs.CheckApprovedNotice(target));
            });
        }

        static void WithTempPath(Action<string> run)
        {
            string root = Path.Combine(Path.GetTempPath(), "05e-build-inputs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try { run(root); }
            finally { Directory.Delete(root, true); }
        }
    }
}
