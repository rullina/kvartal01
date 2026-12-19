using System;
using Kvartal.Actors.AI;
using Kvartal.Contracts;

namespace Kvartal.DemoReactions
{
    // One PoliceAI unit per encounter. Replacing it on reset also releases PoliceAI.Add's
    // GotUp subscription. Cover is the authored foot position behind a prop, not its centre.
    internal sealed class SwatTactics : IPoliceActor, IAimTarget, ILineOfSight
    {
        public const double MaxHp = 300;
        public double Hp { get; private set; } = MaxHp;
        public bool Alive => Hp > 0;
        public bool IsValid => true;
        public bool IsDown { get; private set; }
        public bool IsRising { get; private set; }
        public string Kind => "swat";
        public Vec3 Position { get; set; }
        public bool CrouchWanted { get; set; }
        public bool HasGoal { get; private set; }
        public Vec3 Goal { get; private set; }
        public bool Aiming { get; private set; }
        public bool Alert => unit != null;
        public bool Peeking => unit != null && unit.State == PoliceAI.UnitState.Peek;
        public event Action GotUp;

        readonly PoliceAI police;
        PoliceAI.Unit unit;
        Vec3 player;
        Vec3 IAimTarget.Position => player;
        bool clear;
        int remaining;
        double gap;

        public SwatTactics()
        {
            police = new PoliceAI(new XorShiftRandom(0xD204), this, null) { Target = this };
        }

        public void AlertAt(Vec3 cover)
        {
            if (Alive && !Alert) unit = police.Add(this, cover);
        }

        public void TakeCover(Vec3 position)
        {
            Goal = position;
            HasGoal = true;
            CrouchWanted = false;
        }

        public void Arrive() => HasGoal = false;

        public bool ClearShot(IPoliceActor actor, IAimTarget target) => clear;

        public void AimAt(IAimTarget target, bool hold)
        {
            Aiming = hold && target != null;
            remaining = 0;
        }

        public void ShootAt(IAimTarget target)
        {
            Aiming = true;
            remaining = 3;
            gap = .18;
        }

        public void Interrupt()
        {
            remaining = 0;
            Aiming = false;
        }

        public void Advance(double dt, Vec3 target, bool visible, bool down, bool rising)
        {
            bool stood = IsRising && !down && !rising;
            player = target;
            clear = visible;
            IsDown = down;
            IsRising = rising;
            if (!Alive || !Alert) return;
            if (down || rising) { Interrupt(); return; }
            if (stood && !HasGoal) GotUp?.Invoke();
            police.Step(dt);
            gap = Math.Max(0, gap - dt);
        }

        // Recheck the line from the actual muzzle on every round, including mid-burst.
        public bool TryRound(bool ready, bool lineClear)
        {
            if (!Alive || remaining == 0 || !Peeking || !Aiming || !ready || gap > 0) return false;
            if (!lineClear) { remaining = 0; return false; }
            gap = .13;
            remaining--;
            return true;
        }

        public bool Damage(double amount, string zone)
        {
            if (!Alive || !(amount > 0) || double.IsInfinity(amount)) return false;
            // actor.gd: SWAT plate, unprotected limbs and head. A D1 token never changes HP.
            double scale = zone switch { "torso" => .75, "arm" => .45, "leg" => .6, "head" => 4, _ => 1 };
            Hp = Math.Max(0, Hp - amount * scale);
            if (!Alive) Interrupt();
            return !Alive;
        }
    }
}
