using System;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    // Where a fallen body may stand up: on ground, clear of walls and props, and on the body's side of them.
    // The queries come from the host, so any physics engine can answer them.
    internal static class StandSpot
    {
        public delegate bool Ground(Vec3 above, out float height);

        const float Ring = .25f;
        const int Rings = 6, Directions = 16;

        public static bool TryFind(Vec3 body, Ground ground, Func<Vec3, bool> free,
            Func<Vec3, Vec3, bool> reachable, out Vec3 feet)
        {
            for (int ring = 0; ring <= Rings; ++ring)
            for (int i = 0; i < (ring == 0 ? 1 : Directions); ++i)
            {
                double angle = i * 2 * Math.PI / Directions;
                var at = body + new Vec3((float)Math.Cos(angle), 0, (float)Math.Sin(angle)) * (ring * Ring);
                if (!ground(at, out float height)) continue;
                feet = at.WithY(height);
                // Knee height on the far side: a wall between the body and the spot rejects it.
                if (free(feet) && reachable(body, feet + Vec3.Up * .45f)) return true;
            }
            feet = body;
            return false;
        }
    }
}
