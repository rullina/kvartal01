using System;
using Kvartal.Contracts;

namespace Kvartal.Crowd
{
    public enum GuestState { Seated, Rising, Fleeing, Crouched }

    /// <summary>
    /// Движение гостя после тревоги (guest.gd: _physics_process, _stand, _move; actor.gd: крик беглеца).
    /// Чистая логика без движка: сидит, пока не выйдет задержка тревоги, встаёт 0,43 с, потом идёт по маршруту
    /// (шаг 1 и 2 — медленнее, дальше быстрее), на конце маршрута приседает. Без столкновений: упор в мебель и
    /// других людей, падения и выбивание стульев делает слой физики Unity.
    /// Числа движения перенесены из GDScript, но по эталону Godot не сверялись (там это CharacterBody3D).
    /// </summary>
    public sealed class GuestRunner
    {
        public const double RiseTime = 0.43;
        public const double ReachRadius = 0.27;

        public readonly int N;
        public GuestState State { get; private set; } = GuestState.Seated;
        public Vec3 Position;
        public Vec3 Velocity;
        /// <summary>Поворот вокруг Y в осях Godot (направление «вперёд» = −Z при yaw 0).</summary>
        public double Yaw;
        public Vec3[] Path = new Vec3[0];
        public int Waypoint;
        public double Delay = -1.0;
        public double RiseLeft;
        public double Limp;
        public double Stalled;
        public bool Alive = true;
        /// <summary>Пока true, гость бежит (Actor.fleeing): включает таймер крика.</summary>
        public bool Fleeing { get; private set; }
        public bool CrouchWanted { get; private set; }
        public int Pace { get; private set; } = 1;
        public double ScreamLeft;

        Vec3 previous;

        public GuestRunner(int n, Vec3 position, double yaw, Vec3[] path)
        {
            N = n;
            Position = position;
            Yaw = yaw;
            Path = path ?? new Vec3[0];
            previous = position;
        }

        public bool Seated { get { return State == GuestState.Seated; } }

        /// <summary>guest.alert(wait): берём меньшую из задержек.</summary>
        public void Alert(double wait)
        {
            if (!Alive || !Seated)
                return;
            Delay = Delay < 0.0 ? wait : Math.Min(Delay, wait);
        }

        /// <summary>Шаг физики. random — GDScript randf() (0..1), нужен для крика при вставании. Возвращает true, если пора крикнуть.</summary>
        public bool Step(double dt, Func<double> random)
        {
            if (!Alive)
                return false;
            if (State == GuestState.Seated)
            {
                if (Delay >= 0.0)
                {
                    Delay -= dt;
                    if (Delay <= 0.0)
                        Stand(random);
                }
                return false;
            }
            bool scream = false;
            if (State == GuestState.Rising)
            {
                RiseLeft -= dt;
                if (RiseLeft <= 0.0)
                    State = GuestState.Fleeing;
                return false;
            }
            if (State == GuestState.Fleeing)
            {
                bool hasGoal = false;
                Vec3 goal = default(Vec3);
                if (Waypoint < Path.Length)
                {
                    while (Waypoint < Path.Length && Dist(Position, Path[Waypoint]) < ReachRadius)
                        Waypoint++;
                    if (Waypoint < Path.Length)
                    {
                        goal = Path[Waypoint];
                        hasGoal = true;
                        Pace = Waypoint < 2 ? 1 : 2;
                    }
                    else
                    {
                        Fleeing = false;
                        CrouchWanted = true;
                        State = GuestState.Crouched;
                    }
                }
                if (State == GuestState.Fleeing)
                    Move(dt, hasGoal, goal);
                if (Fleeing)
                {
                    ScreamLeft -= dt;
                    if (ScreamLeft <= 0.0)
                    {
                        ScreamLeft = 2.5 + (8.0 - 2.5) * random();
                        if (random() < 0.6)
                            scream = true;
                    }
                }
            }
            else
            {
                // присел: скорость гаснет
                Velocity = Lerp(Velocity, Vec3.Zero, 1.0 - Math.Exp(-dt * 10.0));
            }
            return scream;
        }

        void Stand(Func<double> random)
        {
            State = GuestState.Rising;
            Fleeing = true;
            RiseLeft = RiseTime;
            ScreamLeft = 0.1 + (3.0 - 0.1) * random();
            previous = Position;
        }

        void Move(double dt, bool hasGoal, Vec3 goal)
        {
            Vec3 desired = Vec3.Zero;
            if (hasGoal)
            {
                var delta = new Vec3(goal.X - Position.X, 0f, goal.Z - Position.Z);
                float len = delta.Length;
                double top = (Pace == 1 ? 3.1 : 4.6) * (1.0 - Limp * 0.5);
                desired = len > 0f ? delta * (float)(1.0 / len * Math.Min(len * 7.5, top)) : Vec3.Zero;
                if (Dist(previous, Position) < 0.13)
                    Stalled += dt;
                else
                {
                    Stalled = 0.0;
                    previous = Position;
                }
                if (Stalled > 0.32 && desired.Length > 0f)
                {
                    double side = N % 2 != 0 ? 1.0 : -1.0;
                    Vec3 dn = desired.Normalized();
                    desired = desired + dn.Cross(new Vec3(0f, 1f, 0f)) * (float)(side * 2.0 * Math.Cos(Stalled * 5.0));
                }
                if (Stalled > 1.6 && Waypoint + 1 < Path.Length)
                {
                    Waypoint++;
                    Stalled = 0.0;
                }
            }
            var flat = new Vec3(Velocity.X, 0f, Velocity.Z);
            Vec3 hv = Lerp(flat, desired, 1.0 - Math.Exp(-dt * 10.0));
            Velocity = hv;
            if (hv.Length > 0.18f)
                Yaw = LerpAngle(Yaw, Math.Atan2(-(double)hv.X, -(double)hv.Z), 1.0 - Math.Exp(-dt * 11.0));
            Position = Position + hv * (float)dt;
        }

        static double Dist(Vec3 a, Vec3 b)
        {
            return (a - b).Length;
        }

        static Vec3 Lerp(Vec3 a, Vec3 b, double t)
        {
            float k = (float)t;
            return new Vec3(a.X + (b.X - a.X) * k, a.Y + (b.Y - a.Y) * k, a.Z + (b.Z - a.Z) * k);
        }

        /// <summary>lerp_angle из Godot: короткая дуга.</summary>
        public static double LerpAngle(double from, double to, double weight)
        {
            double diff = (to - from) % (2.0 * Math.PI);
            double shortest = (2.0 * diff) % (2.0 * Math.PI) - diff;
            return from + shortest * weight;
        }
    }
}
