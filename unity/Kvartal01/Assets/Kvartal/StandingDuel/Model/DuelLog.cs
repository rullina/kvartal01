using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;

namespace Kvartal.Duel
{
    public sealed class DuelLog : IDisposable
    {
        readonly TextWriter output;
        Bout bout;
        string label;
        Command player, rival;

        public DuelLog(string path)
        {
            output = new StreamWriter(path, false, new UTF8Encoding(true));
            output.WriteLine("trial,tick,time_s,actor,event,attack,result,zone,range_m,speed_m_s,alignment,dir_x,dir_y,dir_z,x_m,y_m,z_m,damage,force,balance,fatigue,high,low,reason,forward,right,turn,pitch,guard,step,cancel,closing_m_s");
        }

        public void Begin(Bout match, string name, uint seed)
        {
            if (bout != null) bout.Event -= Add;
            bout = match;
            label = name;
            player = rival = default;
            bout.Event += Add;
            var rules = bout.Rules;
            WriteEvent(new Notice { Cue = Cue.Reset, Distance = bout.Distance, Balance = 1,
                Reason = FormattableString.Invariant($"seed={seed} dt={Bout.Dt} delay={rules.Perception} lift={rules.RaiseTime} error={rules.Mistake} cost={rules.FatigueCost} rest={rules.Rest} return={rules.Recovery} power={rules.Power} stability={rules.Stability} acceleration={rules.Acceleration} step={rules.StepSpeed}") });
        }

        static string F(float n) => n.ToString("G9", CultureInfo.InvariantCulture);
        static string V(Vector3 p) => F(p.X) + "," + F(p.Y) + "," + F(p.Z);

        static string Cause(Notice e)
        {
            if (!string.IsNullOrEmpty(e.Reason)) return e.Reason;
            if (e.Cue == Cue.Miss) return "активная фаза завершена без пересечения";
            if (e.Cue != Cue.Contact) return "";
            return e.Impact.Result switch {
                Result.Block => "перчатка или предплечье закрывает траекторию",
                Result.Partial => e.Impact.Alignment <= .34f ? "край защиты" : "неполная опора защиты",
                Result.Glance => e.Impact.Alignment < .52f ? "касательная" : "малая скорость",
                _ => "зона тела встречена первой"
            };
        }

        void Add(Notice e)
        {
            // A shared bout resets before Begin knows the next trial's name and seed.
            // Only Begin writes the initial state. Never append it to the previous trial.
            if (e.Cue != Cue.Reset) WriteEvent(e);
        }

        void WriteEvent(Notice e)
        {
            var h = e.Impact;
            output.WriteLine($"{label},{e.Tick},{F(e.Time)},{e.Actor},{e.Cue},{e.Strike},{h.Result},{h.Zone}," +
                $"{F(e.Distance)},{F(h.Speed)},{F(h.Alignment)},{V(h.Direction)},{V(h.Point)},{F(h.Damage)}," +
                $"{F(h.Force)},{F(e.Balance)},{F(e.Fatigue)},{F(e.High)},{F(e.Low)},{Cause(e)},,,,,,,,{F(h.Speed * h.Alignment)}");
        }

        // Change-only commands, held through the next change for that actor.
        public void Record(Command a, Command b)
        {
            Write(0, ref player, a);
            Write(1, ref rival, b);
        }

        void Write(int actor, ref Command last, Command command)
        {
            if (last.Equals(command)) return;
            last = command;
            output.WriteLine($"{label},{bout.Tick},{F((bout.Tick - 1) * Bout.Dt)},{actor},Input,{command.Attack}," +
                $",,,,,,,,,,,,,,,,,,{F(command.Forward)},{F(command.Right)},{F(command.Turn)},{F(command.Pitch)}," +
                $"{command.Guard},{command.Step},{command.Cancel},");
        }

        public void Dispose()
        {
            if (bout != null) bout.Event -= Add;
            output.Dispose();
        }
    }
}
