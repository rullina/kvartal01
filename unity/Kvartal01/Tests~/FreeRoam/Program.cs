using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.State;
using Kvartal.Story.FreeRoam;

static class Program
{
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }

    static void Main()
    {
        Trace("drive");
        Trace("skip");
        foreach (int hz in new[] { 30, 60, 120 }) Timing(hz);
        foreach (bool via103 in new[] { false, true }) RouteChecks(via103);
        var world = new RouteInput();
        var a = new FreeRoamArrival(new Route(new Objectives()), world);
        string order = "";
        a.Parked += () => order += "P";
        a.OnFoot += () => order += "W";
        a.SeatRequested += () => order += "S";
        a.Begin(ArrivalStart.DriveNiva);
        Check(order == "PWS", "--drive-niva");
        var settings = new Settings();
        var remap = new FreeRoamArrival(new Route(new Objectives()), new RouteInput());
        remap.Begin();
        Check(settings.BindKey(K.Space, K.W), "remap skip");
        Check(!remap.Key(settings.Code(K.Space), true, false), "old key");
        Check(remap.Key(settings.Code(K.W), true, false), "new key");
        remap.Tick(1.65);
        Check(remap.Phase == ArrivalPhase.Walking && !remap.CanBegin, "automatic after first skip");
        var large = new FreeRoamArrival(new Route(new Objectives()), new RouteInput());
        large.Begin();
        large.Tick(6.925);
        Check(Math.Abs(large.Frame.Lid + 0.8775) < 1e-5, "carry time across park");
        large.Tick(3);
        Check(large.Phase == ArrivalPhase.Walking, "long frame");
        Console.WriteLine($"PASS {checks} checks");
    }

    static void Trace(string name)
    {
        using var trace = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name + ".json")));
        var w = new RouteInput();
        var a = new FreeRoamArrival(new Route(new Objectives()), w);
        var events = new List<string>();
        a.Parked += () => events.Add("parked");
        a.OnFoot += () => events.Add("on_foot");
        a.Begin();
        int i = 0;
        foreach (var row in trace.RootElement.EnumerateArray())
        {
            i++;
            JsonElement Get(string key) => row.GetProperty(key);
            void Near(string key, float value) =>
                Check(Math.Abs(Get(key).GetDouble() - value) < 1e-5, $"{name}/{i} {key} {Get(key)} != {value}");
            void Position(string key, Vec3 v)
            {
                var j = Get(key);
                var p = new Vec3(j[0].GetSingle(), j[1].GetSingle(), j[2].GetSingle());
                Check(v.DistanceTo(p) < 1e-5f, $"{name}/{i} {key} {p} != {v}");
            }
            int code = Get("key").GetInt32();
            if (code != 0) Check(a.Key(code, true, Get("echo").GetBoolean()) != Get("echo").GetBoolean(), "input consumption");
            a.Tick(Get("dt").GetDouble());
            var f = a.Frame;
            Check(events.SequenceEqual(Get("events").EnumerateArray().Select(e => e.GetString())), $"{name}/{i} events");
            Check(w.ControlsEnabled == Get("controls").GetBoolean(), "controls");
            Check(w.Walking == Get("player_camera").GetBoolean() && !w.Driving, "camera owner");
            Check(a.ShowHint == Get("hint").GetBoolean(), "skip hint");
            Position("car", f.Car);
            Near("wheel", f.Wheel);
            Near("bounce", f.Bounce);
            Near("tilt", f.Tilt);
            Near("stop", f.StopLight);
            Near("lid", f.Lid);
            Near("light", f.BootLight);
            if (w.Walking)
            {
                Position("feet", w.PlayerPos);
                Near("yaw", ArrivalFrame.Yaw);
                Near("pitch", ArrivalFrame.Pitch);
            }
            else
            {
                Position("camera", f.Camera);
                var d = f.Target - f.Camera;
                Position("forward", new Vec3(d.X / d.Length, d.Y / d.Length, d.Z / d.Length));
                Near("fov", f.Fov);
            }
        }
        Check(w.Walking && i == (name == "drive" ? 14 : 7), "complete trace");
        Console.WriteLine($"PASS Godot {name}, {i} samples");
    }

    static void Timing(int hz)
    {
        var world = new RouteInput();
        var a = new FreeRoamArrival(new Route(new Objectives()), world);
        double dt = 1f / hz;
        void Advance(int n) { for (int i = 0; i < n; i++) a.Tick(dt); }
        a.Tick(10);
        Check(!a.Key(K.E, true, false), "not running");
        a.Begin();
        world.Loading = true;
        a.Tick(10);
        Check(!a.Key(K.Enter, true, false) && a.Elapsed == 0, "loading");
        world.Loading = false;
        world.Paused = true;
        a.Tick(10);
        Check(a.Elapsed == 0 && !a.Key(K.Space, true, false), "paused drive");
        world.Paused = false;
        Check(!a.Key(K.Space, false, false) && !a.Key(K.W, true, false), "release and other keys");
        Check(a.Key(K.Enter, true, false) && !world.Walking && !world.ControlsEnabled, "first");
        world.Paused = true;
        a.Tick(20);
        Check(a.Elapsed == 6.4 && !a.Key(K.E, true, false), "paused reveal");
        world.Paused = false;
        Advance(hz * 9 / 10 - 1);
        Check(a.Key(K.Space, true, false) && !world.Walking, "one tick early");
        a.Tick(dt);
        Check(!a.Key(K.Space, true, true) && !world.Walking, "repeat or buffered key");
        Check(a.Key(K.Space, true, false) && world.Walking, "second at threshold");
        Check(!a.Key(K.E, true, false), "free input");
        a = new FreeRoamArrival(new Route(new Objectives()), world);
        a.Begin();
        Advance(hz * 64 / 10 - 1);
        Check(a.Phase == ArrivalPhase.Driving, "early park");
        a.Tick(dt);
        Check(a.Phase == ArrivalPhase.Parked, "timed park");
        Advance((int)Math.Ceiling(hz * 1.65) - 1);
        Check(!world.Walking, "early auto");
        a.Tick(dt);
        Check(world.Walking, "timed handover");
        Console.WriteLine($"PASS timing {hz} Hz");
    }

    sealed class World : IChapterWorld
    {
        public readonly RouteInput Input = new RouteInput { OnFloor = true };
        public readonly Route Route = new Route(new Objectives());
        public readonly FreeRoamArrival Arrival;
        public readonly Chapter Chapter;
        public readonly List<string> Events = new List<string>();
        public Action Pending;
        public byte[] Slot;
        public int Writes;
        public int Poses;
        public bool OpeningBlocksRetry => !Input.Walking;

        public World(CheckpointData save = null)
        {
            Chapter = new Chapter(this, point => {
                Slot = CheckpointStore.Encode(point);
                Writes++;
                return StoreResult.Ok;
            });
            Chapter.Setup(save, true);
            Route.Restoring = () => Chapter.Restoring;
            Route.Reached += (id, wave) => Chapter.Checkpoint(id, wave, false);
            Arrival = new FreeRoamArrival(Route, Input);
            Arrival.PoseChanged += _ => Poses++;
            Arrival.Parked += () => Events.Add("parked");
            Arrival.OnFoot += () => Events.Add("on_foot");
            Arrival.EnteredBuilding += () => Events.Add("entered");
        }

        public CheckpointData Capture(string id, int wave, ChapterStats stats)
        {
            Events.Add(id);
            return new CheckpointData { Id = id, Phase = "sandbox", Position = Input.PlayerPos, Stats = stats.Clone() };
        }

        public void Restore(CheckpointData point, bool cold)
        {
            Input.PlayerPos = point.Position;
            Input.Room = point.Id == "stairs" ? "лестница" : "";
            Arrival.Restore(point.Id);
            Events.Add(cold ? "continue" : "retry");
        }

        public void Defer(Action action) => Pending = action;
        public void NotifyCheckpoint(string caption, bool error) => Check(!error, caption);
        public void HideDownedLabel() { }
        public void ShowResult(bool finished) { }
    }

    // Feed the U-10 room sensor. Physical traversal is a separate test in tools/unity203.
    static void RouteChecks(bool via103)
    {
        var w = new World();
        var s = w.Input;
        var a = w.Arrival;
        a.Begin(via103 ? ArrivalStart.Drive : ArrivalStart.SkipDrive);
        if (via103) a.Tick(8.05);
        Check(string.Join(",", w.Events) == "parked,on_foot,yard", "event ordering");
        Check(CheckpointStore.Decode(w.Slot).Position == ArrivalFrame.Feet, "capture after spawn");
        int poses = w.Poses;
        var yard = new World(CheckpointStore.Decode(w.Slot));
        Check(!yard.Arrival.CanBegin, "restore blocks new game");
        yard.Chapter.ContinueGame();
        Check(!yard.Arrival.Entered && yard.Writes == 0 && yard.Poses == 0, "cold yard");
        s.Room = null;
        a.Tick(0.01);
        Check(!a.Entered, "empty sensor");
        s.Room = "вестибюль";
        s.Paused = true;
        a.Tick(10);
        s.Paused = false;
        s.Driving = true;
        a.Tick(1);
        s.Driving = false;
        s.Changing = true;
        a.Tick(1);
        Check(!a.Entered, "ignore paused, driving and changing");
        s.Changing = false;
        a.Tick(0.01);
        Check(a.Entered, "entry");
        if (via103)
        {
            s.Room = "103";
            s.PlayerPos = new Vec3(1.5f, 0.6f, 5.6f);
            a.Tick(0.01);
        }
        Check(w.Route.Passed103 == via103, "optional 103");
        s.Room = "лестница";
        s.PlayerPos = new Vec3(10, 0.6f, 5.68f);
        a.Tick(0.01);
        Check(w.Writes == (via103 ? 2 : 1), "direct path needs height");
        s.PlayerPos = new Vec3(10, 1.54f, 8.25f);
        a.Tick(0.01);
        var save = CheckpointStore.Decode(w.Slot);
        Check(save.Id == "stairs" && w.Writes == 2, "stairs once");
        s.Room = "203";
        s.PlayerPos = new Vec3(1.5f, 4.35f, 6.4f);
        a.Tick(1);
        Check(Route.CanStartRollcall(s) && w.Poses == poses, "no pose writes after exit");
        w.Chapter.Retry();
        a.Tick(1);
        w.Pending();
        a.Tick(1);
        Check(s.PlayerPos == save.Position && w.Writes == 2 && w.Poses == poses, "retry");
        Check(string.Join(",", w.Events) == "parked,on_foot,yard,entered,stairs,retry", "no duplicate events");
        var cold = new World(save);
        cold.Chapter.ContinueGame();
        cold.Arrival.Tick(1);
        Check(cold.Input.PlayerPos == save.Position && cold.Arrival.Entered && cold.Route.Passed103, "continue stairs");
        Check(cold.Writes == 0 && cold.Poses == 0 && cold.Events.Single() == "continue", "untouched save");
        Console.WriteLine("PASS U-10 entry, stairs, retry, continue " + (via103 ? "via 103" : "direct"));
    }
}
