using System;

namespace Kvartal.Vehicles.Drive
{
    // Firm road and loose shoulders. Preserve the wet-road and mud paths.
    // Visual tread speed only. The differential has already set the force on both tyres.
    internal static class DryAxleSpin
    {
        // Allow roundoff from converting force to axle torque and back.
        private const double ToleranceN = 1e-6;

        internal static bool IsLimiting(Wheel w, double drive, double limit) =>
            (w.Surface == (int)DriveSurface.Dry || w.Surface == (int)DriveSurface.Grass ||
                w.Surface == (int)DriveSurface.Dirt) && w.Mud == 0 && w.MudSink == 0 &&
            w.LoadN >= MudContact.MinLoad && Math.Abs(drive) + ToleranceN >= limit;

        internal static double Tread(Wheel w, double drive, double wanted, double limit,
            double slipRange, double speedLimit)
        {
            double missed = Math.Abs(wanted) - Math.Abs(drive);
            if (missed <= ToleranceN) return w.Speed;

            // Reuse the dry slip scale. Do not add to existing combined slip or
            // slow the wheel down if the road already exceeds the gearing limit.
            double sign = Math.Sign(drive);
            double slip = Math.Min(1, missed / limit) * slipRange;
            double target = Math.Min(speedLimit, sign * w.GroundSpeed + slip);
            return sign * Math.Max(sign * w.Speed, target);
        }
    }
}
