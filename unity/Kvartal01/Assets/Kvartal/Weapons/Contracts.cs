using System;
using Kvartal.Core.Ballistics;
using Kvartal.Contracts;

namespace Kvartal.Weapons
{
    /// <summary>Случайные числа оружия: [0, 1], как randf() в Godot. В тестах подставляется заранее заданный ряд.</summary>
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

    /// <summary>Куда оружие отправляет пули (BulletSimulator.Fire).</summary>
    public interface IBulletSink
    {
        void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer);
    }

    /// <summary>Подключает оружие к симулятору пуль из Kvartal.Core.Ballistics.</summary>
    public sealed class SimulatorSink : IBulletSink
    {
        readonly BulletSimulator simulator;
        public SimulatorSink(BulletSimulator simulator) { this.simulator = simulator; }

        public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer) =>
            simulator.Fire(origin, velocity, gravity, drag, damage, source, tracer);
    }

    /// <summary>
    /// Что оружие знает об игроке (поля player.gd). Pitch и Yaw оружие меняет само (отдача).
    /// Камера задаёт ось прицеливания: Forward, Right, Up — единичные векторы в осях Godot (вперёд −Z).
    /// </summary>
    public interface IWeaponUser
    {
        double Crouch { get; }
        double Zoom { get; }
        bool Held { get; }
        double Pitch { get; set; }
        double Yaw { get; set; }
        Vec3 CamPosition { get; }
        Vec3 CamForward { get; }
        Vec3 CamRight { get; }
        Vec3 CamUp { get; }
    }
}
