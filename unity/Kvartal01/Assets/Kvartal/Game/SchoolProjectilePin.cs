#if KVARTAL_SCHOOL
using System;
using Kvartal.Contracts;
using Kvartal.DemoCompare.BackendArsa;
using Kvartal.DemoCompare.BackendOpen;
using Kvartal.DemoCompare.Contracts;
using UnityEngine;
using CorePoint = Kvartal.Contracts.Vec3;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        sealed partial class NativeHit
        {
            // A probe can also come from cover, a firearm or a pickup ray. Only
            // the accepted shaft strike may turn this contact into one wall pin.
            readonly DemoSession session;
            readonly int epoch;
            readonly long tick;
            readonly CorePoint probed;
            float strikeImpulse;
            bool struck, exitConfirmed, consumed;

            bool SameSession => lane.native == session && session.Epoch == epoch &&
                session.State == DemoSession.Phase.Running;

            bool Current => SameSession && session.Tick == tick && Root && lane.dots &&
                lane.dots.transform == Root
#if KVARTAL_ONE_MAP
                && (!lane.world || lane.injury.Adult) && !lane.PartDetached(id)
#endif
                ;

            bool BeginShaft(CorePoint at)
            {
                if (struck || !Current || !at.IsFinite || at != probed) return false;
                struck = true;
                return true;
            }

            public bool ExitWithin(Ray reverse, float distance)
            {
                exitConfirmed = false;
                if (!Current || consumed || strikeImpulse <= 0 || !(distance > 0) ||
                    !float.IsFinite(distance)) return false;
                var start = lane.Local(reverse.origin);
                var end = lane.Local(reverse.GetPoint(distance));
                if (!start.IsFinite || !end.IsFinite) return false;
#if KVARTAL_ONE_MAP
                var result = lane.ProbeAttached(ref start, end);
#else
                var result = lane.backend.Probe(start, end);
#endif
                if (result.Status == Status.Miss) return false;
                Require(result);
                if (result.Event.Value.PartId != id) return false;
#if KVARTAL_ONE_MAP
                // Support() sees the scenery. Other native adults have no Unity
                // colliders. Start at the entry, as the wall may be inside a second body.
                if (lane.world)
                {
                    var back = UnityAxes.ToCore(reverse.origin);
                    RayHit blocker = default;
                    foreach (var actor in lane.owner.NativeActors)
                        if (actor && actor != lane && actor.Visible && actor.backend != null &&
                            actor.ProbeContact(probed, back, false, ref blocker)) return false;
                }
#endif
                exitConfirmed = true;
                return true;
            }

            public Action Hold()
            {
                if (!exitConfirmed || consumed || !Current || lane.Held) return null;
#if KVARTAL_ONE_MAP
                if (lane.dragging) return null;
#endif
                consumed = true;
                var owner = lane.backend;
                var r = owner switch
                {
                    OpenBackend open => open.Pin(from, to, id, strikeImpulse),
                    ArsaBackend arsa => arsa.Pin(from, to, id, strikeImpulse),
                    _ => Reply.Reject(Status.Unsupported, "Native pin unavailable.")
                };
                if (r.Status == Status.Miss) return null;
                Require(r);
                if (!r.Event.HasValue || r.Event.Value.PartId != id)
                {
                    Require(owner.EndGrab());
                    throw new InvalidOperationException("Pin disagrees with the first native hit");
                }
                lane.Held = true;
                Debug.Log($"KV-GRAB begin engine={owner.BackendId} part={id}");
                bool released = false;
                return () =>
                {
                    if (released || owner != lane.backend || !SameSession) return;
                    released = true;
                    Require(owner.EndGrab());
                    lane.Held = false;
                    Debug.Log($"KV-GRAB end engine={owner.BackendId} part={id}");
                };
            }
        }
    }
}
#endif
