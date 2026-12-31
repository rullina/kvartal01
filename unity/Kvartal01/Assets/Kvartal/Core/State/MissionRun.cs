using System;

namespace Kvartal.Core.State
{
    /// <summary>Only completed legs persist. The player can leave the route and return.</summary>
    public sealed class MissionRun
    {
        public const int Start = 0, Door = 1, Range = 2, Complete = 3;
        public const float StopRadius = 2.5f, LineRadius = 1.6f;
        public int Checkpoint { get; private set; }
        public int RestartPoint => Checkpoint == Complete ? Start : Checkpoint;
        public bool AtLine { get; private set; }
        public bool DrivingNiva { get; private set; }
        long lastProjectileBeforeLine;

        public MissionRun(int checkpoint)
        {
            if (checkpoint < Start || checkpoint > Complete)
                throw new ArgumentOutOfRangeException(nameof(checkpoint));
            Checkpoint = checkpoint;
        }

        public void Observe(bool drivingNiva, bool onFoot, float lineDistance, long firedCount)
        {
            DrivingNiva = drivingNiva;
            if (Checkpoint == Start && drivingNiva) Checkpoint = Door;
            if (Checkpoint != Range || AtLine || !onFoot || drivingNiva) return;
            if (lineDistance >= 0 && lineDistance <= LineRadius)
            {
                AtLine = true;
                lastProjectileBeforeLine = firedCount;
            }
        }

        // The pilot emits Exited only for a successful, stationary exit.
        public bool Exit(float stopDistance)
        {
            bool arrived = Checkpoint == Door && DrivingNiva &&
                stopDistance >= 0 && stopDistance <= StopRadius;
            DrivingNiva = false;
            if (arrived) Checkpoint = Range;
            return arrived;
        }

        // The ID belongs to the impacting projectile. A later miss must not qualify an earlier hit.
        public bool Hit(bool onFoot, long projectileId, bool practicePlate, string source, double damage)
        {
            if (Checkpoint != Range || !AtLine || !onFoot || projectileId <= lastProjectileBeforeLine ||
                !practicePlate || source != "rifle" || !double.IsFinite(damage) || damage <= 0)
                return false;
            Checkpoint = Complete;
            return true;
        }
    }
}
