using System;
using System.Collections.Generic;

namespace Kvartal.Game
{
    public sealed class RoadReplayExpectation
    {
        public int ActorId { get; }
        public string Backend { get; }
        public float MaximumStepMetres { get; }
        public int MinimumWheelAcceptances { get; set; }
        public int MinimumHullAcceptances { get; set; }
        public int MaximumAcceptances { get; set; } = int.MaxValue;
        public int MinimumDamageApplications { get; set; }
        public int MaximumDamageApplications { get; set; } = 1;
        public float MinimumLifeLoss { get; set; }
        public float MaximumLifeLoss { get; set; } = float.PositiveInfinity;
        public float MinimumWheelLoadNewtons { get; set; }
        public float MinimumWheelSupportHeightMetres { get; set; }
        public RoadContactOutcome? RequiredRejection { get; set; }
        public RoadContactSource RequiredRejectionSource { get; set; } = RoadContactSource.Wheel;

        public RoadReplayExpectation(int actorId, string backend, float maximumStepMetres)
        {
            if (actorId < 0) throw new ArgumentOutOfRangeException(nameof(actorId));
            RoadReplayMetrics.RequireName(backend, nameof(backend));
            RoadReplayMetrics.RequireNonNegative(maximumStepMetres, nameof(maximumStepMetres));
            ActorId = actorId;
            Backend = backend;
            MaximumStepMetres = maximumStepMetres;
        }

        public static RoadReplayExpectation NoContact(int actorId, string backend, float maximumStepMetres,
            RoadContactOutcome? requiredRejection = null) =>
            new RoadReplayExpectation(actorId, backend, maximumStepMetres)
            {
                MaximumAcceptances = 0,
                MaximumDamageApplications = 0,
                MaximumLifeLoss = 0,
                RequiredRejection = requiredRejection
            };

        internal void Validate()
        {
            if (MinimumWheelAcceptances < 0 || MinimumHullAcceptances < 0 ||
                (long)MinimumWheelAcceptances + MinimumHullAcceptances > MaximumAcceptances)
                throw new ArgumentException("Invalid contact limits.");
            if (MinimumDamageApplications < 0 || MaximumDamageApplications < MinimumDamageApplications ||
                MinimumDamageApplications > MaximumAcceptances)
                throw new ArgumentException("Invalid damage limits.");
            RoadReplayMetrics.RequireNonNegative(MinimumLifeLoss, nameof(MinimumLifeLoss));
            if (float.IsNaN(MaximumLifeLoss) || MaximumLifeLoss < MinimumLifeLoss)
                throw new ArgumentOutOfRangeException(nameof(MaximumLifeLoss));
            RoadReplayMetrics.RequireNonNegative(MinimumWheelLoadNewtons, nameof(MinimumWheelLoadNewtons));
            RoadReplayMetrics.RequireNonNegative(MinimumWheelSupportHeightMetres, nameof(MinimumWheelSupportHeightMetres));

            if (RequiredRejection.HasValue)
            {
                RoadReplayMetrics.RequireContactKind(RequiredRejectionSource, RequiredRejection.Value);
                if (RequiredRejection == RoadContactOutcome.Accepted)
                    throw new ArgumentException("A rejection outcome is required.", nameof(RequiredRejection));
            }
        }
    }

