using System;
using System.Collections.Generic;
using Kvartal.Core.Ballistics;
using Kvartal.Weapons;
using Kvartal.Contracts;

namespace Kvartal.Weapons.Tests
{
    /// <summary>Игрок как в tests/weapons_vectors.gd: камера в (0, 1.59, 0), смотрит в −Z, мир без наклона.</summary>
    sealed class FakePlayer : IWeaponUser
    {
        public double Crouch { get; set; }
        public double Zoom { get; set; }
        public bool Held { get; set; }
        public double Pitch { get; set; }
        public double Yaw { get; set; }
        public Vec3 CamPosition => new Vec3(0f, 1.59f, 0f);
        public Vec3 CamForward => new Vec3(0f, 0f, -1f);
        public Vec3 CamRight => new Vec3(1f, 0f, 0f);
        public Vec3 CamUp => new Vec3(0f, 1f, 0f);
    }

    sealed class RecordedShot
    {
        public Vec3 Origin, Velocity;
        public double Gravity, Drag, Damage;
        public string Source;
        public bool Tracer;
    }

    sealed class Sink : IBulletSink
    {
        public readonly List<RecordedShot> Shots = new List<RecordedShot>();

        public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer) =>
            Shots.Add(new RecordedShot { Origin = origin, Velocity = velocity, Gravity = gravity, Drag = drag, Damage = damage, Source = source, Tracer = tracer });
    }

    /// <summary>Случайный ряд: по кругу выдаёт заданные числа.</summary>
    sealed class SequenceRandom : IRandom
    {
        readonly double[] values;
        int i;
        public SequenceRandom(params double[] values) { this.values = values; }
        public double Next() => values[i++ % values.Length];
    }

    /// <summary>Считает, сколько раз попросили случайное число (порядок и число обращений важны для повтора выстрела).</summary>
    sealed class CountingRandom : IRandom
    {
        readonly Random r = new Random(12345);
        public int Calls;
        public double Next() { Calls++; return r.NextDouble(); }
    }
}
