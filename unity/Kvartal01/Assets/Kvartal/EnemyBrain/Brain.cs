using System;
using Kvartal.Actors.AI;
using Kvartal.Contracts;

namespace Kvartal.EnemyBrain
{
    public sealed partial class Brain
    {
        readonly IBody body;
        readonly INavigation navigation;
        readonly XorShiftRandom rng;
        readonly float baseline, aggression;
        float elapsed, phase, reaction, age, timeInDecision, flankWait;
        float unseen;
        bool sighted;
        Observation pending;
        Stimulus source;
        bool surrendered;

        public float Will { get; private set; }
        public float Certainty { get; private set; }
        public Vec3? LastKnown { get; private set; }
        public Decision Current { get; private set; }
        public Request LastRequest { get; private set; }
        public string Reason { get; private set; } = "Waiting for first decision";
        public int Decisions { get; private set; }

        public Brain(IBody body, INavigation navigation, Personality personality, uint seed)
        {
            this.body = body;
            this.navigation = navigation;
            rng = new XorShiftRandom(seed);
            // Mix adjacent spawn IDs before taking the initial phase.
            rng.Randf();
            rng.Randf();
            phase = (float)rng.Randf();
            aggression = (float)rng.Range(-Tuning.Variety, Tuning.Variety);
            Will = baseline = personality switch
            {
                Personality.Brave => Tuning.Brave, Personality.Fearful => Tuning.Fearful,
                _ => Tuning.Average
            };
        }

        public void Sense(Observation observation)
        {
            if (observation.Kind == Stimulus.None) return;
            if (observation.Kind == Stimulus.Sight ||
                (pending.Kind != Stimulus.Sight && observation.Strength >= pending.Strength))
                pending = observation;
        }

        // Submit observations before each tick. A shot requires sight on this very tick.
        public bool Tick(float dt, float interestDistance, in Situation situation)
        {
            if (!(dt > 0) || !float.IsFinite(dt)) return false;
            reaction -= dt;
            bool visible = pending.Kind == Stimulus.Sight;
            float visibility = visible ? pending.Strength : 0;
            if (pending.Kind != Stimulus.None)
            {
                if (!LastKnown.HasValue)
                    reaction = (float)rng.Range(Tuning.ReactionMin, Tuning.ReactionMax);
                LastKnown = pending.Point;
                Certainty = visible ? 1 : pending.Strength;
                source = pending.Kind;
                age = 0;
                if (visible) { unseen = 0; sighted = true; }
                pending = default;
            }
            else
            {
                age += dt;
                Certainty = Math.Max(0, Certainty - dt * Tuning.ForgetPerSecond);
                if (Certainty == 0) LastKnown = null;
            }

            if (!visible) unseen += dt;
            if (!LastKnown.HasValue) sighted = false;
            elapsed += dt;
            timeInDecision += dt;
            flankWait -= dt;
            float hz = interestDistance < Tuning.Near ? Tuning.NearHz :
                interestDistance < Tuning.Far ? Tuning.MiddleHz : Tuning.FarHz;
            phase += dt * hz;
            if (phase < 1) return false;
            phase %= 1;
            var state = body.Read();
            if (state.Incapacitated) return false;
            UpdateWill(state, situation, elapsed);
            elapsed = 0;
            bool aware = LastKnown.HasValue && reaction <= 0;
            bool sees = aware && visible;
            var choice = Choose(state, situation, aware, sees);
            if (choice != Current)
            {
                if (choice == Decision.Flank) flankWait = Tuning.FlankCooldown;
                timeInDecision = 0;
                Current = choice;
            }
            surrendered |= choice == Decision.Surrender;
            var request = Act(state, situation, sees, visibility);
            LastRequest = request;
            history[Decisions % History] = new Outcome(request, Reason, Will, Certainty);
            body.Apply(in request);
            Decisions++;
            return true;
        }

        void UpdateWill(in BodyState b, in Situation s, float seconds)
        {
            float stress = b.Pain * Tuning.Pain + b.BloodLoss * Tuning.Blood
                + s.Suppression * Tuning.Suppression + s.NearbyLosses * Tuning.Loss;
            float support = (s.InCover ? Tuning.Cover : 0) + s.Allies * Tuning.Allies;
            float target = Math.Clamp(baseline - stress + support, 0, 1);
            float recover = (!LastKnown.HasValue && !s.UnderFire ? Tuning.Recovery : 0) + support;
            Will += Math.Clamp(target - Will, -Tuning.Distress * seconds, recover * seconds);
        }

        public static float Error(in BodyState b, float will, float distance, float visibility)
        {
            float degrees = Tuning.MinError + Tuning.Imbalance * (1 - b.Balance)
                + Tuning.Movement * b.Movement + Tuning.Arm * Math.Max(b.LeftArm, b.RightArm)
                + Tuning.Leg * Math.Max(b.LeftLeg, b.RightLeg) + Tuning.Torso * b.Torso
                + Tuning.Head * b.Head + Tuning.Fatigue * b.Fatigue + Tuning.Fear * (1 - will)
                + Tuning.PerMetre * distance + Tuning.PoorVisibility * (1 - visibility)
                + (b.SupportLost ? Tuning.SupportLoss : 0)
                + (b.Posture == Posture.Down ? Tuning.Down : b.Posture == Posture.Staggering ? Tuning.Stagger : 0);
            return Math.Clamp(degrees, Tuning.MinError, Tuning.MaxError);
        }

        Vec3 SampleAim(Vec3 eye, Vec3 point, float error)
        {
            Vec3 ray = point - eye;
            Vec3 right = ray.CrossUp().Normalized();
            if (right == Vec3.Zero) right = Vec3.Right;
            Vec3 up = right.Cross(ray.Normalized());
            double angle = rng.Randf() * Math.PI * 2;
            double radius = ray.Length * Math.Tan(error * Math.PI / 180) * Math.Sqrt(rng.Randf());
            return point + right * (float)(radius * Math.Cos(angle)) + up * (float)(radius * Math.Sin(angle));
        }
    }
}
