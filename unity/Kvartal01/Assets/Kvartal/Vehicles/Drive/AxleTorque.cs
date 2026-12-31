using System;

namespace Kvartal.Vehicles.Drive
{
    /// <summary>Quasi-static open axle. The transfer case sets the axle demand independently.</summary>
    internal static class AxleTorque
    {
        internal const double FlatGripRatio = 0.35;

        internal static double Radius(DriveSpec spec, bool flat) =>
            flat ? spec.Radius * Chassis.FlatRadiusRatio : spec.Radius;

        // Use the final normal load after anti-roll. The tyre solver's 1 N
        // divisor floor must never create traction on an unloaded wheel.
        private static double CapacityNm(DriveSpec spec, Wheel wheel, bool flat)
        {
            if (!wheel.Touching || wheel.LoadN <= 0) return 0;
            double grip = Math.Max(0, spec.Grip[wheel.Surface]);
            grip = MudContact.Grip(grip, wheel.Mud);
            if (flat) grip *= FlatGripRatio;
            return wheel.LoadN * grip * Radius(spec, flat);
        }

        // Axle limit at the nominal rolling radius. Equal half-shaft torque means
        // the weaker tyre limits BOTH wheels, including when one tyre is flat.
        internal static double LimitN(DriveSpec spec, Wheel left, bool leftFlat, Wheel right, bool rightFlat) =>
            2 * Math.Min(CapacityNm(spec, left, leftFlat), CapacityNm(spec, right, rightFlat)) / spec.Radius;

        // Quasi-static symmetric centre. Shift only the untransmitted demand to
        // the other axle. If neither axle has reserve the excess remains slip.
        internal static double TransferN(double halfDemand, double frontLimit, double rearLimit)
        {
            double n = Math.Abs(halfDemand);
            if (frontLimit < n && rearLimit > n)
                return Math.Sign(halfDemand) * Math.Min(n - frontLimit, rearLimit - n);
            if (rearLimit < n && frontLimit > n)
                return -Math.Sign(halfDemand) * Math.Min(n - rearLimit, frontLimit - n);
            return 0;
        }
    }
}
