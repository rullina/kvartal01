#if KVARTAL_SCHOOL
using System;
using System.Collections;
using UnityEngine;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        bool observedNative;

        // The contact, release and inventory paths are shared with live keyboard play.
        // Record failures independently so drift cannot hide a later pickup result.
        IEnumerator ObserveSchoolShot(SchoolFixtures stand, int intended, bool bolt, string mode,
            bool expectPin, GameObject panel, Vector3 feet, Action<Vector3> place)
        {
            observedNative = true;
            for (int i = 0; i < 20 && session.HitLandedCount == 0; i++) yield return null;
            bool hit = stand.Hits == 1 && stand.LastId == intended && session.HitLandedCount == 1;
            Debug.Log($"KV-FIRST intended={intended} actual={stand.LastId} correct={hit} hits={stand.Hits} contacts={session.HitLandedCount} pin={stand.Held}");
            if (stand.Hits == 0) yield break;
            var visual = GameObject.Find(bolt ? "Crossbow bolt/Crossbow_Arrow" : "Bow arrow/WoodenArrow_LOD0");
            if (!visual || !visual.GetComponent<MeshRenderer>().enabled) throw new InvalidOperationException("No shaft");
            var arrow = visual.transform.parent;
            bool transition = mode.StartsWith("death-", StringComparison.Ordinal);
            bool pressure = mode is "wall" or "floor";
            if (transition || pressure)
                Debug.Log("KV-UNSUPPORTED " + (transition ? "animation-handoff" : "imposed-rig-pose-velocity"));
            if (mode is "pin-side" or "pin-far")
            {
                Debug.Log($"KV-CONTROL rejected={!stand.Held}");
                Destroy(panel);
            }
            place(spawn);
            var other = stand.FreePart(intended);
            var freeStart = other.position;
            float drift = 0, wallError = 0, motion = 0, fall = 0;
            int samples = transition ? 155 : expectPin ? 172 : pressure ? 29 : mode == "stagger" ? 25 : 94;
            if (expectPin && Array.IndexOf(
#if KVARTAL_ONE_MAP
                caseArgs??
#endif
                Environment.GetCommandLineArgs(),"-kvLongHold")>=0)
            {
                samples=900;
                arrowFrameLimit=1950;
            }
            bool held = stand.Held;
            var face = panel ? panel.transform.position - panel.transform.forward * .07f : default;
            if (mode == "death-wall") face.z += .04f;
            for (int i = 0; i < samples; i++)
            {
                yield return null;
                if (!arrow || session.ActiveShafts != 1) throw new InvalidOperationException("Lost shaft during observation");
                held &= stand.Held;
                var at = stand.Tracked;
                drift = Mathf.Max(drift, Vector3.Distance(stand.Entry, at));
                fall = Mathf.Max(fall, stand.Entry.y - at.y);
                if (expectPin)
                    wallError = Mathf.Max(wallError, Mathf.Abs((arrow.position - arrow.forward * .022f).z - face.z));
                motion = Mathf.Max(motion, Vector3.Distance(freeStart, other.position));
                if (i == 3 || i == samples - 7) ShaftPhoto(at, arrow.position - arrow.forward * (bolt ? .49f : .77f), i);
            }
            bool stable = held && drift < .07f && wallError < .015f && motion > .08f;
            Debug.Log(FormattableString.Invariant(
                $"KV-OBS mode={mode} samples={samples} held={held} stable={stable} drift={drift:F6} wall={wallError:F6} free={motion:F4} drop={fall:F4}"));
#if KVARTAL_ONE_MAP
            Debug.Log($"KV-LIVE engine={stand.Engine} hp={stand.Life:F1} alive={stand.Alive} pin={stand.Pinned} samples={samples}");
#endif
            if (transition) yield break;
            int Ammo() => bolt ? session.Reserve : session.Magazine;
            int total = bolt ? 8 : 12;
            if (mode == "pin-reset")
            {
                bool before = stand.Held;
                stand.ResetLane();
                for (int i = 0; i < 4; i++) yield return null;
                Debug.Log($"KV-RESET before={before} removed={!stand.Held && !arrow && session.ActiveShafts == 0} noRefund={Ammo() == total-1}");
                yield break;
            }
            if (mode == "pin-release")
            {
                bool before = stand.Held;
                stand.SetPanel(false);
                for (int i = 0; i < 18; i++) yield return null;
                Debug.Log($"KV-RELEASE before={before} released={!stand.Held && session.ActiveShafts == 1}");
            }

            IEnumerator Approach()
            {
                foreach (float angle in new[] { 0f, -42f, 42f, -76f, 76f })
                {
                    if (!arrow || session.ActiveShafts == 0) yield break;
                    var rear = Vector3.ProjectOnPlane(-arrow.forward, Vector3.up).normalized;
                    if (rear.sqrMagnitude < .01f) rear = Vector3.left;
                    var hand = arrow.position - arrow.forward * (bolt ? .49f : .77f) +
                        Quaternion.AngleAxis(angle, Vector3.up) * rear * .72f;
                    hand.y = feet.y;
                    place(hand);
                    for (int j = 0; j < 9 && session.ActiveShafts != 0; j++) yield return null;
                }
            }
            if (expectPin)
            {
                var scan = Approach();
                while (scan.MoveNext()) yield return null;
                if (arrow && stand.Held)
                {
                    arrowFrameLimit = 1200;
                    place(spawn);
                    int remaining = 760;
                    while (stand.Held && --remaining > 0) yield return null;
                    Debug.Log($"KV-TIMEOUT released={!stand.Held && session.ActiveShafts == 1}");
                    for (int i = 0; i < 17; i++) yield return null;
                    scan = Approach();
                    while (scan.MoveNext()) yield return null;
                }
            }
            else
            {
                var pickup = arrow.position + Vector3.ProjectOnPlane(-arrow.forward, Vector3.up).normalized * .95f;
                pickup.y = feet.y;
                place(pickup);
                for (int i = 0; i < 36 && session.ActiveShafts != 0; i++) yield return null;
            }
            yield return null;
            bool ok = !arrow && !stand.Held && session.ActiveShafts == 0 && Ammo() == total &&
                session.Shots == 1 && stand.Hits == 1;
            Debug.Log($"KV-PICKUP recovered={ok} ammo={Ammo()} active={session.ActiveShafts} pin={stand.Held}");
        }
    }
}
#endif
