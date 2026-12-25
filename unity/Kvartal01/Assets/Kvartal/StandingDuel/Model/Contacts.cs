using System;
using System.Numerics;
using static System.MathF;
using static Kvartal.Duel.Motion;

namespace Kvartal.Duel
{
    public struct Impact
    {
        public Zone Zone;
        public Result Result;
        public float Fraction, Speed, Alignment, Damage, Force;
        public Vector3 Point, Direction;
        public bool Hit => Zone != Zone.None;
    }

    internal static class Contacts
    {
        // Continuous relative sweep of two moving spheres. All centres are sampled in
        // both poses, including moving forearms. Nearest positive root wins across zones.
        public static float Sweep(Vector3 offset, Vector3 velocity, float radius)
        {
            float c = offset.LengthSquared() - radius * radius;
            float b = Vector3.Dot(offset, velocity);
            if (b >= 0) return float.PositiveInfinity;
            if (c <= 0) return 0;
            float a = velocity.LengthSquared(), disc = b * b - a * c;
            return disc < 0 ? float.PositiveInfinity : c / (-b + Sqrt(disc));
        }

        public static Impact Find(Fighter a, Fighter b, Rules rules)
        {
            if (!a.Live || a.Resolved || b.Down || ReferenceEquals(a, b)) return default;
            bool kick = a.Strike == Strike.Kick;
            Vector3 from = a.Previous.Tip(a.Strike), to = a.Body.Tip(a.Strike);
            float size = kick ? .101f : .083f;
            var best = new Impact { Fraction = float.PositiveInfinity };

            void Check(Zone zone, Vector3 old, Vector3 current, float radius)
            {
                var v = to - from - (current - old);
                float t = Sweep(from - old, v, size + radius);
                if (t > 1 || t >= best.Fraction || Vector3.Dot(to - from, a.Facing) <= 0) return;
                var d = Vector3.Normalize(v);
                var normal = old - from - v * t;
                if (normal.LengthSquared() < 1e-7f) normal = d;
                else normal = Vector3.Normalize(normal);
                best = new Impact {
                    Fraction = t, Zone = zone, Direction = d, Speed = v.Length() / Bout.Dt,
                    Alignment = Unit(Vector3.Dot(d, normal)),
                    Point = Vector3.Lerp(from, to, t) + normal * size
                };
            }

            void Arm(Zone zone, Limb p, Limb q)
            {
                for (int i = 0; i <= 5; ++i)
                    Check(zone, Vector3.Lerp(p.Joint, p.End, i * .2f),
                        Vector3.Lerp(q.Joint, q.End, i * .2f), i < 5 ? .056f : .083f);
            }

            var prev = b.Previous;
            var next = b.Body;
            Check(Zone.Head, prev.Head, next.Head, .124f);
            Check(Zone.Chest, prev.Chest + Up * .065f, next.Chest + Up * .065f, .164f);
            Check(Zone.Abdomen, prev.Chest - Up * .133f, next.Chest - Up * .133f, .159f);
            Arm(Zone.LeftArm, prev.Left, next.Left);
            Arm(Zone.RightArm, prev.RightArm, next.RightArm);
            if (!best.Hit) return default;

            // Interception depends on actual overlap first. Brace and incidence determine leakage.
            float energy = Unit(best.Speed / (kick ? 6 : 4.1f)) * (.42f + .58f * best.Alignment);
            float power = rules.Power * energy * (.69f + .31f * a.Support) *
                (kick ? 1.29f : a.Strike == Strike.Cross ? 1.15f : .88f);
            if (best.Zone == Zone.LeftArm || best.Zone == Zone.RightArm)
            {
                float brace = Max(b.High, b.Low) * (.69f + .31f * b.Support) *
                    Unit(Vector3.Dot(-best.Direction, b.Facing) + .25f);
                best.Result = brace >= .72f && best.Alignment > .34f ? Result.Block : Result.Partial;
                power *= best.Result == Result.Block ? .13f : .43f;
            }
            else if (best.Alignment < .52f || best.Speed < 1.25f)
            {
                best.Result = Result.Glance;
                power *= .32f;
            }
            else best.Result = Result.Clean;
            best.Force = power;
            best.Damage = best.Result == Result.Block ? 0 : power * (best.Zone == Zone.Head ? 21 : 16);
            return best;
        }
    }
}
