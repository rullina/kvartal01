using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>Летящая пуля (class Bullet в ballistics.gd). Числа настроек double, как float в GDScript.</summary>
    public sealed class Bullet
    {
        public Vec3 Pos;
        public Vec3 Vel;
        public double Gravity;
        public double Drag;
        public double Damage;
        public string Source;
        public bool Tracer;
        public double Age;
        public bool FromPlayer;
        public bool Whizzed;
    }

    /// <summary>Положение трассера на отрезке (_place_tracer): центр, направление, длина.</summary>
    public readonly struct TracerPlacement
    {
        public readonly Vec3 Center;
        public readonly Vec3 Direction;
        public readonly float Length;

        public TracerPlacement(Vec3 center, Vec3 direction, float length)
        {
            Center = center; Direction = direction; Length = length;
        }

        /// <summary>Длина max(0.3, min(6, |ab|·1.4)), центр сдвинут от b назад на полдлины. Толщина 0.025 м.</summary>
        public static TracerPlacement Between(Vec3 a, Vec3 b)
        {
            float length = System.Math.Max(0.3f, System.Math.Min(6.0f, a.DistanceTo(b) * 1.4f));
            Vec3 dir = (b - a).Normalized();
            return new TracerPlacement(b - dir * length * 0.5f, dir, length);
        }
    }
}