    public static class RoadReplayChecks
    {
        public static IReadOnlyList<string> Evaluate(RoadReplayMetrics replay,
            IReadOnlyList<RoadReplayExpectation> expectations, float maximumVehicleStepMetres,
            float maximumVehicleSpeed = float.PositiveInfinity, float minimumVehiclePathMetres = 0,
            float maximumVehiclePathMetres = float.PositiveInfinity)
        {
            if (replay == null) throw new ArgumentNullException(nameof(replay));
            if (expectations == null) throw new ArgumentNullException(nameof(expectations));
            RoadReplayMetrics.RequireNonNegative(maximumVehicleStepMetres, nameof(maximumVehicleStepMetres));
            RoadReplayMetrics.RequireNonNegative(minimumVehiclePathMetres, nameof(minimumVehiclePathMetres));
            if (float.IsNaN(maximumVehiclePathMetres) || maximumVehiclePathMetres < minimumVehiclePathMetres)
                throw new ArgumentOutOfRangeException(nameof(maximumVehiclePathMetres));
            if (float.IsNaN(maximumVehicleSpeed) || maximumVehicleSpeed < 0)
                throw new ArgumentOutOfRangeException(nameof(maximumVehicleSpeed));

            var failures = new List<string>();
            var vehicle = replay.VehicleTrack;
            var vehicleId = replay.Trajectory + " " + replay.Vehicle;
            CheckTrack(failures, vehicleId, vehicle, maximumVehicleStepMetres);
            CheckRange(failures, vehicleId, "path metres", vehicle.PathMetres, minimumVehiclePathMetres, maximumVehiclePathMetres);
            CheckRange(failures, vehicleId, "peak speed m/s", vehicle.PeakValue, 0, maximumVehicleSpeed);

            var expectedIds = new HashSet<int>();
            foreach (var expected in expectations)
            {
                if (expected == null) throw new ArgumentException("A null actor expectation is invalid.", nameof(expectations));
                expected.Validate();
                if (!expectedIds.Add(expected.ActorId))
                    throw new ArgumentException("An actor has multiple expectations.", nameof(expectations));
                var actorId = "actor " + expected.ActorId;
                if (!replay.Actors.TryGetValue(expected.ActorId, out var actor))
                {
                    failures.Add(actorId + ": missing telemetry");
                    continue;
                }

                if (!string.Equals(actor.Backend, expected.Backend, StringComparison.Ordinal))
                    failures.Add(actorId + ": expected backend " + expected.Backend + ", got " + actor.Backend);
                CheckActor(failures, actorId, actor, expected);
                if (vehicle.Samples.Count > 0 && actor.Track.Samples.Count > 0 &&
                    (FirstTick(actor.Track) != FirstTick(vehicle) || LastTick(actor.Track) != LastTick(vehicle)))
                    failures.Add(actorId + ": samples do not cover the vehicle tick span");
            }

            foreach (var actor in replay.Actors.Values)
                if (actor.Accepted > 0 && !expectedIds.Contains(actor.ActorId))
                    failures.Add("actor " + actor.ActorId + ": unexpected accepted contact");

            foreach (var contact in replay.Contacts)
            {
                if (vehicle.Samples.Count == 0 || contact.Tick < FirstTick(vehicle) || contact.Tick > LastTick(vehicle))
                    failures.Add("actor " + contact.ActorId + ": contact outside vehicle sample span at tick " + contact.Tick);
            }

            return failures.AsReadOnly();
        }

        static void CheckActor(List<string> failures, string id, RoadReplayActorMetrics actor, RoadReplayExpectation expected)
        {
            CheckTrack(failures, id, actor.Track, expected.MaximumStepMetres);
            CheckRange(failures, id, "acceptances", actor.Accepted, 0, expected.MaximumAcceptances);
            CheckRange(failures, id, "wheel acceptances", actor.Count(RoadContactSource.Wheel, RoadContactOutcome.Accepted),
                expected.MinimumWheelAcceptances, int.MaxValue);
            CheckRange(failures, id, "hull acceptances", actor.Count(RoadContactSource.Hull, RoadContactOutcome.Accepted),
                expected.MinimumHullAcceptances, int.MaxValue);
            CheckRange(failures, id, "damage applications", actor.DamageApplications,
                expected.MinimumDamageApplications, expected.MaximumDamageApplications);
            CheckRange(failures, id, "life lost", actor.Track.TotalDecrease, expected.MinimumLifeLoss, expected.MaximumLifeLoss);
            CheckRange(failures, id, "peak wheel load N", actor.PeakWheelLoadNewtons,
                expected.MinimumWheelLoadNewtons, double.PositiveInfinity);
            CheckRange(failures, id, "peak wheel support height m", actor.PeakWheelSupportHeightMetres,
                expected.MinimumWheelSupportHeightMetres, double.PositiveInfinity);
            if (expected.RequiredRejection.HasValue &&
                actor.Count(expected.RequiredRejectionSource, expected.RequiredRejection.Value) == 0)
                failures.Add(id + ": missing " + expected.RequiredRejectionSource + " rejection " + expected.RequiredRejection.Value);
        }

        static void CheckTrack(List<string> failures, string id, RoadReplayTrack track, float maximumStepMetres)
        {
            if (track.Samples.Count < 2) failures.Add(id + ": expected at least two samples");
            if (track.SkippedTicks > 0) failures.Add(id + ": missing simulation ticks (" + track.SkippedTicks + ")");
            CheckRange(failures, id, "maximum step metres", track.MaxStepMetres, 0, maximumStepMetres);
        }

        static long FirstTick(RoadReplayTrack track) => track.Samples[0].Tick;
        static long LastTick(RoadReplayTrack track) => track.Samples[track.Samples.Count - 1].Tick;

        static void CheckRange(List<string> failures, string id, string name, double value, double min, double max)
        {
            if (value < min || value > max)
                failures.Add(FormattableString.Invariant($"{id} {name}={value:G6}, expected [{min:G6}, {max:G6}]"));
        }
    }
}
