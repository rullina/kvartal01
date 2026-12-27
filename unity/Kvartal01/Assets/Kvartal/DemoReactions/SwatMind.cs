using System;
using System.Collections.Generic;
using Kvartal.Actors.AI;
using Kvartal.Contracts;
using Kvartal.EnemyBrain;

namespace Kvartal.DemoReactions
{
    // One officer between Kvartal.EnemyBrain and the actor: senses in, a movement and fire order out.
    // Engine independent, so the dotnet tests run the whole loop. Points use Contracts axes.
    internal sealed class SwatMind : IBody, INavigation
    {
        public const int Magazine = 30;
        public const float Walk = 1.6f, Hurry = 2.4f, Run = 3.3f;
        const float ReloadSeconds = 2.4f, ContactShift = 1.5f, LookSeconds = 1.8f, RoundGap = .13f;

        public struct Frame
        {
            public Vec3 Position, Eye, Forward, Threat;
            public bool ThreatPresent, LineClear;
            public Posture Posture;
            public float Speed;
            public double Hp;
        }

        public struct Order
        {
            public Decision Decision;
            public bool Moving, Crouch, Peek, Aim, Fire, HasFace;
            public Vec3 Goal, Face, AimPoint;
            public float Speed;
        }

        readonly SwatGround ground;
        readonly SwatSquad squad;
        readonly Vec3 home;
        readonly Vec3? authored;
        readonly Brain brain;
        readonly XorShiftRandom rng;
        readonly Personality personality;
        readonly List<Vec3> search = new List<Vec3>();
        readonly List<Vec3> patrol = new List<Vec3>();
        readonly List<(Vec3 point, float until)> blocked = new List<(Vec3, float)>();

        Frame frame;
        Request request;
        Observation heard;
        float time, suppression, underFireUntil, pauseUntil, roundAt, pendingUntil, reloadAt, reportAt, lookUntil;
        float arm, leg, torso, head;
        Vec3 pendingAim, lookAlong, faceAt;
        bool pending, looking;
        int burst, ammo = Magazine, patrolIndex = -1, searchIndex;

        // Cached choices. The brain asks every tick; a choice changes only when the contact does.
        Vec3 cover, lane, coverFor, flank, flankFor, retreat, searchFor;
        bool hasCover, hasFlank, flankDone, hasRetreat, hasSearch;
        float coverRetry, flankRetry;

        public SwatMind(SwatGround ground, SwatSquad squad, Vec3 home, Vec3? authored,
            Personality personality, uint seed)
        {
            this.ground = ground;
            this.squad = squad;
            this.home = home;
            this.authored = authored;
            this.personality = personality;
            rng = new XorShiftRandom(seed ^ 0x5EED);
            brain = new Brain(this, this, personality, seed);
            Position = home;
            squad.Join(this);
        }

        public Vec3 Position { get; private set; }
        public bool Able { get; private set; } = true;
        /// <summary>Set by a shot, a hit or an ally. Sight alone never starts a fight unless allowed.</summary>
        public bool Hostile { get; private set; }
        public bool HostileOnSight { get; set; }
        public Decision Current => brain.Current;
        public string Reason => brain.Reason;
        public float Will => brain.Will;
        public Vec3? Contact => brain.LastKnown;
        public Personality Personality => personality;
        public int Rounds => ammo;
        public bool InCover { get; private set; }
        public Vec3? CoverPoint => hasCover ? cover : (Vec3?)null;

        public void HearShot(Vec3 origin)
        {
            Hostile = true;
            heard = Observation.Local(Stimulus.Shot, Position, origin);
        }

        public void Impact(Vec3 at)
        {
            if (at.DistanceTo(Position + Vec3.Up) > 2) return;
            suppression = Math.Min(1, suppression + .25f);
            underFireUntil = time + 2.5f;
        }

        public void Hit(string zone, Vec3 from)
        {
            Hostile = true;
            switch (zone)
            {
                case "arm": arm = Math.Min(1, arm + .3f); break;
                case "leg": leg = Math.Min(1, leg + .3f); break;
                case "head": head = Math.Min(1, head + .5f); break;
                default: torso = Math.Min(1, torso + .25f); break;
            }
            suppression = Math.Min(1, suppression + .35f);
            underFireUntil = time + 3;
            heard = Observation.Local(Stimulus.Shot, Position, from);
            pending = false;
        }

        // An ally's sighting. It never replaces what this officer sees himself.
        public void Told(Vec3 point)
        {
            Hostile = true;
            if (heard.Kind == Stimulus.None) heard = Observation.Report(point, .7f);
        }

        public void Fired()
        {
            pending = false;
            ammo = Math.Max(0, ammo - 1);
            roundAt = time + RoundGap;
            if (++burst < 3) return;
            burst = 0;
            pauseUntil = time + (float)rng.Range(.7, 1.3);
            squad.HoldFire(this);
        }

        /// <summary>The actor found no path for a while. Choose another point.</summary>
        public void Unreachable(Vec3 goal)
        {
            blocked.Add((goal, time + 8));
            hasCover = hasFlank = hasRetreat = false;
            if (brain.Current == Decision.Search) searchIndex++;
            if (brain.Current == Decision.Patrol) patrolIndex++;
        }

