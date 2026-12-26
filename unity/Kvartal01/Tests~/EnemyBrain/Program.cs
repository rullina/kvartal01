using System;
using System.Diagnostics;
using System.Text;
using Kvartal.Contracts;
using Kvartal.EnemyBrain;
using Kvartal.EnemyBrain.Lab;

static class Program
{
    const float Dt = 1f / 60;
    static readonly Vec3 Target = Vec3.Forward * 10;
    static int checks;

    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        checks++;
    }

    sealed class Rig
    {
        public readonly FakeBody Body = new FakeBody();
        public readonly Brain Brain;
        public Situation Situation;

        public Rig(Personality personality = Personality.Average, uint seed = 7)
        {
            Brain = new Brain(Body, Body, personality, seed);
        }

        public Decision Run(int frames, bool sight = true, float distance = 10)
        {
            for (int i = 0; i < frames; i++)
            {
                if (sight) Brain.Sense(Observation.Look(Body.State.Position, Vec3.Forward, Target, 1, false));
                Brain.Tick(Dt, distance, Situation);
            }
            return Brain.Current;
        }
    }

    static void Senses()
    {
        var r = new Rig();
        foreach (var cue in new[] {
            Observation.Look(Vec3.Zero, Vec3.Back, Target, 1, false),
            Observation.Look(Vec3.Zero, Vec3.Forward, Target * 7, 1, false),
            Observation.Look(Vec3.Zero, Vec3.Forward, Target, .1f, false),
            Observation.Look(Vec3.Zero, Vec3.Forward, Target, 1, true),
            Observation.Local(Stimulus.Steps, Vec3.Zero, Target * 2),
            Observation.Local(Stimulus.Shot, Vec3.Zero, Target * 10),
            Observation.Local(Stimulus.Car, Vec3.Zero, Target * 5),
            Observation.Local(Stimulus.Touch, Vec3.Zero, Target) })
        {
            Check(cue.Kind == Stimulus.None && cue.Point == Vec3.Zero, "rejected cue leaks position");
            r.Brain.Sense(cue);
        }
        Check(r.Run(120, false) == Decision.Patrol && r.Brain.LastKnown == null && r.Body.Shots == 0, "blind");
        foreach (var kind in new[] { Stimulus.Shot, Stimulus.Steps, Stimulus.Car, Stimulus.Touch, Stimulus.Report })
        {
            var cue = kind == Stimulus.Report ? Observation.Report(Vec3.Right, .7f)
                : Observation.Local(kind, Vec3.Zero, Vec3.Right);
            r = new Rig();
            r.Brain.Sense(cue);
            Check(r.Run(50, false) == Decision.Investigate && r.Body.Last.Destination == Vec3.Right
                && r.Body.Shots == 0, kind.ToString());
        }
        r = new Rig();
        r.Run(8);
        Check(r.Body.Shots == 0, "reaction delay");
        Check(r.Run(60) == Decision.Fight && r.Body.Shots > 0 && r.Body.Last.AimPoint != Target, "fight");
        int shots = r.Body.Shots;
        Check(r.Run(45, false) == Decision.Search && r.Body.Last.Destination == Target
            && r.Brain.Certainty < 1 && r.Body.Shots == shots, "search with no blind fire");
        Check(r.Run(480, false) == Decision.Patrol && r.Brain.LastKnown == null, "forgotten");
    }

    static void Wounds()
    {
        var brave = new Rig(Personality.Brave);
        var fearful = new Rig(Personality.Fearful);
        brave.Run(60);
        float clean = brave.Body.Last.ErrorDegrees;
        foreach (var r in new[] { brave, fearful })
        {
            r.Body.WoundLeg(.8f);
            r.Run(60);
        }
        float wounded = brave.Body.Last.ErrorDegrees;
        Check(brave.Body.State.Balance < .6f && wounded > clean + 2, "wound penalty");
        Check(brave.Brain.Current == Decision.Fight && brave.Body.Last.Has(Intent.Fire), "stumbling fire");
        Check(fearful.Brain.Current == Decision.Retreat && fearful.Body.Last.Has(Intent.Move) && !fearful.Body.Last.Has(Intent.Fire), "fear");
        fearful.Body.Blocked = true;
        Check(fearful.Run(15) == Decision.Freeze, "escape blocked");
        fearful.Situation.NearbyLosses = 1;
        Check(fearful.Run(60) == Decision.Surrender, "surrender");
        float stressed = brave.Brain.Will;
        brave.Body.WoundLeg(0);
        brave.Run(30);
        Check(brave.Body.Last.ErrorDegrees < wounded - 2 && brave.Body.State.Balance == 1, "recovery");
        brave.Run(660, false);
        Check(brave.Brain.Will > stressed, "calm time");
        var b = new FakeBody().State;
        float ideal = Brain.Error(b, 1, 0, 1);
        Check(ideal > 0 && Brain.Error(b, 0, 0, 1) > ideal && Brain.Error(b, 1, 20, 1) > ideal
            && Brain.Error(b, 1, 0, .2f) > ideal, "fear, distance, visibility");
        b.LeftArm = b.Torso = b.Movement = b.Fatigue = 1;
        Check(Brain.Error(b, 1, 0, 1) > ideal + 8 && Brain.Error(b, 0, 1000, 0) == Tuning.MaxError,
            "combined error and cap");
    }

    static void Actions()
    {
        var r = new Rig();
        r.Body.State.Posture = Posture.Down;
        r.Body.State.LeftHandWorks = r.Body.State.WeaponDrawn = false;
        r.Run(6);
        Check(r.Body.State.Posture == Posture.Down, "rises into visible danger");
        r.Situation.UnderFire = true;
        r.Run(60);
        Check(r.Body.State.WeaponDrawn && r.Body.Last.Has(Intent.Fire), "draw and fire from ground");
        r.Run(12, false);
        Check(r.Body.Last.Has(Intent.Crawl), "crawl to remembered point");
        r.Situation.UnderFire = false;
        r.Run(12, false);
        Check(r.Body.State.Posture == Posture.Standing, "safe rise");
        r.Body.State.SupportLost = true;
        r.Run(15);
        Check(r.Body.Last.Has(Intent.Step), "step");
        r.Body.State.WallInReach = true;
        r.Run(15);
        Check(r.Body.Last.Has(Intent.Brace | Intent.GrabSupport), "wall");
        r.Body.State.RightHandWorks = false;
        r.Body.State.Balance = .1f;
        r.Run(15);
        Check(r.Body.Last.Has(Intent.Crouch) && !r.Body.Last.Has(Intent.Fire), "no hands");
        r = new Rig();
        r.Body.State.Empty = true;
        r.Run(6);
        Check(r.Body.Last.Has(Intent.Reload), "reload");
        r.Situation.AllyNeedsHelp = true;
        Check(r.Run(15, false) == Decision.HelpAlly, "help");
        r.Situation = new Situation { Allies = 1 };
        Check(r.Run(60) == Decision.Flank, "flank");
        r.Situation = new Situation { Suppression = 1 };
        r.Body.Cover = true;
        Check(r.Run(60) == Decision.TakeCover, "cover");
        r.Situation.InCover = true;
        float low = r.Brain.Will;
        r.Situation.Suppression = 0;
        r.Situation.Allies = 1;
        bool peeked = false;
        for (int i = 0; i < 120; i++) peeked |= r.Run(1) == Decision.Peek && r.Body.Last.Has(Intent.Fire);
        Check(peeked && r.Brain.Will > low, "peek and recover");
        r = new Rig();
        r.Run(60);
        r.Body.Cover = true;
        r.Situation.Suppression = .6f;
        r.Run(6);
        Check(r.Brain.Current == Decision.Fight && r.Brain.Logged(Decision.TakeCover).Value >
            r.Brain.Logged(Decision.Fight).Value - Tuning.StayBonus, "hysteresis");
    }

    static string Log(uint seed, bool print)
    {
        var replay = new Replay(Personality.Average, seed);
        var log = new StringBuilder();
        string previous = null;
        for (int f = 0; f < 1080; f++)
        {
            if (!replay.Step()) continue;
            var brain = replay.Brain;
            string state = $"{brain.Current} / {brain.Reason}";
            if (print && previous != state) Console.WriteLine($"frame {f,4}  {state}");
            previous = state;
            log.Append(f).Append(state).Append(replay.Body.Last.AimPoint);
            foreach (Decision d in Enum.GetValues<Decision>())
            {
                var score = brain.Logged(d);
                log.Append(score.Value).Append(score.Reason);
            }
        }
        Check(replay.Brain.Result().Request.Decision == Decision.Patrol
            && replay.Brain.Result(Brain.History - 1).Request.Decision == Decision.Search, "outcome ring");
        return log.ToString();
    }

    static void Schedule()
    {
        var near = new Rig();
        var mid = new Rig();
        var far = new Rig();
        near.Run(600);
        mid.Run(600, true, 30);
        far.Run(600, true, 80);
        Check(near.Brain.Decisions == 100 && mid.Brain.Decisions == 50 && far.Brain.Decisions == 20, "rates");
        int first = 0;
        for (uint i = 1; i <= 40; i++)
        {
            var r = new Rig(seed: i);
            r.Run(1);
            first += r.Brain.Decisions;
        }
        Check(first > 0 && first < 20, "stagger");
    }

    static void Batch(Rig[] rigs, int frames)
    {
        for (int f = 0; f < frames; f++)
            for (int i = 0; i < rigs.Length; i++)
                rigs[i].Run(1, true, i % 3 == 0 ? 10 : i % 3 == 1 ? 35 : 80);
    }

    static void Measure(int count)
    {
        var rigs = new Rig[count];
        for (int i = 0; i < count; i++) rigs[i] = new Rig(seed: (uint)i + 1);
        Batch(rigs, 6000);
        int frames = Math.Max(120000, 6000000 / count);
        using var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        long start = Stopwatch.GetTimestamp();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Batch(rigs, frames);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        double wall = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        double used = (process.TotalProcessorTime - cpu).TotalMicroseconds;
        Check(bytes == 0, "allocated bytes " + bytes);
        Console.WriteLine($"{count,3} brains | {frames} frames | CPU {used / frames:F3} us/frame | wall {wall / frames:F3} us/frame | {bytes} B");
    }

    static void Scene(bool animate)
    {
        var actors = new[] { new Replay(Personality.Brave, 7), new Replay(Personality.Average, 8),
            new Replay(Personality.Fearful, 9) };
        var display = new StringBuilder();
        for (int f = 0; f < 1080; f++)
        {
            foreach (var a in actors) a.Step();
            if (f == 300)
            {
                Check(actors[0].Body.Last.Has(Intent.Fire) && actors[1].Body.Last.Has(Intent.Step)
                    && actors[2].Body.Last.Has(Intent.Move), "three lab profiles");
            }
            if (!animate || f % 6 != 5) continue;
            display.Clear();
            display.AppendLine($"P2.3   {f / 60f,5:F1} s   {actors[0].Stage}");
            display.AppendLine("Actor       Will  Balance   Error   Decision     Reason");
            foreach (var a in actors)
            {
                var b = a.Brain;
                display.AppendLine($"{a.Personality,-10} {b.Will,5:F2} {a.Body.State.Balance,8:F2} {b.LastRequest.ErrorDegrees,7:F2}   {b.Current,-12} {b.Reason}");
            }
            if (!Console.IsOutputRedirected) Console.SetCursorPosition(0, 0);
            Console.WriteLine(display.ToString().Replace("\n", "                      \n"));
            if (!Console.IsOutputRedirected) System.Threading.Thread.Sleep(100);
        }
        foreach (var a in actors) Check(a.Brain.Current == Decision.Patrol, "lab reset");
    }

    static void Main(string[] args)
    {
        if (Array.IndexOf(args, "--scene") >= 0)
        {
            if (!Console.IsOutputRedirected) Console.Clear();
            Scene(true);
            return;
        }
        Scene(false);
        Senses();
        Wounds();
        Actions();
        Schedule();
        string log = Log(8, true);
        Check(log == Log(8, false) && log != Log(22, false), "seeded replay");
        foreach (int count in new[] { 1, 40, 100 }) Measure(count);
        Console.WriteLine($"P2.3 passed {checks} checks");
    }
}
