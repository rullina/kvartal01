using System;
using System.Numerics;

namespace Kvartal.Vehicles.Drive
{
    /// <summary>
    /// Vehicle specifications (port of spec.gd). SI units. Origin at the wheelbase midpoint projected onto the road, nose -Z.
    /// Defaults to the Niva (niva.tres). <see cref="Uaz"/> is the heavy test vehicle (uaz.tres).
    /// </summary>
    public sealed class DriveSpec
    {
        // Body
        public double Kg = 1210.0;
        public Vector3 Size = new Vector3(1.68f, 1.64f, 3.74f);
        public double Wheelbase = 2.20;
        /// <summary>Track width. [0] is left (front left, rear left), [1] right, as indexed by i%2 in the original.</summary>
        public Vector2 Tracks = new Vector2(1.43f, 1.40f);
        public double Radius = 0.346;
        public double HalfWidth = 0.095;
        public Vector3 Com = new Vector3(0f, 0.60f, -0.10f);
        public double MaxSteerDeg = 28.0;
        /// <summary>Steering allowed past the angle that uses all the dry grip at the current speed.</summary>
        public double SteerSlipDeg = 1.0;

        // Drivetrain
        public double FrontShare = 0.5;
        public double[] Gears = { 3.67, 2.10, 1.36, 1.0, 0.82 };
        public double Reverse = 3.53;
        public double Transfer = 1.2;
        public double FinalDrive = 3.9;
        public double Efficiency = 0.83;
        /// <summary>Torque curve (rpm, N·m).</summary>
        public Vector2[] Torque =
        {
            new Vector2(850, 78), new Vector2(1800, 104), new Vector2(3200, 127),
            new Vector2(4200, 121), new Vector2(5200, 109), new Vector2(6000, 0),
        };
        public double EngineBrake = 16.0;

        // Suspension [0] front, [1] rear
        public double Bump = 0.115;
        public double Droop = 0.15;
        public Vector2 Spring = new Vector2(25500f, 22300f);
        public double Compression = 2350.0;
        public double Rebound = 3350.0;
        public double BumpStop = 98000.0;
        public Vector2 Antiroll = new Vector2(7200f, 3300f);

        // Brakes and tires
        public double Brakes = 12600.0;
        public double Bias = 0.67;
        public double Handbrake = 8400.0;
        /// <summary>Brake pressure rise and release per second; 1 is the full pedal.</summary>
        public double BrakeApply = 5.0;
        public double BrakeRelease = 10.0;
        /// <summary>Tyre grip by <see cref="DriveSurface"/>. Above about 0.95 dry the car rolls over in sharp turns.</summary>
        public double[] Grip = { 0.85, 0.65, 0.44, 0.56 };
        public double[] Rolling = { 0.017, 0.021, 0.068, 0.046 };
        public double CornerStiffness = 9.5;
        public double Slide = 0.83;

        // Punctured tyre: lost radius (m), share of grip left, extra rolling resistance
        public double FlatDrop = 0.07;
        public double FlatGrip = 0.55;
        public double FlatRolling = 0.16;
        /// <summary>Velocity change loaded onto one front corner that bursts its tyre, m/s.</summary>
        public double TyreBurstDv = 7.0;

        // Engine damage: derating starts, power left just before failure, failure
        public double EngineHurt = 0.28;
        public double EngineLimp = 0.35;
        public double EngineFail = 0.85;

        // Toe angle after impact
        public double ToeThreshold = 2.2;
        public double ToeSevere = 8.0;
        public double ToeLimitDeg = 8.0;

        public static DriveSpec Niva() => new DriveSpec();

        public static DriveSpec Uaz() => new DriveSpec
        {
            Kg = 1845.0,
            Size = new Vector3(1.81f, 2.02f, 4.10f),
            Wheelbase = 2.38,
            Tracks = new Vector2(1.445f, 1.445f),
            Radius = 0.37,
            Com = new Vector3(0f, 0.77f, -0.08f),
            FrontShare = 0.0,
            Gears = new[] { 4.155, 2.265, 1.428, 1.0, 0.88 },
            Transfer = 1.0,
            FinalDrive = 4.625,
            Torque = new[] { new Vector2(850, 120), new Vector2(1800, 185), new Vector2(3000, 210), new Vector2(4400, 183), new Vector2(5600, 0) },
            Spring = new Vector2(37800f, 35200f),
            Compression = 3400.0,
            Rebound = 4600.0,
            Antiroll = new Vector2(9000f, 4500f),
            Brakes = 18100.0,
        };

        /// <summary>Engine torque at a given rpm, linearly interpolated along the curve and zero outside it.</summary>
        public double Nm(double rpm)
        {
            for (int i = 1; i < Torque.Length; i++)
            {
                var lo = Torque[i - 1];
                var hi = Torque[i];
                if (rpm <= hi.X)
                    return Mathf.Lerp(lo.Y, hi.Y, Mathf.Clamp(Mathf.InverseLerp(lo.X, hi.X, rpm), 0, 1));
            }
            return 0.0;
        }
    }
}
