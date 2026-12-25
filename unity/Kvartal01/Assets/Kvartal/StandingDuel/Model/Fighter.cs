using System;
using System.Numerics;
using static System.MathF;
using static Kvartal.Duel.Motion;

namespace Kvartal.Duel
{
    public enum Strike { None, Jab, Cross, Kick }
    public enum Cover { Open, High, Ribs }
    public enum Result { None, Miss, Glance, Block, Partial, Clean }
    public enum Zone { None, Head, Chest, Abdomen, LeftArm, RightArm }
    public enum Cue
    {
        Start, Cancel, Raise, Ready, Lower, Open, Contact, Effect, Miss, Interrupted,
        Control, Step, Stagger, Fall, Prediction, Reaction, Initiative, Counter, Reset
    }

    [Serializable]
    public sealed class Rules
    {
        // Time in seconds. Angles in radians, lengths in metres. Fatigue and balance are normalized.
        public float Perception = .135f, RaiseTime = .155f, Mistake = .22f;
        public float FatigueCost = .17f, Rest = .24f, Recovery = 1, Power = 1, Stability = 1;
        public float Acceleration = 13, StepSpeed = 2.55f;
    }

    public struct Command
    {
        public float Forward, Right, Turn, Pitch;
        public Strike Attack;
        public Cover Guard;
        public bool Step, Cancel;
    }

    internal static class Motion
    {
        public static float Unit(float x) => Math.Clamp(x, 0, 1);
        public static float Ease(float x) { x = Unit(x); return x * x * (3 - 2 * x); }
        public static float Approach(float value, float target, float amount) =>
            value + Math.Clamp(target - value, -amount, amount);
        public static Vector3 Forward(float yaw) => new Vector3(Sin(yaw), 0, Cos(yaw));
        public static Vector3 Right(float yaw) => new Vector3(Cos(yaw), 0, -Sin(yaw));
        public static Vector3 Limit(Vector3 v, float max) => v.LengthSquared() > max * max ?
            Vector3.Normalize(v) * max : v;
        public static Vector3 Flat(Vector3 v) => new Vector3(v.X, 0, v.Z);
        public static Vector3 Up => Vector3.UnitY;
    }

    public sealed class Fighter
    {
        public Vector3 Root, Velocity;
        public float Yaw, Pitch, Fatigue, Balance = 1, Health = 100, High, Low;
        public Strike Strike;
        public Skeleton Body, Previous;
        public bool Down, Returning;
        public bool Free => !Down && Stun <= 0 && Strike == Strike.None;
        public Vector3 Facing => Forward(Yaw);
        public float Support => Unit(Balance - Velocity.Length() * .09f -
            (Strike == Strike.Kick ? .22f : 0) - .18f * Fatigue);
        internal float Age, Load, Drive, Retract, ReturnTime, Reach, Error, RestDelay;
        internal float Stun, Dash, Wait, FallTime, Flinch, ArmKick, HandShock;
        internal Vector3 DashVelocity, Push, FallDirection;
        internal bool Live, Resolved;
        internal Footwork Feet;
        Cover desired;
        bool settled;
        int series;
        const float Dt = Bout.Dt;

        internal Fighter(float z, float yaw)
        {
            Root = new Vector3(0, 0, z);
            Yaw = yaw;
            Feet = new Footwork(this);
            Previous = Body = Skeleton.Sample(this);
            settled = true;
        }

