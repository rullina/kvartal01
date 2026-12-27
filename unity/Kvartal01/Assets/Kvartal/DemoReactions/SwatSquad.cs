using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.EnemyBrain;

namespace Kvartal.DemoReactions
{
    // What officers of one encounter tell each other: claimed positions, sightings and who is firing.
    // Each still decides alone. A report carries a point, never the player.
    internal sealed class SwatSquad
    {
        public const int Shooters = 2;
        const float Spacing = 2.2f;

        readonly List<SwatMind> members = new List<SwatMind>();
        readonly Dictionary<SwatMind, Vec3> claims = new Dictionary<SwatMind, Vec3>();
        readonly List<SwatMind> firing = new List<SwatMind>();

        public void Join(SwatMind mind)
        {
            if (!members.Contains(mind)) members.Add(mind);
        }

        public void Leave(SwatMind mind)
        {
            members.Remove(mind);
            claims.Remove(mind);
            firing.Remove(mind);
        }

        public void Claim(SwatMind mind, Vec3 point) => claims[mind] = point;
        public void Release(SwatMind mind) => claims.Remove(mind);

        // Infinity rejects a taken spot. A shared bearing on the threat costs extra, so the squad spreads.
        public float Penalty(SwatMind mind, Vec3 point, Vec3 threat)
        {
            float cost = 0;
            var bearing = (point - threat).WithY(0).Normalized();
            foreach (var claim in claims)
            {
                if (claim.Key == mind || !claim.Key.Able) continue;
                float apart = Vec3.Flat(point.X - claim.Value.X, point.Z - claim.Value.Z);
                if (apart < Spacing) return float.PositiveInfinity;
                float same = bearing.Dot((claim.Value - threat).WithY(0).Normalized());
                if (same > .9f) cost += 3;
            }
            return cost;
        }

        public bool Blocks(SwatMind mind, Vec3 from, Vec3 step)
        {
            int self = members.IndexOf(mind);
            for (int i = 0; i < self; i++)
            {
                var other = members[i];
                if (!other.Able) continue;
                var gap = (other.Position - from).WithY(0);
                if (gap.Length < .7f && gap.Dot(step) > 0) return true;
            }
            return false;
        }

        public bool TryFire(SwatMind mind)
        {
            firing.RemoveAll(m => !m.Able);
            if (firing.Contains(mind)) return true;
            if (firing.Count >= Shooters) return false;
            firing.Add(mind);
            return true;
        }

        public void HoldFire(SwatMind mind) => firing.Remove(mind);

        public void Report(SwatMind from, Vec3 point)
        {
            foreach (var other in members)
                if (other != from && other.Able) other.Told(point);
        }

        public void Situation(SwatMind mind, ref Situation situation)
        {
            if (members.Count < 2) return;
            int others = members.Count - 1, near = 0, lost = 0;
            foreach (var other in members)
            {
                if (other == mind) continue;
                if (!other.Able) lost++;
                else if (other.Position.DistanceTo(mind.Position) < 14) near++;
            }
            situation.Allies = (float)near / others;
            situation.NearbyLosses = (float)lost / others;
        }
    }
}
