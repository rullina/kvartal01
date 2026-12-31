namespace Kvartal.Game.Predators
{
    // Yard-local coordinates. Leave the school, car, firing line and driving route open.
    public static class PredatorTerritory
    {
        public static bool Contains(bool wolf, float x, float z, bool pursuing)
        {
            if (wolf)
                return z >= -34.4f && z <= (pursuing ? -12.8f : -15f) &&
                    System.Math.Abs(x) <= (z < -28f ? 5.6f : 2.6f);

            return x >= -8.3f && x <= (pursuing ? -.6f : -2.6f) &&
                z >= (pursuing ? -.5f : 1.5f) && z <= 12.3f;
        }

        public static bool InView(float dx, float dz, float forwardX, float forwardZ,
            float range, float minCos)
        {
            float distance2 = dx * dx + dz * dz;
            if (!(distance2 <= range * range)) return false;
            // A nearby player can be noticed from behind. Still require LOS and a facing bite.
            return distance2 < 1.6f * 1.6f ||
                dx * forwardX + dz * forwardZ >= minCos * System.Math.Sqrt(distance2);
        }
    }
}
