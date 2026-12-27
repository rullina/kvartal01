using System;
using Kvartal.Contracts;
using static Kvartal.EnemyBrain.Tuning;

namespace Kvartal.EnemyBrain
{
    public readonly struct Score
    {
        public readonly Decision Decision;
        public readonly float Value;
        public readonly string Reason;
        public readonly Vec3 Point;

        internal Score(Decision decision, float value, string reason, Vec3 point)
        {
            Decision = decision;
            Value = value;
            Reason = reason;
            Point = point;
        }
    }

    public readonly struct Outcome
    {
        public readonly Request Request;
        public readonly string Reason;
        public readonly float Will, Certainty;

        internal Outcome(Request request, string reason, float will, float certainty)
        {
            Request = request;
            Reason = reason;
            Will = will;
            Certainty = certainty;
        }
    }

    public sealed partial class Brain
    {
        const int Choices = (int)Decision.Surrender + 1;
        public const int History = 32;
        readonly Score[] scores = new Score[Choices * History];
        readonly Outcome[] history = new Outcome[History];
        Score best;

        // Index zero is the last completed decision. Negative scores mean unavailable.
        int Slot(int ago)
        {
            if (ago < 0 || ago >= Math.Min(Decisions, History))
                throw new ArgumentOutOfRangeException(nameof(ago));
            return (Decisions - 1 - ago) % History;
        }

        public Outcome Result(int ago = 0) => history[Slot(ago)];
        public Score Logged(Decision action, int ago = 0) => scores[Slot(ago) * Choices + (int)action];

        void Rate(Decision action, bool eligible, float value, string reason, Vec3 point = default)
        {
            float score = eligible ? value + (Current == action ? Tuning.StayBonus : 0) : -1;
            var entry = new Score(action, score, reason, point);
            scores[(Decisions % History) * Choices + (int)action] = entry;
            if (score > best.Value) best = entry;
        }

        void Route(Decision action, bool eligible, float value, string reason, Vec3 origin, Vec3? contact)
        {
            Vec3 point = default;
            if (eligible && (!navigation.TryPoint(action, origin, contact, out point) || !point.IsFinite))
            {
                eligible = false;
                reason = "No reachable point";
            }
            Rate(action, eligible, value, reason, point);
        }

        Decision Choose(in BodyState b, in Situation s, bool aware, bool sees)
        {
            best = default;
            bool mobile = b.Posture == Posture.Down ? b.CanAim : b.CanStep;
            bool danger = aware || s.UnderFire;
            bool broken = danger && Will < Tuning.Break;
            bool armed = b.CanAim && !b.Empty;
            bool investigating = source != Stimulus.Sight && age < Tuning.InvestigateSeconds;
            bool peeking = Current == Decision.Peek && timeInDecision < Tuning.PeekSeconds;
            bool hidden = Current == Decision.TakeCover && timeInDecision >= Tuning.HideSeconds;
            bool flank = Current == Decision.Flank ? timeInDecision < Tuning.FlankSeconds : flankWait <= 0;
            Vec3? contact = aware ? LastKnown : null;

            Rate(Decision.Patrol, !danger, PatrolScore, LastKnown.HasValue ? "Reacting to cue" : "No contact");
            Route(Decision.Investigate, mobile && aware && !sees && investigating, InvestigateScore,
                "Check recent cue", b.Position, contact);
            Route(Decision.Search, mobile && aware && !sees && !investigating, SearchScore + Evidence * Certainty,
                "Sweep last known position", b.Position, contact);
            bool close = sees && b.Position.DistanceTo(LastKnown.Value) < CloseRange;
            Rate(Decision.Fight, sees && armed && !s.InCover,
                FightScore + Resolve * Will + aggression + (close ? CloseFight : 0), "Clear sight and usable hand");
            if (s.InCover)
                Rate(Decision.TakeCover, danger, HideScore, "Shelter between peeks");
            else
                // Seen or shot at: get behind something, and finish that move once started.
                Route(Decision.TakeCover, danger && mobile,
                    (sees || s.UnderFire || Current == Decision.TakeCover ? ExposedCoverScore : CoverScore)
                        + Pressure * s.Suppression + Caution * (1 - Will),
                    "Reduce exposure", b.Position, contact);
            Rate(Decision.Peek, aware && armed && s.InCover && (hidden || peeking), PeekScore,
                "Check lane from cover");
            bool covered = sees && !s.InCover && s.Allies > 0;
            bool hunting = aware && !sees && sighted && unseen >= FlankAfterUnseen;
            Route(Decision.Flank, (covered || hunting) && armed && mobile &&
                Will >= FlankWill && flank && s.Suppression < FlankSuppression, FlankScore + aggression,
                covered ? "Ally covers movement" : "Go round the hiding place", b.Position, contact);
            Rate(Decision.Reload, b.Empty && b.CanAim, ReloadScore, "Empty weapon");
            Route(Decision.HelpAlly, mobile && b.CanAim && s.AllyNeedsHelp && !sees && !s.UnderFire,
                HelpScore, "Reach wounded ally", b.Position, contact);
            Route(Decision.Retreat, broken && mobile, EscapeScore, "Low will, escape available", b.Position, contact);
            Rate(Decision.Freeze, danger, broken ? FreezeScore : IdleScore,
                broken ? "Low will, no escape" : "No safe response");
            Rate(Decision.Surrender, surrendered || (broken && (Will < Tuning.Yield || !b.CanAim)),
                YieldScore, surrendered ? "Already surrendered" : "Overwhelmed");
            Reason = best.Reason;
            return best.Decision;
        }

