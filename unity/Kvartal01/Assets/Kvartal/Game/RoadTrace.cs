#if KVARTAL_ONE_MAP
using System;
using Kvartal.Contracts;
using UnityEngine;
using WheelSupport = Kvartal.Vehicles.Drive.WheelSupport;

namespace Kvartal.Game
{
    public sealed partial class SchoolFixtures
    {
        // The existing isolated replay only. The desktop game keeps no decision history.
        internal static readonly bool RoadDiagnostics = ReplayWindow.Virtual &&
            (Environment.GetEnvironmentVariable("KVARTAL_ROAD_TRACE") == "1" ||
             Array.IndexOf(Environment.GetCommandLineArgs(), "-kvRoadTrace") >= 0);
        RoadReplayMetrics roadTrace;
        Rigidbody traceCar;
        long traceTick;
        float traceDistance;

        void EndRoadTrace()
        {
            if (roadTrace == null) return;
            var a = roadTrace.Actors[roadId];
            Debug.Log(FormattableString.Invariant($"KV-ROAD SUMMARY id={roadId} engine={a.Backend} car={roadTrace.Vehicle} reverse={roadTrace.Reverse} samples={a.Track.Samples.Count} gaps={a.Track.SkippedTicks} path={a.Track.PathMetres:F3} maxStep={a.Track.MaxStepMetres:F3} hull={a.Count(RoadContactSource.Hull,RoadContactOutcome.Accepted)} wheel={a.Count(RoadContactSource.Wheel,RoadContactOutcome.Accepted)} rejected={a.Rejected} damage={a.DamageApplications}"));
            roadTrace = null;
            traceCar = null;
        }

        // A chassis query may precede or follow the fixture in FixedUpdate. Deduplicate by
        // native tick and sample the driven car even when it fails the 5.75 m broad phase.
        bool TraceFrame(Rigidbody car)
        {
            if (!RoadDiagnostics || !RoadUnit || native == null) return false;
            var active = owner.Range.Pilot.ActiveCar;
            if (!active)
            {
                EndRoadTrace();
                return false;
            }
            var watched = active.GetComponent<Rigidbody>();
            bool reverse = active.Gear < 0;
            long now = native.Tick;
            if (roadTrace != null && (watched != traceCar || roadTrace.Reverse != reverse || now < traceTick))
                EndRoadTrace();
            if (roadTrace == null)
            {
                traceTick = -1;
                traceCar = watched;
                roadTrace = new RoadReplayMetrics("school", watched.name, reverse);
            }
            if (traceTick != now)
            {
                traceTick = now;
                var c = watched.position;
                var p = PartPosition(0);
                traceDistance = Vector3.Distance(c, p);
                roadTrace.SampleVehicle(now, c.x, c.y, c.z, watched.linearVelocity.magnitude);
                roadTrace.SampleActor(now, roadId, backend.BackendId, p.x, p.y, p.z, Life);
                if (traceDistance < 7 || now % 15 == 0)
                    Debug.Log(FormattableString.Invariant($"KV-ROAD PATH t={now} id={roadId} engine={backend.BackendId} car={watched.name} reverse={reverse} cx={c.x:F4} cy={c.y:F4} cz={c.z:F4} yaw={watched.rotation.eulerAngles.y:F2} mps={Vector3.Dot(watched.linearVelocity,watched.rotation * Vector3.forward):F3} px={p.x:F4} py={p.y:F4} pz={p.z:F4} hp={Life:F2} grounded={Pose.Grounded} feet={Pose.OnFeet} distance={traceDistance:F4}"));
            }
            return watched == car;
        }

        void TraceSelection(Rigidbody selected)
        {
            if (!RoadDiagnostics || !RoadUnit) return;
            if (!TraceFrame(selected) && roadTrace != null)
                RecordHull(selected ? RoadContactOutcome.Blocked : RoadContactOutcome.OutOfRange);
        }

        void RecordHull(RoadContactOutcome outcome, int part = -1, Vector3 point = default,
            float closing = 0, float outward = 0, bool damage = false)
        {
            roadTrace.RecordContact(traceTick, roadId, backend.BackendId, RoadContactSource.Hull,
                0, outcome, closing, damageApplied: damage, partIndex: part);
            if (traceDistance < 7 || traceTick % 15 == 0)
                Debug.Log(FormattableString.Invariant($"KV-ROAD DECISION t={traceTick} id={roadId} source=hull outcome={outcome} part={part} lx={point.x:F4} ly={point.y:F4} lz={point.z:F4} closing={closing:F3} outward={outward:F3} cooldown={CarCooldown:F3} damage={damage}"));
        }

        internal void TraceTyre(Rigidbody car, int index, RoadContactOutcome outcome, WheelSupport hit = default)
        {
            if (!TraceFrame(car)) return;
            int part = outcome == RoadContactOutcome.Accepted ? hit.PartId : -1;
            roadTrace.RecordContact(traceTick, roadId, backend.BackendId, RoadContactSource.Wheel,
                index, outcome, loadNewtons: (float)hit.LoadN, supportHeightMetres: (float)hit.Rise, partIndex: part);
            Debug.Log(FormattableString.Invariant($"KV-ROAD DECISION t={traceTick} id={roadId} source=wheel index={index} outcome={outcome} part={part} rise={hit.Rise:F4} target={hit.Travel:F4} travel={hit.SuspensionTravel:F4} loadN={hit.LoadN:F2} impulseNs={hit.Impulse.Length():F3} damage=False"));
        }
    }
}
#endif
