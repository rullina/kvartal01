using System;

namespace Kvartal.Vehicles.Drive
{
    internal static class SteeringResponse
    {
        // At speed the available angle shrinks faster than the steering rate.
        // Give a full key press at least 200 ms from centre to lock at constant speed.
        private const double MinimumLockTime = 0.20;

        // Lateral load transfer grows with centre-of-mass height. Allow a margin for
        // body roll only where dry grip can approach the static wheel-lift threshold.
        private static double DriverLimit(DriveSpec spec, double speed, double limit)
        {
            double halfTrack = 0.5 * Math.Min(spec.Tracks.X, spec.Tracks.Y);
            double usableHalfTrack = 0.8 * halfTrack;
            if (spec.Com.Y * spec.Grip[0] <= usableHalfTrack) return limit;

            double lateral = 9.8 * usableHalfTrack / spec.Com.Y;
            return Math.Min(limit, Math.Atan(spec.Wheelbase * lateral / Math.Max(1.0, speed * speed)));
        }

        // Angles in radians, absolute speed in m/s.
        internal static double Step(DriveSpec spec, double current, double target, double limit,
            double speed, double dt, bool driverSteering)
        {
            double resistance = 1.0 + 0.055 * speed;
            double turn = 1.33 * dt / resistance;
            double centre = 2.1 * dt / resistance;
            bool reversing = current * target < 0;

            if (driverSteering)
            {
                limit = DriverLimit(spec, speed, limit);
                target = Mathf.Clamp(target, -limit, limit);
                double maxTurn = limit * dt / MinimumLockTime;
                // On reversal, spend only the time left after crossing centre on the new turn.
                if (maxTurn < turn && reversing && Math.Abs(current) < centre)
                    return Mathf.MoveToward(0, target, maxTurn * (1.0 - Math.Abs(current) / centre));
                turn = Math.Min(turn, maxTurn);
            }

            bool returning = reversing || Math.Abs(target) < Math.Abs(current);
            return Mathf.MoveToward(current, target, returning ? centre : turn);
        }
    }
}
