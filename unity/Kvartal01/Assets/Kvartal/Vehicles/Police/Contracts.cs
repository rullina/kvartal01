using System;
using Kvartal.Core.Ballistics;

namespace Kvartal.Vehicles.Police
{
    /// <summary>Случайные числа полицейской техники: [0, 1], как randf() в Godot. В тестах подставляется заранее заданный ряд.</summary>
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
    /// Что вертолёту нужно от мира. В Godot это были группа "player", луч на землю (VehFx.ground_y),
    /// Ballistics.fire и положение дула, которое зависит от модели и наводки пушки.
    /// </summary>
    public interface IHeliEnvironment
    {
        /// <summary>Есть ли цель (игрок). Без цели вертолёт летит по арене и не стреляет.</summary>
        bool HasTarget { get; }

        /// <summary>Положение ног цели (global_position игрока).</summary>
        Vec3 TargetPosition { get; }

        /// <summary>Глаза цели (eye_transform().origin или ноги + 1.45).</summary>
        Vec3 TargetEye { get; }

        /// <summary>Высота земли под точкой (луч вниз по слою мира); fallback, если земли нет.</summary>
        double GroundY(Vec3 position, double fallback);

        /// <summary>Навести пушку на точку (стрелок или турель). После вызова MuzzlePosition отдаёт новое положение дула.</summary>
        void AimGun(Vec3 at);

        /// <summary>Мировая точка дула.</summary>
        Vec3 MuzzlePosition { get; }

        /// <summary>Отправить пулю в симулятор (BulletSimulator.Fire).</summary>
        void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer);
    }

    /// <summary>Что машине нужно от мира: только земля под колёсами.</summary>
    public interface ICarEnvironment
    {
        double GroundY(Vec3 position, double fallback);
    }

    /// <summary>Выстрел вертолёта для трассера и звука (в Godot: _tracer и Sfx.play_at far/report).</summary>
    public readonly struct HeliShot
    {
        public readonly Vec3 Origin;
        public readonly Vec3 Velocity;
        public readonly string Source;
        /// <summary>Расстояние от дула до глаз цели.</summary>
        public readonly double Distance;
        /// <summary>Играть далёкий звук очереди.</summary>
        public readonly bool PlayFar;
        /// <summary>Играть сухой хлопок выстрела.</summary>
        public readonly bool PlayReport;

        public HeliShot(Vec3 origin, Vec3 velocity, string source, double distance, bool playFar, bool playReport)
        {
            Origin = origin; Velocity = velocity; Source = source; Distance = distance; PlayFar = playFar; PlayReport = playReport;
        }
    }

    /// <summary>Эффекты вертолёта, которые рисует и озвучивает адаптер.</summary>
    public enum HeliFx
    {
        /// <summary>Искры в точке попадания (в броню и в корпус).</summary>
        HitSpark,
        /// <summary>Металлический звук попадания.</summary>
        HitMetal,
        /// <summary>Вертолёт начал падать: вспышка и взрыв в воздухе.</summary>
        CrashStart,
        /// <summary>Падение закончилось: лопасти отрываются, взрыв, горящий остов.</summary>
        Impact,
        /// <summary>Сменилась стадия повреждения (дым, огонь): читать Stage.</summary>
        DamageStage,
    }

    /// <summary>Эффекты машины, которые рисует и озвучивает адаптер.</summary>
    public enum CarFx
    {
        /// <summary>Искры и рикошет от брони SWAT.</summary>
        ArmorSpark,
        /// <summary>Попадание по мотору: звук и дым.</summary>
        EngineHit,
        /// <summary>Попадание в кузов, колесо и т. п.: глухой звук.</summary>
        BodyHit,
    }

    /// <summary>Мелкая математика Godot, которой нет в Vec3 (lerp, lerp_angle, move_toward, wrap).</summary>
    static class PMath
    {
        public const double Tau = Math.PI * 2.0;

        public static double Clamp(double v, double lo, double hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>lerpf: from + (to - from) * weight, в double как в GDScript.</summary>
        public static double Lerp(double from, double to, double weight) => from + (to - from) * weight;

        /// <summary>Vector3.lerp: покомпонентно в float32.</summary>
        public static Vec3 Lerp(Vec3 a, Vec3 b, double weight)
        {
            float w = (float)weight;
            return new Vec3(a.X + (w * (b.X - a.X)), a.Y + (w * (b.Y - a.Y)), a.Z + (w * (b.Z - a.Z)));
        }

        /// <summary>lerp_angle из Godot (кратчайшая дуга).</summary>
        public static double LerpAngle(double from, double to, double weight)
        {
            double difference = (to - from) % Tau;
            double distance = (2.0 * difference) % Tau - difference;
            return from + distance * weight;
        }

        public static double MoveToward(double from, double to, double delta) =>
            Math.Abs(to - from) <= delta ? to : from + Math.Sign(to - from) * delta;

        /// <summary>wrapf в пределах (−π, π]: atan2(sin a, cos a).</summary>
        public static double Wrap(double a) => Math.Atan2(Math.Sin(a), Math.Cos(a));

        public static Vec3 Mul(Vec3 v, double k) => v * (float)k;
    }
}
