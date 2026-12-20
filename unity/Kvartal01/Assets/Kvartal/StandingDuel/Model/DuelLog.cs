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
            output.WriteLine("trial,tick,time_s,actor,event,attack,result,zone,range_m,speed_m_s,alignment,dir_x,dir_y,dir_z,x_m,y_m,z_m,damage,force,balance,fatigue,high,low,reason,forward,right,turn,pitch,guard,step,cancel");
        }

        public void Begin(Bout match, string name, uint seed)
        {
            if (bout != null) bout.Event -= Add;
            bout = match;
            label = name;
            player = rival = default;
            bout.Event += Add;
            var rules = bout.Rules;
            Add(new Notice { Cue = Cue.Reset, Distance = bout.Distance, Balance = 1,
                Reason = FormattableString.Invariant($"seed={seed} dt={Bout.Dt} delay={rules.Perception} lift={rules.RaiseTime} error={rules.Mistake} cost={rules.FatigueCost} rest={rules.Rest} return={rules.Recovery} power={rules.Power} stability={rules.Stability} acceleration={rules.Acceleration} step={rules.StepSpeed}") });
        }

        static string F(float n) => n.ToString("G9", CultureInfo.InvariantCulture);
        static string V(Vector3 p) => F(p.X) + "," + F(p.Y) + "," + F(p.Z);

        void Add(Notice e)
        {
            var h = e.Impact;
            output.WriteLine($"{label},{e.Tick},{F(e.Time)},{e.Actor},{e.Cue},{e.Strike},{h.Result},{h.Zone}," +
                $"{F(e.Distance)},{F(h.Speed)},{F(h.Alignment)},{V(h.Direction)},{V(h.Point)},{F(h.Damage)}," +
                $"{F(h.Force)},{F(e.Balance)},{F(e.Fatigue)},{F(e.High)},{F(e.Low)},{e.Reason},,,,,,,");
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
                $"{command.Guard},{command.Step},{command.Cancel}");
        }

        public void Dispose()
        {
            if (bout != null) bout.Event -= Add;
            output.Dispose();
        }
    }
}
