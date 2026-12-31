using System;
using System.IO;
using Kvartal.Contracts;
using NUnit.Framework;

namespace Kvartal.Game.Tests
{
    public sealed class ReplayWindowTests
    {
        [Test]
        public void OnlyDedicatedPhasesWithMatchingProfilesCanUseVirtualFocus()
        {
            Assert.IsFalse(ReplayWindow.Virtual, "Editor must use actual focus");
            const string flag = "-kvGameReplay";
            string folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            var play = new[] { flag, "play" };
            var resume = new[] { flag, "resume" };
            Assert.IsFalse(ReplayWindow.ValidRequest(play, folder));
            Directory.CreateDirectory(folder);
            string save = Path.Combine(folder, "courtyard.mission");
            try
            {
                Assert.IsFalse(ReplayWindow.ValidRequest(null, folder));
                Assert.IsFalse(ReplayWindow.ValidRequest(Array.Empty<string>(), folder));
                Assert.IsFalse(ReplayWindow.ValidRequest(new[] { flag }, folder));
                Assert.IsFalse(ReplayWindow.ValidRequest(new[] { flag, "PLAY" }, folder));
                Assert.IsFalse(ReplayWindow.ValidRequest(play, Path.GetTempPath()));
                Assert.IsFalse(ReplayWindow.ValidRequest(play, Path.GetFileName(folder)));
                foreach (string other in new[] { flag, "-nivaCheck", "-kvYarikCheck", "-kvBench",
                    "-kvTavda", "-kvTavdaReplay", "-kvCombatProof", "-kvVehicleProof", "-kvWildlifeProof" })
                    Assert.IsFalse(ReplayWindow.ValidRequest(new[] { flag, "play", other }, folder), other);
                Assert.IsTrue(ReplayWindow.ValidRequest(play, folder));
                Assert.IsFalse(ReplayWindow.ValidRequest(resume, folder));
                File.WriteAllText(save, "fixture");
                Assert.IsFalse(ReplayWindow.ValidRequest(play, folder));
                Assert.IsTrue(ReplayWindow.ValidRequest(resume, folder));
                File.WriteAllText(save + ".bak", "fixture");
                Assert.IsFalse(ReplayWindow.ValidRequest(resume, folder));
            }
            finally
            {
                File.Delete(save + ".bak");
                File.Delete(save);
                Directory.Delete(folder);
            }
        }
    }
}
