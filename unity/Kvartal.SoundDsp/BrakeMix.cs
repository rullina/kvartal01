using Kvartal.Contracts;
using System;

namespace Kvartal.SoundDsp
{
    /// <summary>scripts/sound/car/brakes.gd models pedal-driven pad noise, tire squeal and skidding on loss of traction, and the handbrake.</summary>
    public sealed class BrakeMix
    {
        public static readonly Vec3 Front = new Vec3(0f, 0.32f, -1.1f);
        public static readonly Vec3 Rear = new Vec3(0f, 0.32f, 1.1f);
        static readonly Vec3 HandPoint = new Vec3(0f, 0.74f, 0.18f);

        public bool Hand;
        public double Pads;
        public double Corner;
        public double Skid;

        public void Drive(IAudioOut o, ICarTelemetry car, double dt)
        {
            if (car.Hand != Hand)
            {
                Hand = car.Hand;
                o.Shot(Hand ? Clips.HandUp : Clips.HandDown, HandPoint, -8.0, 1.0, Buses.Cars);
            }
            double lateral = 0.0;
            double sliding = 0.0;
            var wheels = car.Wheels;
            for (int i = 0; i < wheels.Count; i++)
            {
                WheelState w = wheels[i];
                if (!w.Touching || w.Surface > 1)
                    continue;
                double weight = GdMath.Smoothstep(0.0, car.Mass * 1.8, w.LoadN);
                if (w.Surface == 1)
                    weight *= 0.62;
                double side = GdMath.Smoothstep(0.075, 0.29, Math.Abs(w.SlipAngle));
                lateral = Math.Max(lateral, weight * side * GdMath.Smoothstep(0.0, 0.42, w.Slip));
                sliding = Math.Max(sliding, weight * GdMath.Smoothstep(0.07, 0.72, Math.Abs(w.SlipRatio)));
            }
            Mix(o, dt, car.GroundSpeed, car.Contacts ? car.Brake : 0.0, lateral, sliding);
        }

        public void Mix(IAudioOut o, double dt, double speed, double pressure, double side = 0.0, double lockUp = 0.0)
        {
            double roll = GdMath.Smoothstep(0.13, 1.15, speed);
            double hard = GdMath.Smoothstep(0.8, 4.0, speed);
            double friction = pressure * roll * (1.0 - 0.68 * GdMath.Smoothstep(2.0, 10.0, speed));
            Pads = GdMath.Lerp(Pads, friction, 1.0 - Math.Exp(-dt * 20.0));
            Corner = GdMath.Lerp(Corner, side * hard, 1.0 - Math.Exp(-dt * 16.0));
            Skid = GdMath.Lerp(Skid, lockUp * hard, 1.0 - Math.Exp(-dt * 22.0));
            double fast = GdMath.Smoothstep(0.0, 25.0, speed);
            o.Layer(Clips.Pads, Front, Pads * 0.14, 0.69 + 0.1 * fast + 0.055 * Pads);
            o.Layer(Clips.Corner, Rear, Corner * 0.44 * (1.0 - 0.45 * Skid), 0.79 + 0.18 * fast + 0.08 * Corner);
            o.Layer(Clips.Skid, Rear, Skid * 0.51, 0.74 + 0.27 * fast + 0.06 * Skid);
        }
    }
}
