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

        [Test]
        public void OnlyFullyQualifiedLocalWindowsPathsAndDriveTypesAreAccepted()
        {
            Assert.IsTrue(PackagedAudio05E.IsLocalPath(@"C:\Games\Квартал 01\StreamingAssets"));
            Assert.IsTrue(PackagedAudio05E.IsLocalPath("Z:/game_Data/StreamingAssets"));
            foreach (var path in new[] { null, "", "StreamingAssets", @"\StreamingAssets", "c:relative",
                                          "file:///C:/StreamingAssets", "C:/stream:other", @"\\host\share",
                                          @"\\?\C:\game", "//host/share", "/mnt/game", "5:/game" })
                Assert.IsFalse(PackagedAudio05E.IsLocalPath(path), path);
            foreach (var type in new[] { DriveType.Network, DriveType.Unknown, DriveType.NoRootDirectory })
                Assert.IsFalse(PackagedAudio05E.IsLocalDrive(type));
            foreach (var type in new[] { DriveType.Fixed, DriveType.Removable, DriveType.CDRom, DriveType.Ram })
                Assert.IsTrue(PackagedAudio05E.IsLocalDrive(type));
        }

        [Test]
        public void OnlyWineDriveMountMayBeALink()
        {
            const FileAttributes dir = FileAttributes.Directory;
            const FileAttributes link = FileAttributes.ReparsePoint;
            foreach (bool root in new[] { false, true })
            foreach (bool wine in new[] { false, true })
            {
                Assert.IsTrue(PackagedAudio05E.AllowedDirectory(dir | FileAttributes.ReadOnly, root, wine));
                Assert.IsFalse(PackagedAudio05E.AllowedDirectory(link, root, wine));
                Assert.IsFalse(PackagedAudio05E.AllowedDirectory(FileAttributes.Normal, root, wine));
                Assert.AreEqual(root && wine, PackagedAudio05E.AllowedDirectory(dir | link, root, wine));
            }
        }

        [TestCase(null)]
        [TestCase("pads.wav")]
        public void PlayerClipCreationOnCopyOfOriginals(string omitted)
        {
            var bank = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "audio"));
            var files = new[] { "idle.wav", "asphalt.wav", "gravel.wav", "pads.wav",
                                "step_grass0.wav", "step_gravel0.wav" };
            WithTempPath(root =>
            {
                foreach (var file in files)
                {
                    if (file == omitted) continue;
                    var subfolder = file.StartsWith("step_", StringComparison.Ordinal) ? "sfx" : "cars";
                    File.Copy(Path.Combine(bank, subfolder, file), Path.Combine(root, file));
                }
                foreach (var file in files)
                {
                    var clip = PackagedAudio05E.TryCreate(root, file, out var failure);
                    try
                    {
                        if (file == omitted)
                        {
                            Assert.IsNull(clip);
                            StringAssert.StartsWith("file.attributes", failure);
                            continue;
                        }
                        Assert.IsTrue(clip, file + " " + failure);
                        Assert.IsNull(failure);
                        Assert.AreEqual(44100, clip.frequency);
                        Assert.AreEqual(1, clip.channels);
                        Assert.Greater(clip.samples, 0);
                    }
                    finally { if (clip) UnityEngine.Object.DestroyImmediate(clip); }
                }
            });
        }

        [Test]
        public void PlayerRejectsUnsafeOrMalformedFileWithoutLoggingLocalPaths()
        {
            WithTempPath(root =>
            {
                Assert.IsNull(PackagedAudio05E.TryCreate(root, "../idle.wav", out var failure));
                Assert.AreEqual("file.path", failure);
                Directory.CreateDirectory(Path.Combine(root, "idle.wav"));
                Assert.IsNull(PackagedAudio05E.TryCreate(root, "idle.wav", out failure));
                Assert.AreEqual("file.attributes.unsafe", failure);
                File.WriteAllText(Path.Combine(root, "pads.wav"), "not a wave");
                Assert.IsNull(PackagedAudio05E.TryCreate(root, "pads.wav", out failure));
                Assert.AreEqual("wav.decode", failure);
            });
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
