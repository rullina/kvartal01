using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Kvartal.Game
{
    public enum RoadContactSource { Hull, Wheel }

    public enum RoadContactOutcome
    {
        Accepted,
        Inactive,
        OutOfRange,
        WrongPose,
        NoOverlap,
        BelowSpeed,
        Separating,
        AlreadyHit,
        Cooldown,
        InvalidGeometry,
        Blocked
    }

    public readonly struct RoadReplaySample
    {
        public long Tick { get; }
        public float X { get; }
        public float Y { get; }
        public float Z { get; }
        public float Value { get; }

        internal RoadReplaySample(long tick, float x, float y, float z, float value)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            RoadReplayMetrics.RequireFinite(x, nameof(x));
            RoadReplayMetrics.RequireFinite(y, nameof(y));
            RoadReplayMetrics.RequireFinite(z, nameof(z));
            RoadReplayMetrics.RequireNonNegative(value, nameof(value));

            Tick = tick;
            X = x;
            Y = y;
            Z = z;
            Value = value;
        }

        internal double DistanceTo(RoadReplaySample other)
        {
            double x = (double)X - other.X;
            double y = (double)Y - other.Y;
            double z = (double)Z - other.Z;
            return Math.Sqrt(x * x + y * y + z * z);
        }
    }

    public readonly struct RoadReplayContact
    {
        public long Tick { get; }
        public int ActorId { get; }
        public string Backend { get; }
        public RoadContactSource Source { get; }
        public int SourceIndex { get; }
        public int PartIndex { get; }
        public RoadContactOutcome Outcome { get; }
        public float ClosingSpeed { get; }
        public float LoadNewtons { get; }
        public float SupportHeightMetres { get; }
        public bool DamageApplied { get; }

        internal RoadReplayContact(long tick, int actorId, string backend, RoadContactSource source,
            int sourceIndex, int partIndex, RoadContactOutcome outcome, float closingSpeed,
            float loadNewtons, float supportHeightMetres, bool damageApplied)
        {
            Tick = tick;
            ActorId = actorId;
            Backend = backend;
            Source = source;
            SourceIndex = sourceIndex;
            PartIndex = partIndex;
            Outcome = outcome;
            ClosingSpeed = closingSpeed;
            LoadNewtons = loadNewtons;
            SupportHeightMetres = supportHeightMetres;
            DamageApplied = damageApplied;
        }
    }

    public sealed class RoadReplayTrack
    {
        readonly List<RoadReplaySample> samples = new List<RoadReplaySample>();
        public ReadOnlyCollection<RoadReplaySample> Samples { get; }
        public long SkippedTicks { get; private set; }
        public double PathMetres { get; private set; }
        public double MaxStepMetres { get; private set; }
        public float PeakValue { get; private set; }
        public double TotalDecrease { get; private set; }

        internal RoadReplayTrack() => Samples = samples.AsReadOnly();

        internal void Add(RoadReplaySample sample)
        {
            if (samples.Count > 0)
            {
                var last = samples[samples.Count - 1];
                if (sample.Tick <= last.Tick)
                    throw new ArgumentException("Sample ticks must strictly increase within each track.", nameof(sample));

                var step = last.DistanceTo(sample);
                PathMetres += step;
                MaxStepMetres = Math.Max(MaxStepMetres, step);
                SkippedTicks += sample.Tick - last.Tick - 1;
                TotalDecrease += Math.Max(0d, (double)last.Value - sample.Value);
            }
            PeakValue = Math.Max(PeakValue, sample.Value);
            samples.Add(sample);
        }
    }

    public sealed class RoadReplayActorMetrics
    {
        readonly int[,] counts = new int[2, (int)RoadContactOutcome.Blocked + 1];

        public int ActorId { get; }
        public string Backend { get; }
        public RoadReplayTrack Track { get; } = new RoadReplayTrack();
        public int Accepted { get; private set; }
        public int Rejected { get; private set; }
        public int DamageApplications { get; private set; }
        public float PeakWheelLoadNewtons { get; private set; }
        public float PeakWheelSupportHeightMetres { get; private set; }

        internal RoadReplayActorMetrics(int actorId, string backend)
        {
            ActorId = actorId;
            Backend = backend;
        }

        public int Count(RoadContactSource source, RoadContactOutcome outcome)
        {
            RoadReplayMetrics.RequireContactKind(source, outcome);
            return counts[(int)source, (int)outcome];
        }

        internal void Add(RoadReplayContact contact)
        {
            counts[(int)contact.Source, (int)contact.Outcome]++;
            if (contact.Outcome != RoadContactOutcome.Accepted)
            {
                Rejected++;
                return;
            }

            Accepted++;
            if (contact.DamageApplied) DamageApplications++;
            if (contact.Source != RoadContactSource.Wheel) return;
            PeakWheelLoadNewtons = Math.Max(PeakWheelLoadNewtons, contact.LoadNewtons);
            PeakWheelSupportHeightMetres = Math.Max(PeakWheelSupportHeightMetres, contact.SupportHeightMetres);
        }
    }

    public sealed class RoadReplayMetrics
    {
        public const int TicksPerSecond = 60;

        readonly Dictionary<int, RoadReplayActorMetrics> actors = new Dictionary<int, RoadReplayActorMetrics>();
        readonly List<RoadReplayContact> contacts = new List<RoadReplayContact>();

        public string Trajectory { get; }
        public string Vehicle { get; }
        public bool Reverse { get; }
        public RoadReplayTrack VehicleTrack { get; } = new RoadReplayTrack();
        public ReadOnlyDictionary<int, RoadReplayActorMetrics> Actors { get; }
        public ReadOnlyCollection<RoadReplayContact> Contacts { get; }

        public RoadReplayMetrics(string trajectory, string vehicle, bool reverse)
        {
            RequireName(trajectory, nameof(trajectory));
            RequireName(vehicle, nameof(vehicle));
            Trajectory = trajectory;
            Vehicle = vehicle;
            Reverse = reverse;
            Actors = new ReadOnlyDictionary<int, RoadReplayActorMetrics>(actors);
            Contacts = contacts.AsReadOnly();
        }

        public void SampleVehicle(long tick, float x, float y, float z, float speedMetresPerSecond) =>
            VehicleTrack.Add(new RoadReplaySample(tick, x, y, z, speedMetresPerSecond));

        public void SampleActor(long tick, int actorId, string backend, float x, float y, float z, float life)
        {
            var sample = new RoadReplaySample(tick, x, y, z, life);
            GetActor(actorId, backend).Track.Add(sample);
        }

        public void RecordContact(long tick, int actorId, string backend, RoadContactSource source,
            int sourceIndex, RoadContactOutcome outcome, float closingSpeed = 0, float loadNewtons = 0,
            float supportHeightMetres = 0, bool damageApplied = false, int partIndex = -1)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            RequireContactKind(source, outcome);
            if (sourceIndex < -1 || (sourceIndex == -1 && outcome == RoadContactOutcome.Accepted))
                throw new ArgumentOutOfRangeException(nameof(sourceIndex));
            if (partIndex < -1) throw new ArgumentOutOfRangeException(nameof(partIndex));
            if (damageApplied && outcome != RoadContactOutcome.Accepted)
                throw new ArgumentException("Damage requires an accepted contact.", nameof(damageApplied));
            RequireFinite(closingSpeed, nameof(closingSpeed));
            RequireNonNegative(loadNewtons, nameof(loadNewtons));
            RequireNonNegative(supportHeightMetres, nameof(supportHeightMetres));

            var actor = GetActor(actorId, backend);
            var contact = new RoadReplayContact(tick, actorId, backend, source, sourceIndex, partIndex,
                outcome, closingSpeed, loadNewtons, supportHeightMetres, damageApplied);
            actor.Add(contact);
            contacts.Add(contact);
        }

        RoadReplayActorMetrics GetActor(int actorId, string backend)
        {
            if (actorId < 0) throw new ArgumentOutOfRangeException(nameof(actorId));
            RequireName(backend, nameof(backend));

            if (actors.TryGetValue(actorId, out var actor))
            {
                if (!string.Equals(actor.Backend, backend, StringComparison.Ordinal))
                    throw new ArgumentException("An actor's backend must remain stable within a trajectory.", nameof(backend));
                return actor;
            }

            actor = new RoadReplayActorMetrics(actorId, backend);
            actors.Add(actorId, actor);
            return actor;
        }

        internal static void RequireContactKind(RoadContactSource source, RoadContactOutcome outcome)
        {
            if (source < RoadContactSource.Hull || source > RoadContactSource.Wheel)
                throw new ArgumentOutOfRangeException(nameof(source));
            if (outcome < RoadContactOutcome.Accepted || outcome > RoadContactOutcome.Blocked)
                throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        internal static void RequireName(string value, string parameter)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A name is required.", parameter);
        }

        internal static void RequireFinite(float value, string parameter)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(parameter);
        }

        internal static void RequireNonNegative(float value, string parameter)
        {
            RequireFinite(value, parameter);
            if (value < 0) throw new ArgumentOutOfRangeException(parameter);
        }
    }
}
