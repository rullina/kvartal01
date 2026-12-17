using System;
using Kvartal.Core.State;

namespace Kvartal.Story.FreeRoam
{
    // scripts/arrival/free_roam.gd + niva.gd. Godot axes, metres, radians, vertical FOV in degrees.
    public readonly struct ArrivalFrame
    {
        public static readonly Vec3 Park = new Vec3(13.5f, 0.049f, 20.85f);
        public static readonly Vec3 Feet = new Vec3(Park.X + 1.5f, Park.Y + 0.12f, Park.Z - 0.3f);
        public const float Yaw = 0, Pitch = -0.06f;
        public readonly Vec3 Car, Camera, Target;
        public readonly float Fov, Wheel, Bounce, Tilt, StopLight, Lid, BootLight;
        public readonly float Progress, Brake;

        ArrivalFrame(Vec3 car, Vec3 offset, Vec3 target, double fov, double distance,
            double progress, double brake, double boot, bool parked)
        {
            Car = car;
            Camera = new Vec3(car.X + offset.X, car.Y + offset.Y, car.Z + offset.Z);
            Target = new Vec3(car.X + target.X, car.Y + target.Y, car.Z + target.Z);
            Fov = (float)fov;
            Progress = (float)progress;
            Brake = (float)brake;
            Wheel = (float)(-distance / 0.349);
            Bounce = (float)(0.008 * Math.Sin(distance * 3.3) * (1 - progress * progress));
            Tilt = (float)(-0.031 * brake);
            // vehicles/drive/view.gd takes over the rear lights at seat installation.
            StopLight = parked ? 0 : (float)(0.7 + 2.3 * brake);
            Lid = (float)(-1.755 * boot);
            BootLight = (float)(1.45 * boot);
        }

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Clamp((x - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }

        static Vec3 V(double x, double y, double z) => new Vec3((float)x, (float)y, (float)z);

        internal static ArrivalFrame Drive(double u)
        {
            double d = 17 * (1.5 * u - 0.5 * u * u * u);
            var car = V(Park.X, Park.Y, Park.Z + (float)(17 - d));
            double brake = Smooth(0.62, 0.87, u) * (1 - Smooth(0.89, 1, u));
            if (u < 0.4)
                return new ArrivalFrame(car, V(-3.12-u, 0.82+u, -4.18+u), V(0, 0.8, 0),
                    35, d, u, brake, 0, false);
            double k = Smooth(0.4, 1, u);
            return new ArrivalFrame(car, V(2.75-1.13*k, 1.93-0.32*k, 6.15-0.85*k),
                V(-0.28, 1.58, -1.37), 47, d, u, brake, 0, false);
        }

        internal static ArrivalFrame Reveal(double age)
        {
            double k = Smooth(0, 1.05, age);
            return new ArrivalFrame(Park, V(1.62-1.5*k, 1.61-0.13*k, 5.3-2.18*k),
                V(-0.28+0.28*k, 1.58-0.61*k, -1.37+2.62*k), 47-4*k, 17, 1, 0, k, true);
        }
    }
}
