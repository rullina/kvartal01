using System.Collections.Generic;
using Kvartal.Core.Ballistics;

namespace Kvartal.Vehicles.Police.Tests
{
    /// <summary>Мир как в tests/police_vectors.gd: пол на нулевой высоте, игрок-ноги в (0, 0, −60), глаза выше на 1.45.</summary>
    sealed class FakeHeliEnv : IHeliEnvironment
    {
        public bool HasTarget { get; set; } = true;
        public Vec3 TargetPosition { get; set; } = new Vec3(0f, 0f, -60f);
        public Vec3 TargetEye => TargetPosition + new Vec3(0f, 1.45f, 0f);
        public Vec3 Muzzle = new Vec3(0f, 20f, 0f);
        public Vec3 MuzzlePosition => Muzzle;
        public Vec3 LastAim;
        public int AimCalls;

        public sealed class Round
        {
            public int Tick;
            public Vec3 Origin, Velocity, Aim;
            public double Gravity, Drag, Damage;
            public string Source;
            public bool Tracer;
        }

        public readonly List<Round> Rounds = new List<Round>();
        public int Tick;

        public double GroundY(Vec3 position, double fallback) => 0.0;
        public void AimGun(Vec3 at) { LastAim = at; AimCalls++; }

        public void Fire(Vec3 origin, Vec3 velocity, double gravity, double drag, double damage, string source, bool tracer) =>
            Rounds.Add(new Round { Tick = Tick, Aim = LastAim, Origin = origin, Velocity = velocity, Gravity = gravity, Drag = drag, Damage = damage, Source = source, Tracer = tracer });
    }

    /// <summary>Случайный ряд: по кругу выдаёт заданные числа.</summary>
    sealed class Seq : IRandom
    {
        readonly double[] values;
        int i;
        public Seq(params double[] values) { this.values = values.Length == 0 ? new[] { 0.5 } : values; }
        public double Next() => values[i++ % values.Length];
    }
}
