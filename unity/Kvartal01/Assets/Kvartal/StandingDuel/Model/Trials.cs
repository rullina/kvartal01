using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Kvartal.Duel
{
    public enum Drill
    {
        Exchange, Reach, Far, Early, Late, Wrong, Ribs, Continue, Feint, Counter, Escape,
        Trade, Return, Fresh, Series, Rested, Glance, Collapse, Round
    }

    // The fixtures prescribe inputs only. No contact, outcome, or AI decision is scheduled.
    public sealed class Trial
    {
        public readonly Drill Kind;
        public readonly bool Mirror;
        public readonly float Distance;
        public readonly uint Seed;
        public readonly int Duration;
        public string Name => Kind + (Mirror ? "-B" : "-A");

        public Trial(Drill kind, bool mirror = false)
        {
            Kind = kind;
            Mirror = mirror;
            Distance = kind switch {
                Drill.Far => 1.54f, Drill.Wrong or Drill.Ribs => 1.04f,
                Drill.Continue or Drill.Feint => 1.06f,
                Drill.Counter or Drill.Escape => 1.26f, Drill.Round => 1.46f,
                Drill.Fresh or Drill.Series or Drill.Rested => 1.54f, Drill.Collapse => .96f, _ => 1.10f
            };
            Seed = kind == Drill.Round ? 319u : 4u;
            Duration = kind switch {
                Drill.Round => 1500, Drill.Counter or Drill.Escape => 205,
                Drill.Exchange => 160, Drill.Collapse => 350,
                Drill.Series => 400, Drill.Rested => 880, Drill.Fresh => 130, _ => 115
            };
        }

        public static IEnumerable<Trial> All()
        {
            foreach (Drill kind in Enum.GetValues(typeof(Drill)))
            {
                yield return new Trial(kind);
                if (kind != Drill.Round) yield return new Trial(kind, true);
            }
        }

        // Compare the first jab with the same pose played through to full extension.
        // Only the reference copy has no collision response. No opponent decisions here.
        public static void CompareJab(string path)
        {
            using var file = new StreamWriter(path);
            file.WriteLine("orientation,t_s,open_loop_m,live_m,open_wrist_m,active_wrist_m,foot_drift_m");
            foreach (bool mirror in new[] { false, true })
            {
                var trial = new Trial(Drill.Exchange, mirror);
                var bout = new Bout(null, trial.Distance, trial.Seed);
                var control = new Bout(null, trial.Distance, trial.Seed);
                var lead = mirror ? bout.Rival : bout.Player;
                var target = mirror ? bout.Player : bout.Rival;
                var otherLead = mirror ? control.Rival : control.Player;
                var otherTarget = mirror ? control.Player : control.Rival;
                string side = mirror ? "B" : "A";
                var foot = target.Body.FrontLeg.End;
                var tip = lead.Body.Left.End;
                var axis = lead.Facing;
                float Fist(Fighter f) => Vector3.Dot(f.Body.Left.End - tip, axis);
                float Guard(Fighter f) => Vector3.Dot(f.Body.RightArm.End - f.Body.Chest, -axis);
                void Extend(Fighter f, Command input)
                {
                    f.Advance(input, control.Rules, _ => { });
                    f.Feet.Advance(f);
                    f.Body = Skeleton.Sample(f);
                    if (f.Live && f.Reach >= 1) f.BeginReturn(1.32f);
                }
                while (bout.Tick < 66)
                {
                    trial.Play(bout, (a, b) => { Extend(control.Player, a); Extend(control.Rival, b); });
                    float drift = Vector3.Distance(foot, target.Body.FrontLeg.End);
                    file.WriteLine(FormattableString.Invariant($"{side},{bout.Tick * Bout.Dt:F3},{Fist(otherLead):F6},{Fist(lead):F6},{Guard(otherTarget):F6},{Guard(target):F6},{drift:F6}"));
                }
            }
        }

        // Input transitions from a continuous console session on the .NET model.
        static Command Session(int i)
        {
            return new Command {
                Forward = (i >= 474 && i < 529) || (i >= 964 && i < 1080) ? 1 : 0,
                Attack = i switch {
                    51 or 802 or 1135 or 1181 => Strike.Jab, 229 or 1080 => Strike.Kick,
                    368 or 1392 => Strike.Cross, _ => Strike.None
                },
                Step = i == 415 || i == 750,
                Guard = (i >= 97 && i < 153) || (i >= 269 && i < 318) || (i >= 580 && i < 699)
                    || (i >= 846 && i < 964) || (i >= 1233 && i < 1342) ? Cover.High :
                    (i >= 699 && i < 750) || i >= 1438 ? Cover.Ribs : Cover.Open
            };
        }

        public void Play(Bout bout, Action<Command, Command> record = null, bool reverse = false)
        {
            int i = bout.Tick;
            var a = new Command { Attack = i == 30 ? Strike.Jab : 0 };
            var b = new Command();
            switch (Kind)
            {
                case Drill.Round: a = Session(i); break;
                case Drill.Continue:
                case Drill.Feint:
                case Drill.Counter:
                case Drill.Escape:
                    a.Attack = i == 1 ? Strike.Jab : 0;
                    a.Cancel = Kind == Drill.Feint && i == 12;
                    if (Kind == Drill.Escape && i == 135) a.Step = true;
                    break;
                case Drill.Exchange:
                    if (i >= 16 && i < 58) b.Guard = Cover.High;
                    if (i == 76) b.Attack = Strike.Jab;
                    if (i >= 71) a.Guard = Cover.High;
                    break;
                case Drill.Early: if (i >= 16 && i < 80) b.Guard = Cover.High; break;
                case Drill.Late: if (i >= 53) b.Guard = Cover.High; break;
                case Drill.Wrong:
                case Drill.Ribs:
                    a.Attack = i == 30 ? Strike.Kick : 0;
                    if (i >= 16) b.Guard = Kind == Drill.Wrong ? Cover.High : Cover.Ribs;
                    break;
                case Drill.Trade: b.Attack = a.Attack; break;
                case Drill.Return:
                    if (i < 3) a.Pitch = .18f;
                    b.Attack = i == 44 ? Strike.Jab : 0;
                    break;
                case Drill.Glance: if (i == 1 || i == 2) a.Turn = .125f; break;
                case Drill.Collapse:
                    a.Forward = bout.Distance > 1.04f ? 1 : 0;
                    a.Attack = i % 89 == 15 ? Strike.Kick : 0;
                    break;
                case Drill.Fresh:
                case Drill.Series:
                case Drill.Rested:
                    a.Attack = i == Duration - 100 || (Kind != Drill.Fresh && (i == 0 || i == 73 ||
                        i == 146 || i == 219)) ? Strike.Jab : 0;
                    break;
            }
            if (Kind == Drill.Round || Kind == Drill.Continue || Kind == Drill.Feint ||
                Kind == Drill.Counter || Kind == Drill.Escape)
            {
                b = bout.Play(a, Mirror);
                if (Mirror) (a, b) = (b, a);
            }
            else
            {
                if (Mirror) (a, b) = (b, a);
                bout.Step(a, b, reverse);
            }
            record?.Invoke(a, b);
        }
    }
}
