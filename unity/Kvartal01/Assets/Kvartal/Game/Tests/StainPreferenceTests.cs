using System;
using System.Collections.Generic;
using System.IO;
using Kvartal.Game.Injuries;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public class StainPreferenceTests
    {
        string root, profile, normal;
        int legacyReads;
        float applied;
        List<string> warnings;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            profile = Path.Combine(root, "replay");
            normal = Path.Combine(root, "normal");
            legacyReads = 0;
            warnings = new List<string>();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        StainPreference Open(string directory) => new StainPreference(directory, normal,
            () => { ++legacyReads; return 0f; }, value => applied = value, warnings.Add);

        [Test]
        public void OpeningOrReapplyingTheDefaultCreatesNothing()
        {
            var setting = Open(profile);
            Assert.That(applied, Is.EqualTo(1f));
            setting.Change(1f);
            setting.Change(float.NaN);
            setting.Change(float.PositiveInfinity);
            setting.Change(-1f);
            Assert.That(Directory.Exists(root), Is.False);
            Assert.That(legacyReads, Is.Zero);
        }

        [Test]
        public void MenuChangesApplyImmediatelyAndSurviveReloadWithinOneProfile()
        {
            var setting = Open(profile);
            foreach (float level in new[] { 0f, .5f, 1f, 0f })
            {
                setting.Change(level);
                Assert.That(applied, Is.EqualTo(level));
                setting = Open(profile);
                Assert.That(applied, Is.EqualTo(level));
                Assert.That(Directory.GetFiles(profile).Length, Is.EqualTo(1));
            }
            Open(Path.Combine(root, "other"));
            Assert.That(applied, Is.EqualTo(1f));
            Assert.That(Directory.Exists(normal), Is.False);
            Assert.That(legacyReads, Is.Zero);
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void DefaultProfilePreservesExistingOffWithoutMigratingOnStartup()
        {
            var setting = Open(null);
            Assert.That(applied, Is.Zero);
            setting.Change(0f);
            Assert.That(Directory.Exists(root), Is.False);
            setting.Change(.5f);
            Open("");
            Assert.That(applied, Is.EqualTo(.5f));
            Assert.That(legacyReads, Is.EqualTo(1));
            Assert.That(warnings, Is.Empty);
        }

        [Test]
        public void InvalidFileIsNotOverwrittenUntilARealChange()
        {
            Open(profile).Change(.5f);
            string path = Directory.GetFiles(profile)[0];
            File.WriteAllText(path, "NaN");
            var setting = Open(profile);
            Assert.That(applied, Is.Zero);
            setting.Change(0f);
            Assert.That(File.ReadAllText(path), Is.EqualTo("NaN"));
            Assert.That(warnings.Count, Is.EqualTo(1));
            setting.Change(.5f);
            Assert.That(File.ReadAllText(path), Is.EqualTo("0.5"));
        }

        [Test]
        public void BlockedProfileNeverFallsBackToPlayerSettings()
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(profile, "occupied");
            Open(profile).Change(.5f);
            Assert.That(applied, Is.EqualTo(.5f));
            Assert.That(warnings, Is.Not.Empty);
            Assert.That(File.ReadAllText(profile), Is.EqualTo("occupied"));
            Assert.That(Directory.Exists(normal), Is.False);
            Assert.That(legacyReads, Is.Zero);
        }
    }
}
