using System;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Police
{
    /// <summary>Police vehicle random values in [0, 1], like Godot's randf(). Tests inject a fixed sequence.</summary>
    public interface IRandom
    {
        double Next();
    }

    public static class RandomExtensions
    {
        /// <summary>randf_range(a, b).</summary>
        public static double Range(this IRandom r, double a, double b) => a + (b - a) * r.Next();
    }

    public sealed class SystemRandomSource : IRandom
    {
        readonly Random random;
        public SystemRandomSource(int? seed = null) { random = seed.HasValue ? new Random(seed.Value) : new Random(); }
        public double Next() => random.NextDouble();
    }

    /// <summary>
    /// Helicopter dependencies from Godot include the "player" group, ground ray (VehFx.ground_y),
    /// Ballistics.fire and muzzle position, which depends on the model and gun aim.
    /// </summary>
    public interface IHeliEnvironment
    {
        /// <summary>Whether a player target exists. Without one the helicopter flies around the arena without firing.</summary>
        bool HasTarget { get; }

        /// <summary>Target foot position (player global_position).</summary>
        Vec3 TargetPosition { get; }

        /// <summary>Target eye position (eye_transform().origin or feet + 1.45).</summary>
        Vec3 TargetEye { get; }

        /// <summary>Ground elevation from a downward world-layer ray. Uses fallback if no ground is found.</summary>
        double GroundY(Vec3 position, double fallback);

        /// <summary>Aims the gunner or turret at a point and updates MuzzlePosition.</summary>
        void AimGun(Vec3 at);

        /// <summary>World-space muzzle position.</summary>
        Vec3 MuzzlePosition { get; }

        /// <summary>Sends a bullet to BulletSimulator.Fire.</summary>
        void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer);
    }

    /// <summary>The car needs only the ground under its wheels.</summary>
    public interface ICarEnvironment
    {
        double GroundY(Vec3 position, double fallback);
    }

    /// <summary>Helicopter shot for tracer and sound (Godot _tracer and Sfx.play_at far/report).</summary>
    public readonly struct HeliShot
    {
        public readonly Vec3 Origin;
        public readonly Vec3 Velocity;
        public readonly string Source;
        /// <summary>Distance from muzzle to target eyes.</summary>
        public readonly double Distance;
        /// <summary>Play distant burst sound.</summary>
        public readonly bool PlayFar;
        /// <summary>Play the sharp report of a shot.</summary>
        public readonly bool PlayReport;

        public HeliShot(Vec3 origin, Vec3 velocity, string source, double distance, bool playFar, bool playReport)
        {
            Origin = origin; Velocity = velocity; Source = source; Distance = distance; PlayFar = playFar; PlayReport = playReport;
        }
    }

    /// <summary>Helicopter visuals and sounds produced by the adapter.</summary>
    public enum HeliFx
    {
        /// <summary>Sparks at the impact point on armor or hull.</summary>
        HitSpark,
        /// <summary>Metallic impact sound.</summary>
        HitMetal,
        /// <summary>Falling begins with a flash and explosion in midair.</summary>
        CrashStart,
        /// <summary>On crash, blades detach, the helicopter explodes and the wreck burns.</summary>
        Impact,
        /// <summary>Damage stage changed (smoke or fire). Read Stage.</summary>
        DamageStage,
    }

    /// <summary>Vehicle visuals and sounds produced by the adapter.</summary>
    public enum CarFx
    {
        /// <summary>Sparks and ricochet off SWAT armor.</summary>
        ArmorSpark,
        /// <summary>Engine hit sound and smoke.</summary>
        EngineHit,
        /// <summary>Dull impact sound for body, wheel and similar hits.</summary>
        BodyHit,
    }

    /// <summary>Godot math missing from Vec3 (lerp, lerp_angle, move_toward, wrap).</summary>
    static class PMath
    {
        public const double Tau = Math.PI * 2.0;

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>lerpf computes from + (to - from) * weight in double as in GDScript.</summary>
        public static double Lerp(double from, double to, double weight) => from + (to - from) * weight;

        /// <summary>Vector3.lerp uses float32 per component.</summary>
        public static Vec3 Lerp(Vec3 a, Vec3 b, double weight)
        {
            float w = (float)weight;
            return new Vec3(a.X + (w * (b.X - a.X)), a.Y + (w * (b.Y - a.Y)), a.Z + (w * (b.Z - a.Z)));
        }

        /// <summary>Godot's lerp_angle follows the shortest arc.</summary>
        public static double LerpAngle(double from, double to, double weight)
        {
            double difference = (to - from) % Tau;
            double distance = (2.0 * difference) % Tau - difference;
            return from + distance * weight;
        }

        public static double MoveToward(double from, double to, double delta) =>
            Math.Abs(to - from) <= delta ? to : from + Math.Sign(to - from) * delta;

        /// <summary>wrapf in (−π, π] via atan2(sin a, cos a).</summary>
        public static double Wrap(double a) => Math.Atan2(Math.Sin(a), Math.Cos(a));

        public static Vec3 Mul(Vec3 v, double k) => v * (float)k;
    }
}