        public void Dispose()
        {
            Able = false;
            squad.Leave(this);
        }

        public Order Tick(float dt, in Frame input)
        {
            time += dt;
            frame = input;
            Position = input.Position;
            suppression = Math.Max(0, suppression - .3f * dt);
            blocked.RemoveAll(b => time >= b.until);
            if (input.Hp <= 0)
            {
                Able = false;
                squad.Release(this);
                squad.HoldFire(this);
                return default;
            }
            if (reloadAt > 0 && time >= reloadAt)
            {
                ammo = Magazine;
                reloadAt = 0;
            }

            var sight = default(Observation);
            if (input.ThreatPresent && input.LineClear && (Hostile || HostileOnSight))
            {
                sight = Observation.Look(input.Eye, input.Forward, input.Threat, 1, false);
                // Within arm's reach the direction he faces stops mattering.
                if (sight.Kind == Stimulus.None && input.Eye.DistanceTo(input.Threat) < Tuning.Touch)
                    sight = Observation.Local(Stimulus.Sight, input.Eye, input.Threat).Kind == Stimulus.None
                        ? Observation.Look(input.Eye, (input.Threat - input.Eye).Normalized(), input.Threat, 1, false)
                        : sight;
            }
            bool seen = sight.Kind == Stimulus.Sight;
            if (seen)
            {
                Hostile = true;
                brain.Sense(sight);
                if (time >= reportAt)
                {
                    reportAt = time + .6f;
                    squad.Report(this, input.Threat);
                }
            }
            if (heard.Kind != Stimulus.None) brain.Sense(heard);
            heard = default;

            InCover = hasCover && brain.LastKnown.HasValue &&
                Flat(Position, brain.Current == Decision.Peek ? lane : cover) < .35f &&
                ground.Hidden(cover, brain.LastKnown.Value);
            var situation = new Situation
            {
                InCover = InCover, Suppression = suppression, UnderFire = time < underFireUntil
            };
            squad.Situation(this, ref situation);
            float distance = input.ThreatPresent ? Position.DistanceTo(input.Threat) : Tuning.Far;
            brain.Tick(dt, distance, situation);
            return Carry(seen);
        }

        Order Carry(bool seen)
        {
            var order = new Order { Decision = brain.Current };
            if (brain.LastKnown.HasValue) faceAt = brain.LastKnown.Value;
            bool aware = brain.LastKnown.HasValue;
            order.HasFace = aware;
            order.Face = faceAt;

            if (request.Has(Intent.Move) || request.Has(Intent.Crawl))
            {
                order.Goal = request.Destination;
                order.Speed = request.Decision == Decision.Patrol ? Walk
                    : request.Decision == Decision.Investigate || request.Decision == Decision.Search ? Hurry : Run;
                order.Moving = Flat(Position, order.Goal) > CoverRoute.Arrival;
                if (!order.Moving) Arrived(ref order);
                else looking = false;
                order.Aim = aware && (request.Decision == Decision.Search || request.Decision == Decision.Investigate ||
                    request.Decision == Decision.Flank);
            }
            else if (brain.Current == Decision.Peek && hasCover)
            {
                order.Peek = true;
                order.Aim = true;
                order.Goal = lane;
                order.Speed = Hurry;
                order.Moving = Flat(Position, lane) > CoverRoute.Arrival;
            }
            else
            {
                // Step back behind the prop after a sidestep, then stay down.
                if (brain.Current == Decision.TakeCover && hasCover && Flat(Position, cover) > CoverRoute.Arrival)
                {
                    order.Goal = cover;
                    order.Speed = Hurry;
                    order.Moving = true;
                }
                order.Crouch = !order.Moving && request.Has(Intent.Crouch);
                order.Aim = brain.Current == Decision.Fight && aware;
            }
            if (brain.Current == Decision.Reload)
            {
                if (reloadAt == 0) reloadAt = time + ReloadSeconds;
                order.Crouch = InCover;
            }
            if (request.Has(Intent.Brace) || request.Has(Intent.Step)) order.Moving = false;

            bool shooting = brain.Current == Decision.Fight || brain.Current == Decision.Peek;
            if (!shooting || !seen || ammo == 0)
            {
                pending = false;
                if (!shooting) squad.HoldFire(this);
            }
            order.Aim |= shooting && aware;
            order.Fire = pending && time >= roundAt && time < pendingUntil;
            order.AimPoint = pendingAim;
            return order;
        }

        void Arrived(ref Order order)
        {
            if (request.Decision == Decision.Flank) flankDone = true;
            if (request.Decision != Decision.Search && request.Decision != Decision.Investigate &&
                request.Decision != Decision.Patrol) return;
            if (!looking)
            {
                looking = true;
                lookUntil = time + LookSeconds;
                lookAlong = frame.Forward.WithY(0).Normalized();
            }
            // Sweep left, then right.
            float turn = lookUntil - time > LookSeconds * .5f ? 1 : -1;
            order.HasFace = true;
            order.Face = Position + lookAlong.RotatedAroundY(turn * 1.3) * 4;
            if (time < lookUntil) return;
            looking = false;
            if (request.Decision == Decision.Search) searchIndex++;
            if (request.Decision == Decision.Patrol) patrolIndex++;
        }

