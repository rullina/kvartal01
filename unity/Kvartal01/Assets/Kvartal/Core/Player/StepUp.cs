using System.Numerics;

namespace Kvartal.Core.Player
{
    /// <summary>Probe result includes contact normal and distance traveled before contact.</summary>
    public readonly struct StepHit
    {
        public bool Collided { get; }
        public Vector3 Normal { get; }
        public float TravelLength { get; }

        public StepHit(bool collided, Vector3 normal, float travelLength)
        {
            Collided = collided;
            Normal = normal;
            TravelLength = travelLength;
        }

        public static StepHit None => new StepHit(false, Vector3.Zero, 0);
    }

    /// <summary>Player capsule probes for automatic stepping (Godot test_move).</summary>
    public interface IStepProbe
    {
        /// <summary>
        /// Sweep from the player's feet + offset along motion without moving the body. Report first contact.
        /// maxCollisions limits the contacts considered as in Godot.
        /// </summary>
        StepHit TestMove(Vector3 offset, Vector3 motion, int maxCollisions);

        /// <summary>Raise the player vertically in meters.</summary>
        void Raise(float meters);
    }

    /// <summary>
    /// Automatically step over ledges and thresholds up to 0.3 m (rules §5.3, scripts/player.gd::_step_up).
    /// Probe order and parameters match Godot.
    /// </summary>
    public static class StepUp
    {
        public const float StepHeight = 0.3f;
        /// <summary>Camera catch-up speed in m/s.</summary>
        public const double EaseSpeed = 2.6;
        public const float Lift = 0.004f;
        public const float MinRise = 0.02f;

        /// <summary>Return step height (0 for no step). For a successful step, probe.Raise has already raised the player.</summary>
        public static float TryStep(bool grounded, float velocityY, double prone, Vector3 wish, IStepProbe probe)
        {
            if (!grounded || velocityY > 0.5f || prone > 0.2 || wish.Length() < 0.3f)
                return 0;

            Vector3 dir = Vector3.Normalize(wish) * 0.2f;
            var ahead = probe.TestMove(Vector3.Zero, dir, 2);
            if (!ahead.Collided)
                return 0;
            if (ahead.Normal.Y > 0.7f)
                return 0; // floor_max_angle handles gentle slopes
            if (probe.TestMove(Vector3.Zero, new Vector3(0, StepHeight, 0), 1).Collided)
                return 0; // low ceiling overhead
            var up = new Vector3(0, StepHeight, 0);
            if (probe.TestMove(up, dir, 1).Collided)
                return 0; // obstacle higher than StepHeight
            var down = probe.TestMove(up + dir, new Vector3(0, -StepHeight, 0), 1);
            if (!down.Collided)
                return 0; // no ground beyond the edge
            if (down.Normal.Y < 0.7f)
                return 0;
            float rise = StepHeight - down.TravelLength;
            if (rise < MinRise)
                return 0;
            probe.Raise(rise + Lift);
            return rise;
        }
    }
}
