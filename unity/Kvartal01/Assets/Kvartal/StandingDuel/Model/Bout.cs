using System;
using System.Numerics;
using static System.MathF;
using static Kvartal.Duel.Motion;

namespace Kvartal.Duel
{
    public struct Notice
    {
        public int Tick, Actor;
        public float Time, Distance, Fatigue, Balance, High, Low;
        public Strike Strike;
        public Cue Cue;
        public Impact Impact;
        public string Reason;
    }

    public sealed class Bout
    {
        public const float Dt = .01f;
        const float Radius = 2.33f, HalfGap = .29f;
        public Fighter Player { get; private set; }
        public Fighter Rival { get; private set; }
        public int Tick { get; private set; }
        public readonly Rules Rules;
        public event Action<Notice> Event;
        public bool Stopped => Player.Down || Rival.Down;
        public float Distance => Vector3.Distance(Player.Root, Rival.Root);
        readonly Action<Cue> reportA, reportB;
        Opponent brain;
        public string Decision => brain.Reason;

        public Bout(Rules rules = null, float distance = 1.45f, uint seed = 219)
        {
            Rules = rules ?? new Rules();
            reportA = c => Report(Player, c);
            reportB = c => Report(Rival, c);
            Reset(distance, seed);
        }

        public void Reset(float distance = 1.45f, uint seed = 219)
        {
            distance = Math.Clamp(distance, 2 * HalfGap, 2 * Radius);
            Player = new Fighter(-distance / 2, 0);
            Rival = new Fighter(distance / 2, PI);
            Tick = 0;
            brain = new Opponent(seed);
            Report(Player, Cue.Reset);
        }

        void Report(Fighter f, Cue cue, Impact hit = default, string why = null)
        {
            Event?.Invoke(new Notice {
                Tick = Tick, Time = (Tick - (hit.Hit ? 1 - hit.Fraction : 0)) * Dt,
                Actor = f == Player ? 0 : 1, Strike = f.Strike, Distance = Distance, Cue = cue,
                Fatigue = f.Fatigue, Balance = f.Balance, High = f.High, Low = f.Low,
                Impact = hit, Reason = why
            });
        }

        public Command Play(Command input, bool mirror = false)
        {
            if (Stopped) { Step(default, default); return default; }
            Fighter bot = mirror ? Player : Rival;
            var response = brain.Think(bot, new Sight(bot, mirror ? Rival : Player), Rules, Tick);
            if (brain.Decided) Report(bot, brain.Cue, default, brain.Reason);
            if (mirror) Step(response, input);
            else Step(input, response);
            return response;
        }

        public void Step(Command a, Command b, bool reverse = false)
        {
            Tick++;
            if (Stopped)
            {
                // Finish the fall and retract the other fighter's striking limb.
                // No fresh inputs, AI decisions or hit tests after the stop.
                Player.Advance(default, Rules, reportA);
                Rival.Advance(default, Rules, reportB);
                Separate();
                Pose(Player);
                Pose(Rival);
                return;
            }
            if (reverse) Rival.Advance(b, Rules, reportB);
            Player.Advance(a, Rules, reportA);
            if (!reverse) Rival.Advance(b, Rules, reportB);

            Separate();
            Pose(Player);
            Pose(Rival);
            var x = Contacts.Find(Player, Rival, Rules);
            var y = Contacts.Find(Rival, Player, Rules);
            // Freeze both candidates before effects. A genuine tie lands both ways.
            bool both = x.Hit && y.Hit && Abs(x.Fraction - y.Fraction) < .0001f;
            if (x.Hit && (!y.Hit || x.Fraction <= y.Fraction)) Apply(Player, Rival, x, both);
            if (y.Hit && Rival.Live) Apply(Rival, Player, y, both);
            if (x.Hit && Player.Live) Apply(Player, Rival, x, both);
            Finish(Player);
            Finish(Rival);
        }

        void Separate()
        {
            Player.Root = Limit(Player.Root, Radius);
            Rival.Root = Limit(Rival.Root, Radius);
            var delta = Rival.Root - Player.Root;
            if (delta.LengthSquared() >= 4 * HalfGap * HalfGap) return;
            var axis = delta.LengthSquared() < 1e-9f ? Player.Facing : Vector3.Normalize(delta);
            var mid = (Player.Root + Rival.Root) * .5f;
            // Keep both ends of the separation segment inside the circle. Clipping just
            // the outer fighter after separation would squeeze the pair against the edge.
            float along = Vector3.Dot(mid, axis);
            var tangent = Limit(mid - axis * along, Sqrt(Radius * Radius - HalfGap * HalfGap));
            float room = Max(0, Sqrt(Max(0, Radius * Radius - tangent.LengthSquared())) - HalfGap);
            mid = tangent + axis * Math.Clamp(along, -room, room);
            Player.Root = mid - axis * HalfGap;
            Rival.Root = mid + axis * HalfGap;
        }

        static void Pose(Fighter f)
        {
            f.Feet.Advance(f);
            f.Body = Skeleton.Sample(f);
        }

        void Finish(Fighter f)
        {
            if (!f.Live || f.Reach < 1) return;
            f.BeginReturn(1.32f);
            f.Balance = Max(.01f, f.Balance - .085f);
            Report(f, Cue.Miss, new Impact { Result = Result.Miss, Direction = f.Facing });
        }

        void Apply(Fighter a, Fighter b, Impact h, bool simultaneous)
        {
            Report(a, Cue.Contact, h);
            a.Reach = Ease((a.Age - (1 - h.Fraction) * Dt - a.Load) / a.Drive);
            a.BeginReturn(1);
            a.HandShock = .9f;
            a.Push -= Flat(h.Direction) * .22f;
            if (h.Zone == Zone.LeftArm || h.Zone == Zone.RightArm) b.ArmKick = 1;
            b.Flinch = Min(1, b.Flinch + h.Force * .65f);
            b.Push += Flat(h.Direction) * (.18f + h.Force * .83f);
            b.Health = Max(0, b.Health - h.Damage);
            b.Balance -= h.Force * (.45f + .37f * (1 - b.Support)) / Max(.1f, Rules.Stability);
            Report(b, Cue.Effect, h);
            if (b.Balance <= 0 || b.Health <= 0)
            {
                b.Down = true;
                b.FallDirection = Flat(h.Direction).LengthSquared() > .02f ?
                    Vector3.Normalize(Flat(h.Direction)) : -b.Facing;
                Report(b, Cue.Fall, h, b.Health <= 0 ? "health" : "support");
            }
            if (h.Force > .46f || b.Down)
            {
                b.Stun = .075f + .105f * h.Force;
                if (b.Balance < .45f)
                {
                    b.Stun += .14f;
                    b.Push += Flat(h.Direction) * 1.1f;
                    Report(b, Cue.Stagger, h);
                }
                if (!simultaneous && b.Strike != Strike.None && !b.Returning)
                {
                    b.BeginReturn(.81f);
                    Report(b, Cue.Interrupted, h);
                }
            }
            a.Body = Skeleton.Sample(a);
            b.Body = Skeleton.Sample(b);
        }
    }
}
