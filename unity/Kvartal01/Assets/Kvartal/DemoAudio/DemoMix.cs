using System;

namespace Kvartal.DemoAudio
{
    // Read-only projections of locomotion into sound. No control or simulation input writes.
    public enum Footing { Hard, Grass, Gravel }
    public enum RoadBed { Paved, Loose }

    public sealed class StepClock
    {
        private bool primed;
        private float lastX, lastZ, carry;
        public void Reset() { primed = false; carry = 0f; }

        public bool Advance(float x, float z, bool grounded, bool seated, float stride, float jumpCut)
        {
            if (!grounded || seated || !Mix.Finite(x) || !Mix.Finite(z)) { Reset(); return false; }
            float dx = x - lastX, dz = z - lastZ;
            lastX = x; lastZ = z;
            if (!primed) { primed = true; return false; }
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            if (!Mix.Finite(jumpCut)) jumpCut = 3f;
            if (!Mix.Finite(stride)) stride = .78f;
            if (!Mix.Finite(distance) || distance > Math.Max(.1f, jumpCut)) { carry = 0; return false; }
            if (distance < .0001f) return false; // Ignore submillimetre transform noise.
            carry += distance;
            float interval = Math.Max(.15f, stride);
            if (carry < interval) return false;
            carry %= interval; // At most one onset per sample; no "catch-up" burst after a hitch.
            return true;
        }
    }

    public struct VehicleMix
    {
        public float Motor, MotorPitch, Road, RoadPitch, Brake, Blend;
    }

    public static class Mix
    {
        public const float BedMax = .14f, StepMax = .20f, MotorMax = .22f, RoadMax = .16f, BrakeMax = .11f;
        public static bool Finite(float x) { return !float.IsInfinity(x) && !float.IsNaN(x); }
        public static float Unit(float x) { return Finite(x) ? Math.Max(0f, Math.Min(1f, x)) : 0f; }
        // Input: signed metres/second, gear (-1/0/1..5), actual normalized brake command.
        public static VehicleMix Vehicle(bool driver, float speed, int gear, float brake, bool contact, bool cabin) =>
            Vehicle(driver, speed, gear, brake, contact, cabin, null);

        public static VehicleMix Vehicle(bool driver, float speed, int gear, float brake, bool contact, bool cabin,
                                         float? engineRpm)
        {
            var m = new VehicleMix { MotorPitch = 1f, RoadPitch = 1f, Blend = cabin ? .18f : 1f };
            if (!driver || !Finite(speed)) return m;
            speed = Math.Abs(speed);
            int ratio = Math.Max(1, Math.Min(5, gear));
            float level = Unit(speed / (4f * ratio + 2f));
            float roll = Unit((speed - .35f) / 11f);
            m.Motor = (.10f + (MotorMax - .10f) * level) * (cabin ? .78f : 1f);
            // Chassis RPM already includes the transfer range and the transient through a shift.
            float rev = level;
            if (engineRpm is float rpm)
            {
                if (!Finite(rpm) || rpm <= 0f) m.Motor = 0f;
                rev = Unit((rpm - 850f) / (6100f - 850f));
            }
            m.MotorPitch = .80f + .74f * rev;
            m.Road = contact ? RoadMax * roll * (cabin ? .48f : 1f) : 0f;
            m.RoadPitch = .78f + .53f * roll;
            m.Brake = contact ? BrakeMax * Unit(brake) * Unit((speed - .5f) / 3f) * (cabin ? .54f : 1f) : 0f;
            return m;
        }
    }
}
