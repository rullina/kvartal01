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

        /// <summary>
        /// Signed torque on each half-shaft, limited by the weaker contact.
        /// Braking, rolling resistance and combined slip remain in the tyre solver.
        /// </summary>
        internal static double OpenHalfShaftNm(DriveSpec spec, double axleNm,
            Wheel left, bool leftFlat, Wheel right, bool rightFlat)
        {
            double limit = Math.Min(CapacityNm(spec, left, leftFlat), CapacityNm(spec, right, rightFlat));
            return Mathf.Clamp(axleNm * 0.5, -limit, limit);
        }
    }
}
