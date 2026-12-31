using System;
using System.Numerics;

namespace Kvartal.Vehicles.Niva
{
    /// <summary>Car-local metres, nose −Z. Masks use chassis order FL, RL, FR, RR.</summary>
    public sealed class NivaMechanics
    {
        double leftBend, rightBend;

        public int FlatMask { get; private set; }
        public int BrokenLampMask { get; private set; }
        public double EngineLoss { get; private set; }

        /// <summary>Steering bias towards the damaged side, −1 left to +1 right.</summary>
        public double Pull => G.Clamp(rightBend - leftBend + FlatBias(4, 8) - FlatBias(1, 2), -1, 1);

        internal void BreakHeadlamp(bool left) => BrokenLampMask |= left ? 1 : 4;

        double FlatBias(int front, int rear) =>
            ((FlatMask & front) != 0 ? .35 : 0) + ((FlatMask & rear) != 0 ? .15 : 0);

        public void Reset()
        {
            leftBend = rightBend = EngineLoss = 0;
            FlatMask = BrokenLampMask = 0;
        }

        // Bound hits to the body and wheels. These comparisons also reject NaN coordinates.
        static bool OnCar(Vector3 p) =>
            Math.Abs(p.X) <= .9f && p.Y >= 0 && p.Y <= 1.65f && Math.Abs(p.Z) <= 1.95f;

        static int Corner(Vector3 p) => 1 << ((p.X > 0 ? 2 : 0) + (p.Z > 0 ? 1 : 0));

        /// <summary>Horizontal impact delta-V in m/s. Small dents leave the drivetrain intact.</summary>
        public void Impact(Vector3 local, double deltaV, bool spansBumper = false)
        {
            // Two loaded rails share a broad impact. A single corner takes the full load.
            if (spansBumper)
            {
                local.X = 0;
                deltaV *= .5;
            }
            if (!(deltaV > 2.2) || double.IsInfinity(deltaV) || !OnCar(local) || local.Y > 1.15f) return;

            float x = Math.Abs(local.X), z = Math.Abs(local.Z);
            if (local.Z <= -.75f)
            {
                // Match DriveSpec.Niva's 2.2–8 m/s toe range. Accumulate each tie rod independently.
                double bend = G.Smoothstep(2.2, 8, deltaV) * G.Smoothstep(.25, .65, x);
                if (local.X < 0) leftBend = Math.Min(1, leftBend + bend);
                else rightBend = Math.Min(1, rightBend + bend);

                double crush = G.Smoothstep(5, 18, deltaV) * (1 - .6 * G.Smoothstep(.25, .75, x));
                EngineLoss = Math.Min(1, EngineLoss + crush);
            }

            if (deltaV >= 5 && z >= 1.4f && x >= .32f) BrokenLampMask |= Corner(local);
            if (deltaV >= 8 && z >= .75f && x >= .55f && local.Y <= .8f) FlatMask |= Corner(local);
        }

        /// <summary>Use the actual hit point. Wheels are rays and lamps sit behind or beyond the box ends.</summary>
        public void Shot(Vector3 local, double damage)
        {
            if (!(damage > 0) || double.IsInfinity(damage) || !OnCar(local)) return;

            float x = Math.Abs(local.X), z = Math.Abs(local.Z);
            // DriveSpec.Niva hubs, with clearance for the box side at x = ±.79 m.
            float dy = local.Y - .346f, dz = z - 1.10f;
            if (Math.Abs(x - (local.Z < 0 ? .715f : .700f)) <= .13f && dy * dy + dz * dz <= .346f * .346f)
            {
                if (damage >= 10) FlatMask |= Corner(local);
                return;
            }

            // Project the rig's headlamp and tail lamp centres onto the collider.
            float lampX = local.Z < 0 ? .571f : .470f;
            if (z >= 1.55f && Math.Abs(x - lampX) <= .17f && Math.Abs(local.Y - .70f) <= .16f)
            {
                if (damage >= 5) BrokenLampMask |= Corner(local);
                return;
            }

            // Central grille and hood. Four standard 25-point hits stop the engine.
            if (local.Z <= -.85f && x <= .45f && local.Y >= .4f)
                EngineLoss = Math.Min(1, EngineLoss + damage / 100);
        }
    }
}
