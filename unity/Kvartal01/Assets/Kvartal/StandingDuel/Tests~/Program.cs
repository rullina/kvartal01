using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Kvartal.Duel;

static class Program
{
    static int checks;
    static void Require(bool value, string why)
    {
        if (!value) throw new Exception(why);
        checks++;
    }

    sealed class Run
    {
        public readonly Bout Model;
        public readonly List<Notice> Events = new List<Notice>();
        public readonly List<Command> Inputs = new List<Command>();
        public IEnumerable<Notice> Hits => Events.Where(e => e.Cue == Cue.Contact);
        public float Recovery => Events.Last(e => e.Cue == Cue.Control).Time -
            Events.Last(e => e.Cue == Cue.Miss).Time;

        public Run(Trial t, int fps = 60, bool reverse = false, DuelLog log = null)
        {
            Model = new Bout(null, t.Distance, t.Seed);
            Model.Event += Events.Add;
            log?.Begin(Model, t.Name, t.Seed);
            double bank = 0;
            while (Model.Tick < t.Duration)
            {
                bank += 1.0 / fps;
                while (bank >= Bout.Dt && Model.Tick < t.Duration)
                {
                    bank -= Bout.Dt;
                    t.Play(Model, (a, b) => {
                        Inputs.Add(t.Mirror ? a : b);
                        log?.Record(a, b);
                    }, reverse);
                    CheckBody(Model.Player);
                    CheckBody(Model.Rival);
                }
            }
            Require(Events.Count(e => e.Cue == Cue.Effect) == Hits.Count(), t.Name + " effect count");
            Require(Events.Count(e => e.Cue == Cue.Start) >= Hits.Count() +
                Events.Count(e => e.Cue == Cue.Miss), t.Name + " duplicated contact");
        }

        static void CheckBody(Fighter f)
        {
            var p = f.Body;
            foreach (var arm in new[] { p.Left, p.RightArm })
                Require(Math.Abs(Vector3.Distance(arm.Start, arm.Joint) - .286f) < .00001f &&
                    Math.Abs(Vector3.Distance(arm.Joint, arm.End) - .36f) < .00001f, "stretch");
            if (f.Down) return;
            if (p.FrontLeg.End.Y < .105f && f.Previous.FrontLeg.End.Y < .105f)
                Require(Vector3.Distance(p.FrontLeg.End, f.Previous.FrontLeg.End) < .001f, "lead foot slide");
        }

        public void Same(Run other)
        {
            Require(Events.SequenceEqual(other.Events), "time or event drift");
            Require(Inputs.SequenceEqual(other.Inputs), "changed command stream");
            Require(Model.Player.Health == other.Model.Player.Health &&
                Model.Rival.Health == other.Model.Rival.Health, "health drift");
        }
    }

