using System;
using Kvartal.Contracts;

namespace Kvartal.EnemyBrain
{
    public enum Stimulus { None, Sight, Shot, Steps, Car, Touch, Report }

    // The adapter owns potential targets. Rejected observations contain no coordinates.
    public readonly struct Observation
    {
        public readonly Stimulus Kind;
        public readonly Vec3 Point;
        public readonly float Strength;

        Observation(Stimulus kind, Vec3 point, float strength)
        {
            Kind = kind;
            Point = point;
            Strength = strength;
        }

        public static Observation Look(Vec3 eye, Vec3 forward, Vec3 candidate, float light, bool occluded)
        {
            Vec3 ray = candidate - eye;
            float length = ray.Length;
            light = Math.Clamp(light, 0, 1);
            if (occluded || !(light >= Tuning.MinLight && length > 0 && length <= Tuning.Sight * light)
                || !(forward.Normalized().Dot(ray) >= Tuning.HalfConeCos * length)) return default;
            return new Observation(Stimulus.Sight, candidate, light);
        }

        public static Observation Local(Stimulus kind, Vec3 listener, Vec3 point)
        {
            float range = kind switch
            {
                Stimulus.Shot => Tuning.Shot, Stimulus.Steps => Tuning.Steps,
                Stimulus.Car => Tuning.Car, Stimulus.Touch => Tuning.Touch, _ => 0
            };
            float distance = listener.DistanceTo(point);
            if (range == 0 || !(distance <= range)) return default;
            return new Observation(kind, point, .85f - .45f * distance / range);
        }

        public static Observation Report(Vec3 point, float certainty) =>
            point.IsFinite && certainty > 0 ? new Observation(Stimulus.Report, point, Math.Min(.8f, certainty)) : default;
    }
}
