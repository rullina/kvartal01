using System;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    public enum SwatDecision { Patrol, Investigate, Search, Cover, Peek, Flank, Retreat, Down, Dead, Reload }

    // Only accepted observations enter this state machine. It has no target transform or squad blackboard.
    internal sealed class SwatTactics
    {
        public const double MaxHp = 300;
        const double MemorySeconds = 14, CoverSeconds = .9, PeekSeconds = 1.25;
        public double Hp { get; private set; } = MaxHp;
        public bool Alive => Hp > 0;
        public string Kind => "swat";
        public SwatDecision Decision { get; private set; }
        public Vec3? LastKnown { get; private set; }
        public bool Alert => LastKnown.HasValue;
        // In school mode only a damaging contact can create the first observation.
        public bool RetaliationOnly { get; set; }
        bool Wounded => Hp <= MaxHp * .35;
        public float MovementScale => RetaliationOnly
            ? (float)Math.Min(Wounded ? .65 : 1, 1 - Math.Min(.45, legLoss / 120)) : 1;
        public bool Peeking => Decision == SwatDecision.Peek;
        public bool Aiming => Peeking && Alert;
        public bool CrouchWanted => !HasGoal && (Decision == SwatDecision.Cover ||
            Decision == SwatDecision.Retreat || Decision == SwatDecision.Reload);
        public int Rounds { get; private set; } = Magazine;
        const int Magazine = 30;
        public bool HasGoal { get; private set; }
        public Vec3 Goal { get; private set; }
        public event Action<SwatDecision, SwatDecision, string> Changed;

        readonly Vec3 home, patrol, cover;
        Vec3 approachClue;
        readonly CoverRoute route;
        readonly Func<Vec3, Vec3, bool> clear, see;
        Vec3 post;
        double stalled, postRetry, postCheck, pressure;
        double elapsed, age, gap, flankWait, retreatWait, legLoss, armLoss;
        int remaining, volleys, denied;
        bool outbound, heard, visible, engaged, right;

        public SwatTactics(Vec3 start, Vec3 forward, Vec3 shelter, Func<Vec3, Vec3, bool> clear,
            Func<Vec3, Vec3, bool> see = null)
        {
            home = start;
            patrol = start + forward.WithY(0).Normalized() * 2;
            post = cover = shelter;
            this.see = see;
            this.clear = clear;
            route = new CoverRoute(clear);
        }

        public bool TryWaypoint(Vec3 at, float dt, out Vec3 next)
        {
            next = at;
            if (!HasGoal || !Alive || !at.IsFinite || !Goal.IsFinite || !(dt > 0) || !float.IsFinite(dt))
                return false;
            if (route.TryWaypoint(at, Goal, dt, out next))
            {
                stalled = 0;
                return true;
            }
            if (!Alert) return false;
            stalled += dt;
            if (RetaliationOnly && stalled >= 1)
            {
                if (Decision == SwatDecision.Retreat)
                {
                    if (!Reposition(at, true)) Enter(SwatDecision.Retreat, "withdrawal blocked");
                    return false;
                }
                if (Scanning)
                {
                    Enter(SwatDecision.Search, "approach blocked");
                    return false;
                }
            }
            if (Decision != SwatDecision.Cover) return false;
            // Wait through short obstructions. A sealed route with a free destination
            // gets three full retry intervals before abandoning its assignment.
            if (stalled < 1 || (stalled < 1.8 && clear(Goal, Goal))) return false;
            stalled = 0;
            if (!TryAlternatePost(at, out var target, out bool hidden) ||
                (RetaliationOnly && (CrossesThreat(at, target) ||
                    (!hidden && !SwatCover.HasLine(target + Vec3.Up * 1.62f, LastKnown.Value, see)))))
            {
                if (elapsed >= 1.8 && !Reposition(at, false))
                    Enter(SwatDecision.Peek, "no reachable post");
                return false;
            }
            if (hidden)
            {
                post = Goal = target;
                postRetry = 8;
                postCheck = .5;
                elapsed = 0;
            }
            else Enter(SwatDecision.Flank, "open alternate lane", target);
            return false; // Recheck the new leg next tick before moving.
        }

        bool TryAlternatePost(Vec3 at, out Vec3 target, out bool hidden)
        {
            // CoverRoute probes chest, head (1.15 m), then standing LOS. Substitute
            // the school crouch test before ranking, not just for the winning post.
            bool Probe(Vec3 sample, Vec3 threat) =>
                Math.Abs(sample.Y - at.Y - 1.15f) < .001f
                    ? !SwatCover.Hidden(sample.WithY(at.Y), threat, see)
                    : SwatCover.HasLine(sample, threat, see);

            return route.TryAlternate(at, cover, LastKnown.Value, RetaliationOnly ? Probe : see,
                out target, out hidden);
        }

        void Enter(SwatDecision next, string why, Vec3? goal = null)
        {
            var previous = Decision;
            Decision = next;
            stalled = elapsed = 0;
            if (next == SwatDecision.Cover && RetaliationOnly) postCheck = 0;
            if (next == SwatDecision.Cover && goal == cover && postRetry > 0) goal = post;
            HasGoal = goal.HasValue;
            Goal = goal.GetValueOrDefault();
            remaining = 0;
            engaged = false;
            if (next != previous) Changed?.Invoke(previous, next, why);
        }

        // Keep the HP delta local to this contact. A later event cannot reuse an earlier wound.
        public bool ApplyContact(BulletHitInfo hit, bool enabled)
        {
            double before = Hp;
            bool killed = Damage(hit.Damage, hit.Zone);
            if (!RetaliationOnly || !enabled || !Alive || Hp >= before ||
                hit.Source is not ("rifle" or "mg" or "knife" or "arrow" or "bolt") ||
                !hit.Position.IsFinite || !float.IsFinite(hit.Velocity.LengthSquared) ||
                hit.Velocity.LengthSquared <= .0001f) return killed;
            // The incoming direction supplies a rough bearing, never a hidden player transform.
            var clue = hit.Position - hit.Velocity.Normalized() * 3;
            if (clue.IsFinite)
            {
                if (Alert) pressure = 2.5;
                remaining = 0;
                engaged = visible = false;
                Observe(clue, true);
            }
            return killed;
        }

        // Drop a pending burst and its clue without resetting health, ammunition or the body.
        public void Disengage()
        {
            if (!Alert) return;
            LastKnown = null;
            heard = visible = false;
            denied = volleys = 0;
            remaining = 0;
            engaged = right = false;
            pressure = postRetry = postCheck = flankWait = retreatWait = gap = age = 0;
            post = cover;
            outbound = true;
            route.Reset();
            if (Decision != SwatDecision.Down) Enter(SwatDecision.Patrol, "stand down");
        }

        public void Arrive()
        {
            if (!HasGoal) return;
            HasGoal = false;
            elapsed = 0;
            if (Decision == SwatDecision.Flank) Enter(SwatDecision.Peek, "flank reached");
            else if (Decision == SwatDecision.Investigate) Enter(SwatDecision.Search, "inspect sound");
        }

        // Recheck all three segments after the rig has posed. Fire permission is separate.
        public bool ClearShot(Vec3 eye, Vec3 muzzle, Vec3 aimPoint) =>
            RoundDue && Alert && SwatCover.HasLine(eye, LastKnown.Value, see) &&
            SwatCover.HasLine(eye, muzzle, see) && SwatCover.HasLine(muzzle, aimPoint, see);

        // Like #400, reject a candidate before exposing any coordinates to the decision loop.
        public Vec3? Look(Vec3 eye, Vec3 forward, Vec3 candidate, float range, float halfAngle)
        {
            var ray = candidate - eye;
            if (!Alive || (RetaliationOnly && !Alert) || !float.IsFinite(range) || range <= 0 ||
                !float.IsFinite(halfAngle) || halfAngle < 0 || halfAngle > 180 ||
                !float.IsFinite(forward.LengthSquared) || forward.LengthSquared <= .0001f ||
                !ray.IsFinite || ray.LengthSquared <= .0001f || ray.LengthSquared > range * range ||
                forward.Normalized().Dot(ray) < ray.Length * Math.Cos(halfAngle * Math.PI / 180) ||
                !SwatCover.HasLine(eye, candidate, see)) return null;
            return candidate;
        }

        // A nearby bullet hitting scenery discourages exposure. It never supplies a target.
        public void Impact(Vec3 at, Vec3 point, string source)
        {
            if (!RetaliationOnly && Alive && Alert && (source == "rifle" || source == "mg" || source == "yarik") &&
                (at + Vec3.Up).DistanceTo(point) <= 2) pressure = 2.5;
        }

        public bool Hear(Vec3 at, Vec3 point, string source, float range)
        {
            if (RetaliationOnly || !Alive || source == "police" || source == "swat" || !point.IsFinite ||
                !(at.DistanceTo(point) <= range)) return false;
            Observe(point, true);
            return true;
        }

        void Observe(Vec3 point, bool sound)
        {
            bool first = !Alert;
            age = 0;
            LastKnown = point;
            heard = sound;
            if (Decision == SwatDecision.Down) return;
            if (first) Enter(SwatDecision.Cover, RetaliationOnly ? "direct hit" : sound ? "local noise" : "sighted", cover);
            else if (sound && Decision == SwatDecision.Search)
                Enter(SwatDecision.Investigate, "new noise");
            else if (sound && Decision == SwatDecision.Investigate && HasGoal &&
                approachClue.DistanceTo(point.WithY(approachClue.Y)) > .4f)
                HasGoal = false; // Replan on the next tick without restarting the listening delay.
        }

        void Approach(Vec3 at)
        {
            var point = LastKnown.Value.WithY(at.Y);
            var probe = point;
            if (RetaliationOnly)
            {
                // Inspect one short leg. Do not rush onto a stale sighting or a guessed bearing.
                var delta = point - at;
                if (delta.Length <= 2) return;
                probe = at + delta.Normalized() * Math.Min(4, delta.Length - 2);
            }
            if (route.TryApproach(at, probe, out var goal) && at.DistanceTo(goal) > CoverRoute.Arrival &&
                (!RetaliationOnly || (goal.DistanceTo(point) >= 1.95f && at.DistanceTo(goal) <= 4.01f)))
            {
                approachClue = point;
                Goal = goal;
                HasGoal = true;
            }
        }

        bool CrossesThreat(Vec3 at, Vec3 target)
        {
            var danger = LastKnown.Value.WithY(at.Y);
            var away = at - danger;
            return away.LengthSquared > .0001f && (target - danger).Dot(away) <= 0;
        }

        // Keep the A* route to a screened post behind a corner. Local choices must be
        // reachable by a direct sweep. Reassess a moving car or a breached panel at 2 Hz.
        void CheckPost(Vec3 at)
        {
            postCheck = .5;
            var current = HasGoal ? Goal.WithY(at.Y) : at;
            var threat = LastKnown.Value;
            if (!CrossesThreat(at, current) && clear(current, current) &&
                SwatCover.Hidden(current, threat, see) &&
                SwatCover.HasLine(current + Vec3.Up * 1.62f, threat, see)) return;

            bool found = SwatCover.TryChoose(at, cover, threat, clear, see, false, out var choice);
            if (!found)
            {
                // The authored post can be around a corner. Leave that leg to CoverRoute.
                choice = cover.WithY(at.Y);
                if (CrossesThreat(at, choice)) choice = at;
            }
            if (choice.DistanceTo(current) <= CoverRoute.Arrival) return;
            post = Goal = choice;
            postRetry = found && choice != cover.WithY(at.Y) ? 8 : 0;
            HasGoal = at.DistanceTo(Goal) > CoverRoute.Arrival;
            stalled = 0;
            route.Reset();
        }

        // Try both sides, then a shorter step. Never commit to a blocked escape or flank.
        bool Reposition(Vec3 at, bool retreat)
        {
            if (retreat && RetaliationOnly)
            {
                if (SwatCover.TryChoose(at, cover, LastKnown.Value, clear, see, true, out var shelter))
                {
                    Enter(SwatDecision.Retreat, "withdraw behind cover", shelter);
                    return true;
                }
                if (SwatCover.Hidden(at, LastKnown.Value, see)) return false;
            }
            Vec3 away = (at - LastKnown.Value.WithY(at.Y)).Normalized();
            if (away == Vec3.Zero) away = Vec3.Back;
            var side = away.CrossUp() * (right ? 1 : -1);
            right = !right;
            Vec3? escape = null;
            for (int i = 0; i < 4; ++i)
            {
                var lateral = (i % 2 == 0 ? side : -side);
                var offset = retreat ? away * 4 + lateral * 1.4f : lateral * 3 - away * .7f;
                var goal = at + offset * (i < 2 ? 1 : .5f);
                if ((RetaliationOnly && CrossesThreat(at, goal)) || !clear(goal, goal) || !clear(at, goal)) continue;
                if (!retreat)
                {
                    if (see != null && !SwatCover.HasLine(goal + Vec3.Up * 1.62f, LastKnown.Value, see)) continue;
                    Enter(SwatDecision.Flank, "change firing angle", goal);
                    return true;
                }
                escape ??= goal;
                if (see != null && !SwatCover.Hidden(goal, LastKnown.Value, see)) continue;
                escape = goal;
                break;
            }
            if (!escape.HasValue) return false;
            Enter(SwatDecision.Retreat, "badly wounded", escape);
            return true;
        }

        public void Advance(double dt, Vec3 at, Vec3? sight, bool down, bool rising)
        {
            if (!Alive || !(dt > 0) || !double.IsFinite(dt) || !at.IsFinite) return;
            elapsed += dt;
            age += dt;
            flankWait -= dt;
            retreatWait -= dt;
            postRetry -= dt;
            gap -= dt;
            pressure -= dt;
            if (RetaliationOnly && Alert && age >= MemorySeconds) Disengage();
            visible = (!RetaliationOnly || Alert) && !down && !rising && sight.HasValue && sight.Value.IsFinite;
            if (!visible)
            {
                remaining = 0;
                engaged = false;
            }
            if (visible) Observe(sight.Value, false);
            if (Alert && age >= MemorySeconds) Disengage();
            if (down || rising)
            {
                if (Decision != SwatDecision.Down) Enter(SwatDecision.Down, "incapacitated");
                return;
            }
            if (Decision == SwatDecision.Down)
            {
                if (!Alert) Enter(SwatDecision.Patrol, "recovered");
                else if (visible) Enter(SwatDecision.Peek, "recovered with sight");
                else Enter(SwatDecision.Cover, "recovered", cover);
            }
            if (!Alert)
            {
                if ((!HasGoal && elapsed >= .6) || elapsed >= 6)
                {
                    outbound = !outbound;
                    Enter(SwatDecision.Patrol, "patrol leg", outbound ? patrol : home);
                }
                return;
            }

            bool wounded = Wounded;
            if (wounded && retreatWait <= 0 && Decision != SwatDecision.Retreat && Decision != SwatDecision.Reload)
            {
                retreatWait = 8;
                if (Reposition(at, true)) return;
                if (RetaliationOnly) Enter(SwatDecision.Retreat, "hold sheltered or blocked position");
                else Enter(SwatDecision.Cover, "escape blocked", cover);
            }
            if (Rounds == 0 && Decision != SwatDecision.Reload && !HasGoal)
            {
                if (RetaliationOnly && Decision == SwatDecision.Peek && !SwatCover.Hidden(at, LastKnown.Value, see) &&
                    SwatCover.TryChoose(at, cover, LastKnown.Value, clear, see, wounded, out var reloadPost))
                    Enter(wounded ? SwatDecision.Retreat : SwatDecision.Cover, "shelter before reload", reloadPost);
                else Enter(SwatDecision.Reload, "empty magazine");
            }
            switch (Decision)
            {
                case SwatDecision.Reload:
                    if (elapsed >= 2.4)
                    {
                        Rounds = Magazine;
                        Enter(SwatDecision.Peek, "reloaded");
                    }
                    break;
                case SwatDecision.Cover:
                    // A moving car can take the substitute's protection with it.
                    if (RetaliationOnly)
                    {
                        if ((postCheck -= dt) <= 0) CheckPost(at);
                    }
                    else if (postRetry > 0 && see != null && (postCheck -= dt) <= 0)
                    {
                        postCheck = .5;
                        if (clear(cover, cover) && see(post + Vec3.Up * 1.15f, LastKnown.Value))
                        {
                            postRetry = 0;
                            Enter(SwatDecision.Cover, "assigned post reopened", cover);
                            return;
                        }
                    }
                    if (HasGoal && elapsed < 7) return;
                    if (elapsed >= CoverSeconds + (pressure > 0 ? .6 : 0))
                        Enter(SwatDecision.Peek, HasGoal ? "cover unreachable" : "check lane");
                    break;
                case SwatDecision.Peek:
                    if (elapsed >= PeekSeconds)
                    {
                        if (wounded)
                        {
                            // Do not immediately charge back toward danger after withdrawing.
                            Enter(SwatDecision.Retreat, "hold fallback");
                        }
                        else if (!visible)
                        {
                            if (heard) Enter(SwatDecision.Investigate, "listen at cover");
                            else
                            {
                                Enter(SwatDecision.Search, "lost sight");
                                Approach(at);
                            }
                        }
                        else if ((volleys >= 2 || denied >= 2) && flankWait <= 0)
                        {
                            denied = volleys = 0;
                            flankWait = 6;
                            if (!Reposition(at, false)) Enter(SwatDecision.Cover, "flank blocked", cover);
                        }
                        else Enter(SwatDecision.Cover, "break exposure", cover);
                    }
                    else if (visible && !engaged)
                    {
                        engaged = true;
                        remaining = 3;
                        gap = .18 + (RetaliationOnly ? Math.Min(.25, armLoss / 200) : 0);
                    }
                    break;
                case SwatDecision.Flank:
                    if (elapsed >= 3) Enter(SwatDecision.Peek, "check from here");
                    break;
                case SwatDecision.Retreat:
                    if (elapsed >= (HasGoal ? 3 : 1.5)) Enter(SwatDecision.Peek, "check after withdrawal");
                    break;
                case SwatDecision.Investigate:
                case SwatDecision.Search:
                    if (visible) Enter(SwatDecision.Peek, "reacquired");
                    else if (Decision == SwatDecision.Investigate && !HasGoal && elapsed >= 1.4)
                    {
                        Approach(at);
                        if (!HasGoal) Enter(SwatDecision.Search, "scan near noise");
                    }
                    break;
            }
        }

        // Sweep the area even when a vehicle or a sealed route stops the approach.
        public bool Scanning => Decision == SwatDecision.Search ||
            (Decision == SwatDecision.Investigate && HasGoal);

        public bool RoundDue => Alive && Alert && visible && Peeking && remaining > 0 && Rounds > 0 && gap <= 0;

        public bool TryRound(bool ready, bool lineClear)
        {
            if (!Alive || !Alert || !visible || !Peeking || remaining == 0 || Rounds == 0) return false;
            if (!lineClear) { remaining = 0; denied++; return false; }
            if (!ready || gap > 0) return false;
            if (remaining == 3) volleys++;
            gap = .13;
            remaining--;
            denied = 0;
            Rounds--;
            return true;
        }

        public bool Damage(double amount, string zone)
        {
            if (!Alive || !(amount > 0) || double.IsInfinity(amount)) return false;
            double scale = zone switch { "torso" => .75, "arm" => .45, "leg" => .6, "head" => 4, _ => 1 };
            double loss = Math.Min(Hp, amount * scale);
            Hp -= loss;
            if (zone == "leg") legLoss += loss;
            if (zone == "arm") armLoss += loss;
            if (!Alive)
            {
                LastKnown = null;
                Enter(SwatDecision.Dead, "fatal hit");
            }
            return !Alive;
        }
    }
}
