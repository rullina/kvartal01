namespace Kvartal.Game.Predators
{
    public enum PredatorPhase { Idle, Investigate, Chase, Warn, Lunge, Recover, Return }

    // All distances are in metres on the ground plane. The encounter owns visibility,
    // sound events, collision-safe motion and the final physical bite check.
    public sealed class PredatorBrain
    {
        readonly bool wolf;
        float phaseTime, memory, clueX, clueZ;

        public PredatorBrain(bool wolf) => this.wolf = wolf;

        public PredatorPhase Phase { get; private set; }
        public float Speed { get; private set; }
        public bool TryBite { get; private set; }
        public float GoalX { get; private set; }
        public float GoalZ { get; private set; }
        public float SightRange => wolf ? 21f : 15f;
        public float HearingRange => wolf ? 28f : 22f;
        public float SightCos => wolf ? .34f : .17f;
        public float ContactRange => wolf ? 1.1f : .96f;

        public void Reset()
        {
            Phase = PredatorPhase.Idle;
            TryBite = false;
            Speed = GoalX = GoalZ = phaseTime = memory = clueX = clueZ = 0f;
        }

        public void Tick(float dt, float x, float z, float homeX, float homeZ,
            bool sees, float playerX, float playerZ, bool heard, float noiseX, float noiseZ)
        {
            TryBite = false;
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            phaseTime += System.Math.Min(dt, .1f);
            memory -= dt;

            float leash = wolf ? 32f : 24f;
            bool outside = !Within(homeX, homeZ, x, z, leash);
            bool visible = sees && !outside && Within(homeX, homeZ, playerX, playerZ, leash);
            if (outside || (sees && !visible)) memory = 0f;
            if (visible || (!outside && heard && Within(homeX, homeZ, noiseX, noiseZ, leash)))
            {
                clueX = visible ? playerX : noiseX;
                clueZ = visible ? playerZ : noiseZ;
                memory = wolf ? 7f : 5f;
            }

            if (Phase == PredatorPhase.Lunge)
            {
                // Keep the original aim even if the player dodges. Cancel on occlusion.
                if (!visible || phaseTime >= .42f || Speed == 0f)
                    Set(PredatorPhase.Recover, 0f, GoalX, GoalZ);
                else if (phaseTime >= .1f && Within(x, z, playerX, playerZ, ContactRange))
                {
                    TryBite = true;
                    Speed = 0f;
                }
                return;
            }

            if (Phase == PredatorPhase.Recover && phaseTime < (wolf ? 2f : 1.6f)) return;

            if (visible)
            {
                if (!Within(x, z, playerX, playerZ, wolf ? 2.7f : 2.2f))
                    Set(PredatorPhase.Chase, wolf ? 5.8f : 4.6f, playerX, playerZ);
                else if (Phase != PredatorPhase.Warn || phaseTime < (wolf ? .55f : .7f))
                    Set(PredatorPhase.Warn, 0f, playerX, playerZ);
                else
                    Set(PredatorPhase.Lunge, wolf ? 9f : 7.4f, playerX, playerZ);
            }
            else if (memory > 0f)
            {
                float speed = Within(x, z, clueX, clueZ, .45f) ? 0f : (wolf ? 3.4f : 2.8f);
                Set(PredatorPhase.Investigate, speed, clueX, clueZ);
            }
            else if (!Within(x, z, homeX, homeZ, .45f))
                Set(PredatorPhase.Return, 2.5f, homeX, homeZ);
            else
                Set(PredatorPhase.Idle, 0f, x, z);
        }

        void Set(PredatorPhase phase, float speed, float x, float z)
        {
            if (Phase != phase) phaseTime = 0f;
            Phase = phase;
            Speed = speed;
            GoalX = x;
            GoalZ = z;
        }

        static bool Within(float x, float z, float targetX, float targetZ, float radius)
        {
            float dx = x - targetX, dz = z - targetZ;
            return dx * dx + dz * dz <= radius * radius;
        }
    }
}