        BodyState IBody.Read()
        {
            float pain = Math.Clamp(1 - (float)(frame.Hp / SwatTactics.MaxHp), 0, 1);
            return new BodyState
            {
                Position = frame.Position, Posture = frame.Posture,
                Balance = frame.Posture == Posture.Standing ? 1 : .45f,
                Movement = Math.Clamp(frame.Speed / Run, 0, 1),
                Pain = pain, BloodLoss = pain * .8f,
                Head = head, Torso = torso, LeftArm = arm, RightArm = arm, LeftLeg = leg, RightLeg = leg,
                LeftHandWorks = true, RightHandWorks = true, LeftLegWorks = true, RightLegWorks = true,
                WeaponDrawn = true, Empty = ammo == 0, Incapacitated = frame.Hp <= 0
            };
        }

        void IBody.Apply(in Request next)
        {
            request = next;
            if (!next.Has(Intent.Fire)) return;
            if (time < pauseUntil || !squad.TryFire(this)) return;
            var aim = next.AimPoint - Vec3.Up * .28f;
            pendingAim = aim;
            pending = true;
            pendingUntil = time + .45f;
        }

        bool Blocked(Vec3 p)
        {
            foreach (var b in blocked)
                if (Flat(b.point, p) < .5f) return true;
            return false;
        }

        float Penalty(Vec3 p, Vec3 threat) => Blocked(p) ? float.PositiveInfinity : squad.Penalty(this, p, threat);

        bool INavigation.TryPoint(Decision goal, Vec3 origin, Vec3? contact, out Vec3 point)
        {
            point = origin;
            if (goal == Decision.Patrol) return Patrol(origin, out point);
            if (!contact.HasValue) return false;
            var eye = contact.Value;
            switch (goal)
            {
                case Decision.Investigate:
                    return Search(origin, eye, 0, out point);
                case Decision.Search:
                    return Search(origin, eye, searchIndex, out point);
                case Decision.TakeCover:
                    bool stale = !hasCover || Blocked(cover) || !ground.Stands(cover) ||
                        (!ground.Hidden(cover, eye) && eye.DistanceTo(coverFor) > ContactShift);
                    if (stale)
                    {
                        hasCover = false;
                        squad.Release(this);
                        if (time < coverRetry) return false;
                        hasCover = ground.Cover(origin, eye, authored, p => Penalty(p, eye), out cover, out lane);
                        if (!hasCover)
                        {
                            coverRetry = time + 1;
                            return false;
                        }
                        coverFor = eye;
                        squad.Claim(this, cover);
                    }
                    point = cover;
                    return true;
                case Decision.Flank:
                    if (hasFlank && eye.DistanceTo(flankFor) > ContactShift) hasFlank = false;
                    if (!hasFlank)
                    {
                        if (time < flankRetry) return false;
                        hasFlank = ground.Flank(origin, eye, p => Penalty(p, eye), out flank);
                        flankDone = false;
                        if (!hasFlank)
                        {
                            flankRetry = time + 1;
                            return false;
                        }
                        flankFor = eye;
                    }
                    if (flankDone) return false;
                    if (brain.Current == Decision.Flank) squad.Claim(this, flank);
                    point = flank;
                    return true;
                case Decision.Retreat:
                    if (!hasRetreat || (brain.Current != Decision.Retreat && Flat(origin, retreat) < .1f))
                        hasRetreat = ground.Retreat(origin, eye, out retreat);
                    point = retreat;
                    return hasRetreat && !Blocked(retreat);
                default:
                    return false;
            }
        }

        bool Search(Vec3 origin, Vec3 eye, int index, out Vec3 point)
        {
            point = origin;
            if (!hasSearch || eye.DistanceTo(searchFor) > ContactShift)
            {
                ground.SearchPoints(origin, eye, search);
                hasSearch = true;
                searchFor = eye;
                searchIndex = 0;
                index = 0;
                looking = false;
            }
            if (index >= search.Count) return false;
            point = search[index];
            return true;
        }

        bool Patrol(Vec3 origin, out Vec3 point)
        {
            if (patrol.Count == 0)
            {
                var at = home.WithY(origin.Y);
                foreach (var offset in new[] { new Vec3(-3, 0, 0), new Vec3(0, 0, 3), new Vec3(3, 0, 0), new Vec3(0, 0, -3) })
                    if (ground.Near(at, at + offset, out var p) && p.DistanceTo(at) > 1) patrol.Add(p);
                if (patrol.Count == 0) patrol.Add(at);
                patrolIndex = (int)(rng.Randf() * patrol.Count);
            }
            point = patrol[((patrolIndex % patrol.Count) + patrol.Count) % patrol.Count];
            return true;
        }

        static float Flat(Vec3 a, Vec3 b) => Vec3.Flat(a.X - b.X, a.Z - b.Z);
    }
}
