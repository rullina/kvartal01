using System;

namespace Kvartal.Game.Checks
{
    // One decision per rendered frame. Only measured outcomes advance the route.
    internal sealed class ReplayRoute
    {
        internal enum Stage { Startup, Walk, Enter, Drive, Brake, Exit, Approach, AimPlate, HitPlate,
            AimPane, Shatter, ReturnFire, ReloadScene, LoadScene, Restarted, Resumed }
        internal enum Command { None, Forward, Interact, Brake, Look, Fire, Reset, Save, Load }
        internal struct Sample
        {
            public int Scene, Shots, Magazine, Hits, TargetHp, Shards, Replies, Bullets, Officers, Checkpoint;
            public bool Ready, Drawn, WaitingForTrigger, Driving, Walking, Broken, Alert, Damaged, PaneHit, PoliceHit;
            public float Walked, Driven, Speed, Remaining, ToLine, AimError;
            public double Hp;
        }

        public Stage Current { get; private set; }
        public int Frames => frames;
        int frames, scene, magazine;
        readonly bool resume;
        public ReplayRoute(bool resume) => this.resume = resume;
        public bool Loading => Current == Stage.ReloadScene || Current == Stage.LoadScene;

        static void Require(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException(reason);
        }

        void Next(Stage next)
        {
            Current = next;
            frames = 0;
        }

        public Command Step(Sample s)
        {
            Require(++frames <= 900, "stage timeout");
            if (Current != Stage.Startup && !Loading)
                Require(s.Scene == scene, "unexpected scene change");

            switch (Current)
            {
                case Stage.Startup:
                case Stage.ReloadScene:
                case Stage.LoadScene:
                    if (Loading && s.Scene == scene) break;
                    if (!s.Ready || frames < 3) break;
                    Require(s.Walking && !s.Driving && s.Hp == 100 && !s.Damaged &&
                        s.Shots == 0 && s.Bullets == 0 && s.Magazine == 8 && s.Hits == 0 &&
                        s.TargetHp == 100 && !s.Broken && s.Shards == 0 && s.Replies == 0 && !s.Alert,
                        "unclean courtyard");
                    if (Current == Stage.LoadScene)
                    {
                        Require(s.Checkpoint == 2 && s.ToLine < .5f, "wrong restored checkpoint");
                        if (s.Officers != 4) break;
                        Next(Stage.Resumed);
                        break;
                    }
                    Require(s.Checkpoint == 0 && s.Officers == 0, "unexpected initial mission or squad");
                    if (Current == Stage.ReloadScene)
                    {
                        Require(s.Walked < .5f, "restart missed spawn");
                        Next(Stage.Restarted);
                        break;
                    }
                    scene = s.Scene;
                    if (resume)
                    {
                        Next(Stage.LoadScene);
                        return Command.Load;
                    }
                    magazine = s.Magazine;
                    Next(Stage.Walk);
                    break;

                case Stage.Walk:
                    Require(s.Walking && !s.Driving, "unexpected seat");
                    if (s.Walked < 3.35f) return Command.Forward;
                    Next(Stage.Enter);
                    return Command.Interact;
                case Stage.Enter:
                    if (s.Driving && !s.Walking && s.Checkpoint == 1) Next(Stage.Drive);
                    break;
                case Stage.Drive:
                    Require(s.Driving && !s.Walking, "lost seat");
                    if (s.Remaining > 1.35f) return s.Speed < 3.5f ? Command.Forward : Command.None;
                    Require(s.Driven > 12 && s.Speed > 2, "insufficient drive");
                    Next(Stage.Brake);
                    return Command.Brake;
                case Stage.Brake:
                    Require(s.Driving, "unexpected exit");
                    if (s.Speed > .12f) return Command.Brake;
                    Next(Stage.Exit);
                    return Command.Interact;
                case Stage.Exit:
                    if (!s.Driving && s.Walking && s.Ready && s.Checkpoint == 2 && s.Officers == 4)
                    {
                        Next(Stage.Approach);
                        return Command.Save;
                    }
                    break;
                case Stage.Approach:
                    if (s.ToLine > .35f) return s.AimError > 2 ? Command.Look : Command.Forward;
                    Next(Stage.AimPlate);
                    break;
                case Stage.AimPlate:
                case Stage.AimPane:
                    if (!s.Ready || !s.Drawn || frames < 3) break;
                    if (s.AimError > .15f) return Command.Look;
                    if (Current == Stage.AimPane && (frames < 14 || s.WaitingForTrigger)) break;
                    if (Current == Stage.AimPlate)
                        Require(!s.Alert && s.Replies == 0 && !s.Damaged && s.Hp == 100, "combat before first shot");
                    Require(!s.Broken && s.Shots == (Current == Stage.AimPlate ? 0 : 1) &&
                        s.Hits == s.Shots && s.Magazine == magazine - s.Shots, "unexpected shot or impact");
                    Next(Current == Stage.AimPlate ? Stage.HitPlate : Stage.Shatter);
                    return Command.Fire;
                case Stage.HitPlate:
                    if (s.Shots == 1 && s.Magazine == magazine - 1 && s.Hits == 1 &&
                        s.TargetHp == 75 && s.Checkpoint == 3 && !s.Broken) Next(Stage.AimPane);
                    break;
                case Stage.Shatter:
                    if (s.Shots == 2 && s.Magazine == magazine - 2 && s.PaneHit && s.Broken && s.Shards > 0)
                        Next(Stage.ReturnFire);
                    break;
                case Stage.ReturnFire:
                    Require(s.Shots == 2 && s.Broken && s.TargetHp == 75 && s.Checkpoint == 3, "unexpected combat state");
                    if (!s.Alert || s.Replies < 1 || !s.PoliceHit || !s.Damaged || !(s.Hp > 0 && s.Hp < 100)) break;
                    Next(Stage.ReloadScene);
                    return Command.Reset;
            }
            return Command.None;
        }
    }
}
