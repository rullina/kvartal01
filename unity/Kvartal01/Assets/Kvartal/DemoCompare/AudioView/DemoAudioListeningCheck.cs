#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;

namespace Kvartal.DemoCompare.AudioView
{
    // Opt-in, disposable listening fixture, never started by the room or player entry point.
    // Put ONLY this component in an otherwise empty test scene with one enabled listener.
    public sealed class DemoAudioListeningCheck : MonoBehaviour
    {
        private GameObject fixture;

        private IEnumerator Start()
        {
            fixture = new GameObject("D2 isolated listening session");
            fixture.transform.SetParent(transform, false);
            var view = fixture.AddComponent<DemoCompareAudioView>();
            ulong session = view.BeginSession();
            var gap = new WaitForSecondsRealtime(1.4f);
            yield return gap;
            Step("1 action only", view.Submit(session, 1, AudioCueKind.Action));
            yield return gap;
            Step("2 metal contact", view.Submit(session, 2, AudioCueKind.Contact, "metal"));
            yield return gap;
            Step("3 duplicate: silence", view.Submit(session, 2, AudioCueKind.Contact, "metal"));
            yield return gap;
            Step("4 unknown material: neutral contact", view.Submit(session, 3, AudioCueKind.Contact, "unknown"));
            yield return gap;
            view.SetPaused(true);
            Step("5 paused: silence", view.Submit(session, 4, AudioCueKind.Action));
            yield return gap;
            view.SetPaused(false);
            Step("6 duplicate after resume: silence", view.Submit(session, 4, AudioCueKind.Action));
            yield return gap;
            AudioEventCounts c = view.Counts;
            Debug.Log($"D2 fixture counts: action={c.ActionIssued}, contact={c.ContactIssued}, duplicate={c.Duplicates}, paused={c.WhilePaused}. Audible result requires a listener report.");
            ulong fresh = view.BeginSession();
            Step("7 stale session: silence", view.Submit(session, 5, AudioCueKind.Contact));
            yield return gap;
            Step("8 new round, ID reused: action", view.Submit(fresh, 1, AudioCueKind.Action));
            yield return gap;
            view.EndSession();
        }

        private static void Step(string label, AudioDecision decision) =>
            Debug.Log($"D2 fixture {label}: {decision}");

        private void OnDisable()
        {
            StopAllCoroutines();
            if (fixture != null) Destroy(fixture);
        }
    }
}
#endif
