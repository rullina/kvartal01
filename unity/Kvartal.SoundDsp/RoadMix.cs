using Kvartal.Contracts;
using System;

namespace Kvartal.SoundDsp
{
    /// <summary>Road noise (up to two strips on different sides) and suspension impacts from scripts/sound/car/road.gd.</summary>
    public sealed class RoadMix
    {
        static readonly string[] Tracks = { Clips.Asphalt, Clips.Wet, Clips.Grass, Clips.Gravel };
        static readonly Vec4 Level = new Vec4(0.20f, 0.25f, 0.28f, 0.39f);

        public Vec4 Gain;
        public Vec4 Lateral;
        public double Cooldown;
        public Vec4 LastTravel;
        public int Previous;

        public void Drive(IAudioOut o, ICarTelemetry car, double dt)
        {
            Cooldown = Math.Max(0.0, Cooldown - dt);
            var weights = new Vec4();
            var offsets = new Vec4();
            double speed = car.GroundSpeed;
            var wheels = car.Wheels;
            for (int i = 0; i < wheels.Count; i++)
            {
                WheelState w = wheels[i];
                if (!w.Touching)
                {
                    Previous &= ~(1 << i);
                    continue;
                }
                double loadShare = GdMath.Clamp(w.LoadN / (car.Mass * 9.81), 0.0, 0.5);
                weights[w.Surface] = (float)(weights[w.Surface] + loadShare);
                offsets[w.Surface] = (float)(offsets[w.Surface] + w.Hub.X * loadShare);
                if ((Previous & (1 << i)) != 0 && speed > 1.5)
                {
                    double rise = (w.Travel - LastTravel[i]) / Math.Max(dt, 0.001);
                    if (rise > 0.72 && w.Travel > 0.018)
                        Bump(o, w.Hub, rise);
                }
                LastTravel[i] = (float)w.Travel;
                Previous |= 1 << i;
            }
            for (int i = 0; i < 4; i++)
                if (weights[i] > 0.001)
                    Lateral[i] = (float)GdMath.Lerp(Lateral[i], (double)offsets[i] / weights[i], 1.0 - Math.Exp(-dt * 12.0));
            Mix(o, dt, speed, weights);
        }

        public void Mix(IAudioOut o, double dt, double speed, Vec4 weights)
        {
            double fast = GdMath.Smoothstep(0.0, 27.0, speed);
            double level = GdMath.Smoothstep(0.18, 3.8, speed) * (0.46 + 0.54 * Math.Sqrt(fast));
            for (int i = 0; i < 4; i++)
            {
                double target = level * Level[i] * Math.Sqrt(Math.Min(weights[i], 1.0));
                Gain[i] = (float)GdMath.Lerp(Gain[i], target, 1.0 - Math.Exp(-dt * 15.0));
                o.Layer(Tracks[i], new Vec3(Lateral[i], 0.17f, 0f), Gain[i], 0.72 + 0.58 * Math.Sqrt(fast));
            }
        }

        public void Bump(IAudioOut o, Vec3 at, double rate)
        {
            if (Cooldown > 0.0)
                return;
            Cooldown = 0.115;
            double k = GdMath.Smoothstep(0.7, 2.5, rate);
            o.Shot(Clips.Bump, at, -12.0 + 9.0 * k, 0.90 + 0.18 * k, Buses.Cars);
            o.Shot(Clips.Spring, at, -13.0 + 6.0 * k, 0.95 + 0.10 * k, Buses.Cars);
        }
    }
}
