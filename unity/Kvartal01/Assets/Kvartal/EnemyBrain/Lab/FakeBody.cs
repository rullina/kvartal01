using System;
using Kvartal.Contracts;

namespace Kvartal.EnemyBrain.Lab
{
    public sealed class FakeBody : IBody, INavigation
    {
        public BodyState State = new BodyState
        {
            Balance = 1, LeftHandWorks = true, RightHandWorks = true,
            LeftLegWorks = true, RightLegWorks = true, WeaponDrawn = true
        };
        public bool Cover, Blocked;
        public int Shots;
        public Request Last;
        public BodyState Read() => State;

        // Use a post-damage severity. Real adapters supply measured balance directly.
        public void WoundLeg(float severity)
        {
            State.LeftLeg = State.Pain = severity;
            State.Balance = 1 - Tuning.LegBalanceLoss * severity;
        }

        public void Apply(in Request request)
        {
            Last = request;
            if (request.Has(Intent.Fire)) Shots++;
            if (request.Has(Intent.Draw)) State.WeaponDrawn = true;
            if (request.Has(Intent.Reload)) State.Empty = false;
            if (request.Has(Intent.GetUp)) State.Posture = Posture.Standing;
        }

        public bool TryPoint(Decision goal, Vec3 origin, Vec3? contact, out Vec3 point)
        {
            point = goal switch
            {
                Decision.Patrol => origin + Vec3.Right,
                Decision.Retreat => origin + (origin - (contact ?? origin + Vec3.Forward)).Normalized() * 5,
                Decision.Flank => origin + Vec3.Right * 4,
                Decision.HelpAlly => Vec3.Right * 3,
                Decision.TakeCover => Vec3.Back * 2,
                _ => contact ?? origin
            };
            return !Blocked && (goal != Decision.TakeCover || Cover);
        }
    }

    public sealed class Replay
    {
        public readonly FakeBody Body = new FakeBody();
        public readonly Brain Brain;
        public readonly Personality Personality;
        public int Frame { get; private set; }
        public string Stage => Frame < 60 ? "Footsteps" : Frame < 180 ? "In sight" :
            Frame < 360 ? "Leg wound" : Frame < 480 ? "Knocked down" :
            Frame < 930 ? "Out of sight" : "Quiet";

        public Replay(Personality personality, uint seed)
        {
            Personality = personality;
            Brain = new Brain(Body, Body, personality, seed);
        }

        public bool Step()
        {
            var target = Vec3.Forward * 10;
            if (Frame == 0) Brain.Sense(Observation.Local(Stimulus.Steps, Body.State.Position, target));
            if (Frame >= 60 && Frame < 480)
                Brain.Sense(Observation.Look(Body.State.Position, Vec3.Forward, target, 1, false));
            if (Frame == 180) Body.WoundLeg(.8f);
            if (Frame == 360) Body.State.Posture = Posture.Down;
            if (Frame == 480) Body.WoundLeg(0);
            Frame++;
            return Brain.Tick(1f / 60, 10, default);
        }
    }
}
