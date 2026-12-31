#if KVARTAL_ONE_MAP
using System;
using Kvartal.DemoCompare.Contracts;
using Kvartal.Vehicles.Drive;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
using NumVector = System.Numerics.Vector3;

namespace Kvartal.Game
{
    public sealed partial class KvartalGame
    {
        WheelSupportSet nivaSupport, patrolSupport;

        // Keep road replay IDs 0..3. Lanes and group members use their NativeActors slots.
        SchoolFixtures WheelActor(int id) => id < Road.Length ? Road[id] : NativeActors[id - Road.Length];

        WheelSupportSet BindRoadWheels(NivaPilotCar pilotCar, Rigidbody car)
        {
            var supports = new WheelSupportSet();
            pilotCar.WheelSupports = supports;
            // Called synchronously inside this car's StepChassis, before the four queries.
            // A sleeping car does not query, apply forces or replay the previous load.
            supports.Prepare = () =>
            {
                supports.Clear();
                if (!this || !isActiveAndEnabled || !car || car.isKinematic ||
                    !Range || !Range.Pilot || Range.Pilot.MenuPaused) return;
                foreach (var actor in NativeActors)
                    if (actor && (actor.Pose.Grounded || SchoolFixtures.RoadDiagnostics))
                        actor.PublishRoadWheels(car, supports);
            };
            supports.Loaded = hit => WheelActor(hit.ActorId).ApplyRoadLoad(car, hit);
            if (SchoolFixtures.RoadDiagnostics)
                supports.Rejected = (id, wheel, blocked) => WheelActor(id).TraceTyre(car, wheel,
                    blocked ? RoadContactOutcome.Blocked : RoadContactOutcome.NoOverlap);
            return supports;
        }

        void ClearRoadWheels()
        {
            nivaSupport?.Clear();
            patrolSupport?.Clear();
        }
    }

    public sealed partial class SchoolFixtures
    {
        internal void TripOnRoad()
        {
            if (RoadUnit && Visible && native != null && !owner.NearbyCar(PartPosition(0))) Trip(true);
        }

        internal int LoadedParts { get; private set; }
        internal int TyreSteps { get; private set; }
        internal double MaxTyreLoad { get; private set; }
        internal double MaxTyreRise { get; private set; }
        internal int LoadedWheels { get; private set; }
        void ResetLoad()
        {
            wheelFrame=null;
            TyreSteps=LoadedWheels=LoadedParts=0;
            MaxTyreLoad=MaxTyreRise=0;
        }

        int WheelId => RoadUnit ? roadId : owner.Road.Length + Slot;
        SchoolWheelBody wheelBody;
        NativeSnapshot wheelFrame;

        internal void PublishRoadWheels(Rigidbody car, WheelSupportSet supports)
        {
            if (!Fitted || !injury.Adult || !isActiveAndEnabled || !Visible || native == null || Held ||
                dragging || owner.NearbyCar(PartPosition(0)) != car) return;
            if (!Pose.Grounded || Math.Abs(Pose.TorsoUp) > .75f)
            {
                TraceTyre(car, -1, RoadContactOutcome.WrongPose);
                return;
            }
            try
            {
                // Fetch only for a low, nearby adult. The body can rotate or slide between steps.
                Require(native.Snapshot(out wheelFrame));
                wheelBody ??= new SchoolWheelBody();
                // WheelSupport uses native IDs. missingSlots contains visual slot IDs.
                int excludedParts=0;
                if (missingSlots!=0)
                    for (int id=0;id<wheelFrame.Parts.Count;id++)
                        if (PartDetached(id)) excludedParts |= 1 << id;
                if (!wheelBody.Publish(supports, WheelId, wheelFrame, new NumVector(lane.x, lane.y, lane.z), excludedParts))
                    TraceTyre(car, -1, RoadContactOutcome.InvalidGeometry);
            }
            catch (Exception e) { Fault(e); }
        }

        internal void ApplyRoadLoad(Rigidbody car, WheelSupport hit)
        {
            if (native == null || wheelFrame == null || wheelFrame.Tick != native.Tick ||
                !Visible || Held || dragging || hit.ActorId != WheelId || !injury.Adult || PartDetached(hit.PartId)) return;
            try
            {
                Require(RoadWheelReaction.Apply(Body, wheelFrame, hit));
                if (hit.LoadN>0 && hit.Rise>0)
                {
                    TyreSteps++;
                    if (RoadUnit) owner.RecordTyre(roadId);
                    MaxTyreLoad=Math.Max(MaxTyreLoad,hit.LoadN);
                    MaxTyreRise=Math.Max(MaxTyreRise,hit.Rise);
                    LoadedWheels |= 1 << hit.WheelIndex;
                    LoadedParts |= 1 << hit.PartId;
                }
                TraceTyre(car, hit.WheelIndex, RoadContactOutcome.Accepted, hit);
            }
            catch (Exception e) { Fault(e); }
        }
    }
}
#endif
