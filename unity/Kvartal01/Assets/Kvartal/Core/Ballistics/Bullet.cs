using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>Bullet in flight (class Bullet in ballistics.gd). Settings use doubles like GDScript floats.</summary>
    public sealed class Bullet
    {
        internal long Sequence;
        public Vec3 Pos;
        public Vec3 Vel;
        public double Gravity;
        public double Drag;
        public double Damage;
        public string Source;
        public bool Tracer;
        public double Age;
        public bool FromPlayer;
        // Optional identity for a world with multiple independent native actors.
        public object Shooter;
        public bool Whizzed;
    }

    /// <summary>Tracer center, direction and length on the segment (_place_tracer).</summary>
    public readonly struct TracerPlacement
    {
        public readonly Vec3 Center;
        public readonly Vec3 Direction;
        public readonly float Length;

        public TracerPlacement(Vec3 center, Vec3 direction, float length)
        {
            Center = center; Direction = direction; Length = length;
        }

        /// <summary>Length max(0.3, min(6, |ab|·1.4)), center half a length back from b, thickness 0.025 m.</summary>
        public static TracerPlacement Between(Vec3 a, Vec3 b)
        {
            float length = System.Math.Max(0.3f, System.Math.Min(6.0f, a.DistanceTo(b) * 1.4f));
            Vec3 dir = (b - a).Normalized();
            return new TracerPlacement(b - dir * length * 0.5f, dir, length);
        }
    }
}
