using System;

namespace Kvartal.Vehicles.Drive
{
    // SI units. The road and body probes still compete at their original heights.
    // Only the winning earth contact can yield under the suspension.
    internal static class MudContact
    {
        internal const double MinLoad = 40.0;
        internal const double MaxSink = .108;

        internal static double Grip(double dry, double mud) =>
            Mathf.Lerp(dry, Math.Min(.28, dry * .58), mud);

        internal static double Support(Wheel w, double previousLoad, double preload,
            double best, double droop, double scale, double dt)
        {
            // Last solved load includes anti-roll. No dependence on the number of rays.
            // Do not drop an already compressed spring straight back onto the surface.
            double load = previousLoad >= MinLoad ? previousLoad : 0;
            // 3 kN is one nominal contact. Heavier vehicles leave deeper marks.
            double pressure = Mathf.Clamp(load / Math.Max(3000, .70 * preload), 0, 1.8);
            double target = Math.Min(MaxSink, (.052 + .048 * w.Rut) *
                Math.Sqrt(pressure) * w.Mud * Mathf.Clamp(scale, .5, 1.4));
            double distance = target - w.MudSink;
            double rate = distance > 0 ? .158 : .208;
            double step = distance * (1 - Math.Exp(-dt / (distance > 0 ? .205 : .155)));
            w.MudSink += Mathf.Clamp(step, -rate * dt, rate * dt);
            w.MudSink = Math.Min(w.MudSink, Math.Max(0, best + droop - .002));
            if (target == 0 && w.MudSink < .0001) w.MudSink = 0;
            w.Settling = Math.Abs(w.MudSink - target) > .0008;
            return best - w.MudSink;
        }

        internal static double Resistance(Wheel w) => w.LoadN * w.Mud * (.082 + .014 * w.Rut);

        // The soil wedge resists translation even when drive saturates the contact.
        // Its impulse cannot reverse the velocity at a standstill.
        internal static double Drag(Wheel w, double vx, double normalMass, double dt) =>
            Math.Sign(vx) * Math.Min(Math.Abs(vx) * normalMass * .24 / dt,
                Resistance(w));

        // Wheel speed is signed tread speed in m/s. Only untransmitted drive force
        // spins a tyre up. Braking continues to use the original friction solver.
        // Include any signed drive shortfall from a torque-limited differential in excessN.
        internal static double Tread(Wheel w, double vx, double drive, double excessN,
            double baseSpeed, bool braking, double dt, double speedLimit)
        {
            if (braking || drive == 0 || w.Mud <= 0 || w.LoadN < MinLoad)
            {
                w.ShearSpeed = 0;
                if (braking && w.Mud > 0)
                    return Math.Sign(vx) * Mathf.Clamp(Math.Sign(vx) * baseSpeed, 0, Math.Abs(vx));
                return baseSpeed;
            }
            double sign = Math.Sign(drive);
            double surplus = Math.Max(0, sign * excessN);
            // Effective rotational mass against viscous shear, exact relaxation.
            // Use the same sign for reverse and the same speed for RPM and visible roll.
            double terminal = sign * Math.Min(8.4, surplus / 104);
            w.ShearSpeed += (terminal - w.ShearSpeed) * (1 - Math.Exp(-dt / .135));
            double room = Math.Max(0, speedLimit - sign * vx);
            w.ShearSpeed = sign * Mathf.Clamp(w.ShearSpeed * sign, 0, room);
            return Mathf.Lerp(baseSpeed, vx + w.ShearSpeed, w.Mud);
        }

        internal static void Release(Wheel w)
        {
            w.Mud = w.Rut = w.MudSink = w.GroundSpeed = w.ShearSpeed = 0;
            w.Settling = false;
        }
    }
}