    static void Main(string[] args)
    {
        using var log = args.Length > 0 ? new DuelLog(args[0]) : null;
        if (args.Length > 1) Trial.CompareJab(args[1]);
        var runs = new Dictionary<string, Run>();
        foreach (Trial t in Trial.All())
        {
            var run = runs[t.Name] = new Run(t, log: log);
            run.Same(new Run(t, 24));
            run.Same(new Run(t, 144));
            if (t.Kind != Drill.Round)
            {
                var reversed = new Run(t, reverse: true);
                Require(run.Hits.SequenceEqual(reversed.Hits), t.Name + " order");
            }
            Console.WriteLine($"{t.Name} {string.Join(" ", run.Hits.Select(e => e.Impact.Result))}");
        }
        foreach (var suffix in new[] { "-A", "-B" })
        {
            Run Get(Drill d) => runs[d + suffix];
            Notice Hit(Drill d) => Get(d).Hits.Single();
            Require(Get(Drill.Exchange).Hits.Count(e => e.Impact.Result == Result.Block) == 2, "exchange");
            Require(Hit(Drill.Reach).Impact.Result == Result.Clean && !Get(Drill.Far).Hits.Any(), "range");
            Require(Hit(Drill.Reach).Impact.Equals(Hit(Drill.Late).Impact), "retroactive defense");
            Require(Hit(Drill.Early).Impact.Result == Result.Block && Hit(Drill.Early).Impact.Damage == 0, "high guard");
            Require(Hit(Drill.Ribs).Impact.Result == Result.Block && Hit(Drill.Wrong).Impact.Zone == Zone.Abdomen, "low guard");
            Require(Hit(Drill.Glance).Impact.Result == Result.Glance, "incidence");
            Require(Get(Drill.Continue).Inputs.Take(22).SequenceEqual(Get(Drill.Feint).Inputs.Take(22)),
                "AI changed before diverging observation or impact");
            Require(Get(Drill.Feint).Events.Any(e => e.Cue == Cue.Reaction) &&
                Get(Drill.Feint).Events.Any(e => e.Cue == Cue.Miss), "feint not observable");
            Require(Get(Drill.Counter).Events.Any(e => e.Cue == Cue.Counter) &&
                Hit(Drill.Counter).Impact.Result == Result.Clean && !Get(Drill.Escape).Hits.Any(), "counter");
            Require(Get(Drill.Trade).Hits.Select(e => e.Actor).Distinct().Count() == 2, "tie");
            Require(Get(Drill.Return).Events.First(e => e.Cue == Cue.Miss).Tick < Hit(Drill.Return).Tick &&
                Hit(Drill.Return).Tick < Get(Drill.Return).Events.First(e => e.Cue == Cue.Control).Tick, "withdrawal");
            Require(Get(Drill.Series).Recovery > Get(Drill.Fresh).Recovery + .08f &&
                Math.Abs(Get(Drill.Fresh).Recovery - Get(Drill.Rested).Recovery) < .011f, "recovery timing");
            var fall = Get(Drill.Collapse).Model;
            Require(fall.Stopped && fall.Rival.Health * fall.Player.Health > 0, "balance loss");
            var standing = fall.Player.Down ? fall.Rival : fall.Player;
            Require(standing.Free && standing.Body.RearLeg.End.Y < .106f, "kick held after stop");
            for (int i = 0; i < 2; ++i)
            {
                fall.Reset();
                Require(fall.Tick == 0 && !fall.Stopped && fall.Player.Body.Equals(new Bout().Player.Body) &&
                    fall.Rival.Health == 100 && fall.Player.Fatigue == 0, "reset");
                for (int j = 0; j < 27; j++) fall.Play(new Command { Guard = Cover.High });
            }
        }
        Require(Contacts.Sweep(new Vector3(-1, 0, 0), new Vector3(2, 0, 0), .15f) < .5f,
            "crosses both boundaries in one step");
        var probe = new Bout(null, 1.1f);
        probe.Step(new Command { Attack = Strike.Jab }, default);
        Require(!Contacts.Find(probe.Player, probe.Player, probe.Rules).Hit, "self");
        var edge = new Bout(null, .58f);
        for (int i = 0; i < 620; i++)
        {
            edge.Step(new Command { Forward = 1, Step = i % 70 == 0 }, new Command { Forward = -.6f });
            Require(edge.Distance >= .57999f && edge.Rival.Root.Length() < 2.33001f &&
                edge.Player.Root.Length() < 2.33001f, "separation at ring edge");
        }
        int interrupts = 0;
        probe.Event += e => { if (e.Cue == Cue.Interrupted) interrupts++; };
        for (int i = 0; i < 135; i++)
            probe.Step(default, new Command { Attack = i == 15 ? Strike.Jab : 0 });
        Require(interrupts == 1 && probe.Rival.Free, "interrupted arm must return");
        Require(runs["Round-A"].Events.Any(e => e.Cue == Cue.Initiative), "no autonomous attack");
        Console.WriteLine($"PASS {runs.Count} trials at 24/60/144 Hz, {checks} assertions");
    }
}
