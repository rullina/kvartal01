using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kvartal.DemoCompare.AudioView.Tests
{
    public sealed class AudioViewPlayModeTests
    {
        [UnityTest]
        public IEnumerator ConfirmedEventsUseBoundedPoolAndDoNotLeakAcrossSessions()
        {
            var host = new GameObject("D2 audio test");
            try
            {
                var view = host.AddComponent<DemoCompareAudioView>();
                ulong token = view.BeginSession();
                Assert.AreEqual(0L, view.Counts.ContactIssued);
                Assert.AreEqual(AudioDecision.Issued, view.Submit(token, 0, AudioCueKind.Action));
                Assert.AreEqual(AudioDecision.Duplicate, view.Submit(token, 0, AudioCueKind.Contact));
                Assert.AreEqual(0L, view.Counts.ContactIssued);
                for (int i = 1; i < view.VoiceLimit; i++)
                    Assert.AreEqual(AudioDecision.Issued, view.Submit(token, (ulong)i, AudioCueKind.Contact, "unknown"));
                Assert.AreEqual(AudioDecision.Busy, view.Submit(token, 50, AudioCueKind.Action));
                Assert.AreEqual(view.VoiceLimit, host.GetComponentsInChildren<AudioSource>().Length);
                view.SetPaused(true);
                Assert.AreEqual(AudioDecision.Paused, view.Submit(token, 51, AudioCueKind.Contact));
                view.SetPaused(false);
                Assert.AreEqual(AudioDecision.Duplicate, view.Submit(token, 51, AudioCueKind.Contact));
                Assert.AreEqual(AudioDecision.Issued, view.Submit(token, 52, AudioCueKind.Contact, "metal"));
                host.SetActive(false);
                Assert.AreEqual(AudioDecision.WrongSession, view.Submit(token, 53, AudioCueKind.Action));
                host.SetActive(true);
                ulong next = view.BeginSession();
                Assert.AreNotEqual(token, next);
                Assert.AreEqual(AudioDecision.WrongSession, view.Submit(token, 0, AudioCueKind.Action));
                Assert.AreEqual(AudioDecision.Issued, view.Submit(next, 0, AudioCueKind.Action));
            }
            finally { Object.Destroy(host); }
            yield return null;
        }
    }
}