        internal void Advance(Command input, Rules rules, Action<Cue> log)
        {
            Previous = Body;
            Live = false;
            if (Down) { FallTime += Dt; return; }
            bool free = Free;
            Stun = Max(0, Stun - Dt);
            Flinch *= .86f;
            ArmKick *= .85f;
            HandShock *= .84f;
            Yaw += Math.Clamp(input.Turn, -.23f, .23f);
            Pitch = Math.Clamp(Pitch + input.Pitch, -1.15f, 1.15f);
            if (Stun == 0 && Strike == Strike.None)
            {
                Balance = Min(1, Balance + Dt * (.34f - .13f * Fatigue));
                if ((RestDelay -= Dt) <= 0) Fatigue = Max(0, Fatigue - Dt * rules.Rest);
            }

            Vector3 wish = Limit(Facing * input.Forward + Right(Yaw) * input.Right, 1);
            if (input.Step && Free && Wait <= 0)
            {
                DashVelocity = (wish.LengthSquared() < .01f ? -Facing : wish) *
                    rules.StepSpeed * (1 - .28f * Fatigue);
                Dash = .15f;
                Wait = .52f;
                Fatigue = Unit(Fatigue + .075f);
                log(Cue.Step);
            }
            bool plant = Strike == Strike.Kick;
            var target = Dash > 0 ? DashVelocity : wish * (Stun > 0 || plant ? 0 :
                Strike != Strike.None ? .54f : 1.32f) * (1 - .3f * Fatigue);
            Velocity += Limit(target - Velocity, rules.Acceleration * Dt * (Dash > 0 ? 2 : 1));
            Root += (Velocity + Push) * Dt;
            Push *= .89f;
            Dash -= Dt;
            Wait -= Dt;

            if (Free && Dash <= 0 && input.Attack != Strike.None && input.Guard == Cover.Open &&
                High + Low < .32f && (input.Attack != Strike.Kick || !Feet.LeftAirborne))
            {
                Strike = input.Attack;
                Load = Strike == Strike.Jab ? .14f : Strike == Strike.Cross ? .20f : .245f;
                Drive = Strike == Strike.Kick ? .155f : .117f;
                Error = (++series % 2 == 0 ? 1 : -1) * (.18f * Fatigue + .07f * (1 - Support));
                Retract = (Strike == Strike.Jab ? .205f : Strike == Strike.Cross ? .27f : .38f)
                    * rules.Recovery * (1 + .85f * Fatigue);
                Age = Reach = 0;
                Returning = Resolved = false;
                Fatigue = Unit(Fatigue + rules.FatigueCost * (Strike == Strike.Jab ? .82f :
                    Strike == Strike.Cross ? 1 : 1.45f));
                RestDelay = .36f;
                log(Cue.Start);
            }
            if (Strike != Strike.None)
            {
                Age += Dt;
                if (Returning)
                {
                    if (Age - ReturnTime >= Retract)
                    {
                        Strike = Strike.None;
                        Returning = false;
                    }
                }
                else if (input.Cancel && Age < Load)
                {
                    BeginReturn(.58f);
                    log(Cue.Cancel);
                }
                else
                {
                    Live = Age >= Load;
                    Reach = Ease((Age - Load) / Drive);
                }
            }
            // A recovering hand can be brought back into a guard. The other hand rises first.
            Cover goal = Stun > 0 || (Strike != Strike.None && !Returning) ? Cover.Open : input.Guard;
            if (goal != desired)
            {
                desired = goal;
                settled = false;
                log(goal == Cover.Open ? Cue.Lower : Cue.Raise);
            }
            float delta = Dt / Max(.02f, rules.RaiseTime * (1 + .6f * Fatigue));
            High = Approach(High, desired == Cover.High ? 1 : 0, delta);
            Low = Approach(Low, desired == Cover.Ribs ? 1 : 0, delta);
            if (!settled && (desired == Cover.Open ? High + Low == 0 :
                (desired == Cover.High ? High : Low) == 1 && Free))
            {
                settled = true;
                log(desired == Cover.Open ? Cue.Open : Cue.Ready);
            }
            if (!free && Free) log(Cue.Control);
        }

        internal float Withdrawal => Returning ? Ease((Age - ReturnTime) / Retract) : 0;
        internal void BeginReturn(float factor)
        {
            Retract *= factor;
            ReturnTime = Age;
            Returning = Resolved = true;
            Live = false;
        }
    }
}
