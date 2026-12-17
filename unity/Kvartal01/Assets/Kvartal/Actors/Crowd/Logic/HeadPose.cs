using System;
using Kvartal.Contracts;

namespace Kvartal.Crowd
{
    /// <summary>Входы позы сидящего гостя (поля person в audience.gd).</summary>
    public sealed class SeatedGuest
    {
        public double[][] Track;
        public double Lean, Delay, Phase;
        public Vec3 Up, Right, Axis;
        public Quat Base, Chest;
    }

    /// <summary>Поза головы и спины сидящего в animate() audience.gd: дорожка покоя, поворот на посетителя, реакция на сигнал.</summary>
    public static class HeadPose
    {
        /// <param name="cue">момент реакции (react), отрицательный — реакции не было</param>
        /// <param name="observed">гость в комнате, где сейчас посетитель (только свободная игра)</param>
        /// <param name="visitorLocal">позиция посетителя в системе скелета гостя (sk.to_local)</param>
        public static void Compute(SeatedGuest g, double elapsed, double cue, bool observed, double enteredAt, Vec3 visitorLocal,
            out Quat head, out Quat spine)
        {
            double t = elapsed + g.Phase;
            double k = cue < 0 ? 0.0 : GdMath.Smoothstep(0.0, 0.52, elapsed - cue - g.Delay);
            V2 idle = Gestures.Sample(g.Track, elapsed);
            if (observed)
            {
                double turn = GdMath.Smoothstep(0.0, 0.43, elapsed - enteredAt - g.Delay * 0.32);
                double angle = GdMath.Clampf(Math.Atan2(visitorLocal.X, visitorLocal.Z), -0.94, 0.94);
                idle = idle.Lerp(new V2((float)angle, -0.16f), (float)(turn * 0.92));
            }
            double yaw = GdMath.Lerpf(idle.X, 0.52 + 0.096 * Math.Sin(t * 0.95), k);
            double pitch = GdMath.Lerpf(idle.Y, -0.06 + 0.043 * Math.Cos(t), k);
            head = Quat.AxisAngle(g.Up.Normalized(), yaw) * Quat.AxisAngle(g.Right.Normalized(), pitch) * g.Base;
            spine = Quat.AxisAngle(g.Axis.Normalized(), g.Lean + 0.012 * Math.Sin(t * 2.0) - 0.061 * k) * g.Chest;
        }
    }
}