        Request Act(in BodyState b, in Situation s, bool sees, float visibility)
        {
            Vec3 point = LastKnown ?? b.Position;
            var r = new Request
            {
                Decision = Current,
                ErrorDegrees = Error(b, Will, b.Position.DistanceTo(point), visibility)
            };
            bool down = b.Posture == Posture.Down;
            bool shoot = sees && (Current == Decision.Fight || Current == Decision.Peek);
            if (Current == Decision.Surrender) { r.Actions = Intent.Surrender; return r; }
            if (Current == Decision.Freeze) { r.Actions = down ? Intent.None : Intent.Crouch; return r; }

            if (down && visibility == 0 && !s.UnderFire && b.CanStep && !b.SupportLost)
            {
                r.Actions = Intent.GetUp;
                Reason = "Safe to rise";
                return r;
            }

            bool unstable = b.SupportLost || b.Balance < Tuning.Unstable || b.Posture == Posture.Staggering;
            if (!down && unstable)
            {
                bool riskShot = shoot && b.WeaponDrawn && !b.SupportLost &&
                    b.Balance >= Tuning.Critical && Will >= Tuning.StumbleWill;
                if (!riskShot)
                {
                    if (b.WallInReach && b.CanAim)
                    {
                        r.Actions = Intent.Brace | Intent.GrabSupport;
                        Reason = "Brace against wall";
                    }
                    else if (b.CanStep && b.Balance >= Tuning.Critical)
                    {
                        r.Actions = Intent.Step;
                        if (Current == Decision.Retreat)
                        {
                            r.Actions |= Intent.Move;
                            r.Destination = best.Point;
                            Reason = "Step back to escape";
                            return r;
                        }
                        Reason = "Catch balance";
                    }
                    else
                    {
                        r.Actions = Intent.Crouch;
                        Reason = "Lower centre of mass";
                    }
                    return r;
                }
                Reason = "Fire through stagger";
            }

            if (shoot)
            {
                if (Current == Decision.Peek) r.Actions |= Intent.Peek;
                if (!b.WeaponDrawn) r.Actions |= Intent.Draw;
                else
                {
                    r.Actions |= Intent.Aim | Intent.Fire;
                    r.AimPoint = SampleAim(b.Position, point, r.ErrorDegrees);
                    if (down) Reason = "Fire from ground";
                }
                return r;
            }

            switch (Current)
            {
                case Decision.Patrol:
                    if (!down && b.CanStep && navigation.TryPoint(Current, b.Position, null, out r.Destination)
                        && r.Destination.IsFinite) r.Actions = Intent.Move;
                    if (b.Pain > 0 && b.CanAim) r.Actions |= Intent.HoldWound;
                    break;
                case Decision.Peek:
                    r.Actions = Intent.Peek;
                    break;
                case Decision.Reload:
                    r.Actions = Intent.Reload;
                    break;
                case Decision.TakeCover when s.InCover:
                    if (!down) r.Actions = Intent.Crouch;
                    break;
                default:
                    r.Actions = down ? Intent.Crawl : Intent.Move;
                    r.Destination = best.Point;
                    if (Current == Decision.HelpAlly && b.Position.DistanceTo(best.Point) <= HelpRange)
                        r.Actions = Intent.Help;
                    break;
            }
            return r;
        }
    }
}
