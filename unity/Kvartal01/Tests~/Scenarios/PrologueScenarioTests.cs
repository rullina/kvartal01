using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using Kvartal.Contracts;
using Kvartal.Core.Controls;
using Kvartal.Core.Player;
using Kvartal.Core.State;
using Kvartal.Story;
using Kvartal.Story.Arrival;
using Kvartal.Story.FreeRoam;
using Kvartal.Vehicles.Drive;
using Kvartal.World.Light;
using ContractVec3 = Kvartal.Contracts.Vec3;

namespace Kvartal.Scenarios.Tests
{
    /// <summary>
    /// Scenario #1. Prologue / Arrival and free roam (build-32, scripts/arrival/free_roam.gd, prologue.gd, lines.gd).
    /// Test Story + FreeRoam + Core/State + Core/Controls + Core/Player + Sound + World/Light end to end via Kvartal.Contracts.
    /// </summary>
    internal static class PrologueScenarioTests
    {
        internal static void RunAll()
        {
            FreeRoam_EndToEnd_WithControlsPauseAndObjectives();
            PrologueFlow_EndToEnd_And_VoiceSubtitlePolicy();
            ArrivalLines_VerbatimParity_AgainstBuild32GdScript();
            FreeRoam_SkyCycle_And_PlayerLocomotion_Contracts();
            FreeRoam_DriveNiva_And_LadderClimb_Integration();
        }

        private static void FreeRoam_EndToEnd_WithControlsPauseAndObjectives()
        {
            Services.Reset();
            var settings = new Settings();
            var objectives = new Objectives();
            var sfx = new RecordingNoVoiceSfx();
            Services.Install((ISettingsService)settings);
            Services.Install((IObjectivesService)objectives);
            Services.Install((ISfxService)sfx);

            var actions = new ActionState(settings);
            actions.BindToSettings();

            var cursor = new FakeCursor { Captured = true };
            var timeScale = new FakeTimeScale { Scale = 1f };
            var gate = new TimeScaleGate(timeScale);
            var ui = new FakeMenuUi { InGame = true };
            var host = new PauseHost(ui, gate, cursor, actions);
            var menu = new MenuFlow(host, settings);
            var router = new InputRouter(menu, actions);

            try
            {
                // 1. Base coordinates and timings from scripts/arrival/free_roam.gd (build-32)
                Program.Near(FreeRoamArrival.DriveSeconds, 6.4, 1e-9, "DRIVE_TIME == 6.4");
                Program.Near(FreeRoamArrival.RevealSeconds, 1.65, 1e-9, "REVEAL == 1.65");
                Program.Near(FreeRoamArrival.SkipDelay, 0.9, 1e-9, "skip delay == 0.9");
                Program.Near(ArrivalFrame.Park.X, 13.5, 1e-5, "PARK.x == 13.5");
                Program.Near(ArrivalFrame.Park.Y, 0.049, 1e-5, "PARK.y == 0.049");
                Program.Near(ArrivalFrame.Park.Z, 20.85, 1e-5, "PARK.z == 20.85");
                Program.Near(ArrivalFrame.Feet.X, 15.0, 1e-5, "Feet.x == PARK.x + 1.5");
                Program.Near(ArrivalFrame.Feet.Y, 0.169, 1e-5, "Feet.y == PARK.y + 0.12");
                Program.Near(ArrivalFrame.Feet.Z, 20.55, 1e-5, "Feet.z == PARK.z - 0.3");
                Program.Check(Services.Settings.Subtitles, "Subtitles enabled by default");

                // 2. Full Drive → Parked → Walking → EnteredBuilding cycle
                var route = new Route(objectives);
                var world = new RouteInput();
                var arrival = new FreeRoamArrival(route, world);

                int parkedCount = 0, onFootCount = 0, enteredCount = 0;
                arrival.Parked += () => parkedCount++;
                arrival.OnFoot += () => onFootCount++;
                arrival.EnteredBuilding += () => enteredCount++;

                arrival.Begin(ArrivalStart.Drive);
                Program.Check(arrival.Phase == ArrivalPhase.Driving, "Starts in Driving");
                Program.Check(arrival.ShowHint, "Hint visible during Driving");
                Program.Check(!world.ControlsEnabled && !world.Walking, "Player locked during Driving");

                // Check pause via InputRouter + PauseHost + TimeScaleGate during approach.
                router.Feed(K.W, true);
                Program.Check(Services.Settings.Held(K.W), "ISettingsService.Held sees W through ActionState");

                router.Feed(K.Escape, true);
                router.EndFrame();
                Program.Check(menu.Visible, "Esc opens pause menu");
                Program.Near(timeScale.Scale, 0.0, 1e-9, "Pause freezes TimeScaleGate to 0");
                Program.Check(gate.Frozen, "TimeScaleGate.Frozen == true");
                Program.Check(!cursor.Captured, "Pause releases cursor");
                Program.Check(!Services.Settings.Held(K.W), "Pause releases held W key");

                world.Paused = gate.Frozen;
                double elapsedBeforePause = arrival.Elapsed;
                arrival.Tick(1.0);
                Program.Near(arrival.Elapsed, elapsedBeforePause, 1e-9, "FreeRoamArrival does not advance while paused");

                // Resume with Esc.
                router.Feed(K.Escape, true);
                router.EndFrame();
                Program.Check(!menu.Visible, "Second Esc closes pause menu");
                Program.Near(timeScale.Scale, 1.0, 1e-9, "Resume restores TimeScaleGate to 1");
                Program.Check(!gate.Frozen, "TimeScaleGate.Frozen == false");
                Program.Check(cursor.Captured, "Resume recaptures cursor");
                world.Paused = false;

                // Skip the drive with Space via ActionState → Settings.Code.
                router.Feed(K.Space, true);
                Program.Check(Services.Settings.Held(K.Space), "Space held in ISettingsService");
                Program.Check(arrival.Key(settings.Code(K.Space), true, false), "Space skips Drive -> Parked");
                router.Feed(K.Space, false);
                router.EndFrame();
                Program.Check(arrival.Phase == ArrivalPhase.Parked && parkedCount == 1, "Transitioned to Parked once");
                Program.Check(!arrival.ShowHint, "Hint hidden after parking");

                // Before 0.9 s, consume repeat presses without entering Walking.
                arrival.Tick(0.5);
                Program.Check(arrival.Key(settings.Code(K.Space), true, false), "Early skip key consumed");
                Program.Check(arrival.Phase == ArrivalPhase.Parked, "Still Parked before 0.9s delay");

                // Enter Walking after 0.9 s.
                arrival.Tick(0.45);
                Program.Check(arrival.Key(settings.Code(K.Enter), true, false), "Enter advances Parked -> Walking after 0.9s");
                Program.Check(arrival.Phase == ArrivalPhase.Walking && onFootCount == 1, "Entered Walking once");
                Program.Check(world.Walking && world.ControlsEnabled, "Player walking and controls enabled");

                // Enter the building with a nonempty room while out of the driver's seat.
                world.Room = "corridor";
                arrival.Tick(0.016);
                Program.Check(arrival.Entered && enteredCount == 1, "EnteredBuilding fired on first room entry");
                arrival.Tick(0.016);
                Program.Check(enteredCount == 1, "EnteredBuilding does not double-fire");

                // Check objectives via IObjectivesService and PauseHost.ShouldShowObjectives.
                ((IObjectivesService)objectives).Set(new ObjectiveGoal("Go to Room 203", new ContractVec3(-1.4f, 5.59f, 9.79f)));
                Program.Check(PauseHost.ShouldShowObjectives(), "PauseHost.ShouldShowObjectives true when goal is set");
                ((IObjectivesService)objectives).Clear();
                Program.Check(!PauseHost.ShouldShowObjectives(), "PauseHost.ShouldShowObjectives false after Clear");
            }
            finally
            {
                actions.UnbindFromSettings();
                Services.Reset();
            }
        }

        private static void PrologueFlow_EndToEnd_And_VoiceSubtitlePolicy()
        {
            Services.Reset();
            GameEvents.Reset();
            var sfx = new RecordingNoVoiceSfx();
            Services.Install((ISfxService)sfx);

            var spokenEvents = new List<Spoken>();
            using var sub = GameEvents.Subscribe<Spoken>(e => spokenEvents.Add(e));

            try
            {
                var flow = new PrologueFlow();
                var speech = new SpeechService(new MissingVoiceOutput(sfx));

                var beats = new List<Beat>();
                var stageEvents = new List<string>();
                var voicesRequested = new List<string>();
                var yarikCues = new List<Cue>();
                bool roofRequested = false;

                flow.BeatEntered += b =>
                {
                    beats.Add(b);
                    Services.Sfx.SetRain(flow.Rain);
                    Services.Sfx.SetWind(flow.Wind);
                };
                flow.StageEvent += e => stageEvents.Add(e);
                flow.VoiceRequested += v =>
                {
                    voicesRequested.Add(v);
                    // Owner rule — Voice returns null without a recording. Never synthesize speech.
                    var handle = Services.Sfx.Voice(v);
                    Program.Check(handle == null, $"ISfxService.Voice({v}) must return null without real recording");
                };
                flow.CueStarted += cue =>
                {
                    if (cue.IsYarik)
                    {
                        yarikCues.Add(cue);
                        speech.Say(cue.Id, cue.Text, cue.End - cue.Start);
                    }
                };
                flow.RoofRequested += () => roofRequested = true;

                Program.Check(flow.SubtitlesEnabled, "PrologueFlow subtitles enabled by default");
                flow.Start();
                Program.Check(flow.State == Beat.Drive, "Prologue starts at Beat.Drive");

                // Step through all 12 beats with manual transitions where required (Park, Boot, Room, Hatch, Radio).
                const float dt = 0.05f;
                int guard = 0;
                while (flow.Running && guard++ < 4000)
                {
                    flow.Tick(dt);
                    if (flow.State == Beat.Park) flow.HandleKey(PrologueKey.E);
                    else if (flow.State == Beat.Boot && flow.T >= PrologueFlow.BootReady) flow.HandleKey(PrologueKey.E);
                    else if (flow.State == Beat.Room && flow.T >= PrologueFlow.RoomReady) flow.HandleKey(PrologueKey.E);
                    else if (flow.State == Beat.Hatch) flow.HandleKey(PrologueKey.E);
                    else if (flow.State == Beat.Radio) flow.HandleKey(PrologueKey.E);
                }

                Program.Check(flow.RoofResumed && roofRequested, "Prologue completed through Beat.Later to RoofResumed");
                Program.Check(beats.Count == 12, $"All 12 prologue beats visited (got {beats.Count})");
                Program.Check(beats[0] == Beat.Drive && beats[11] == Beat.Later, "Beat sequence starts at Drive and ends at Later");
                Program.Check(stageEvents.Contains("ask") && stageEvents.Contains("speaker") && stageEvents.Contains("turn") && stageEvents.Contains("rx"),
                    "All 4 stage events (ask, speaker, turn, rx) fired");
                Program.Check(flow.StationText == "RECEIVING", "Final station text is RECEIVING");
                Program.Near(flow.SchoolLights, 0.3, 1e-5, "School lights dimmed to 0.3 on Evac");
                Program.Check(voicesRequested.Count == 21, $"All 21 voice cues requested (got {voicesRequested.Count})");
                Program.Check(yarikCues.Count == 14, $"All 14 Yarik cues played in full run (got {yarikCues.Count})");
                Program.Check(spokenEvents.Count == yarikCues.Count, "Every Yarik cue published Spoken event via GameEvents");
                Program.Check(sfx.VoiceQueries.Count == 21 + yarikCues.Count, "All voice lookups went through ISfxService.Voice");

                // Check that published events preserve Yarik's uncensored lines.
                Program.Check(spokenEvents.Exists(s => s.Text.Contains("Fuck… The little one’s heavier.")), "Unsoftened Yarik lift cue preserved");
                Program.Check(spokenEvents.Exists(s => s.Text.Contains("Fuck. That’s my New Year’s show.")), "Unsoftened Yarik evac cue preserved");
                Program.Check(spokenEvents.Exists(s => s.Text.Contains("Hey! Quit fucking pushing! Let her up!")), "Unsoftened Yarik crowd cue preserved");
                Program.Check(spokenEvents.Exists(s => s.Text.Contains("Oh, shit… You don’t have wings.")), "Unsoftened Yarik climb cue preserved");
            }
            finally
            {
                GameEvents.Reset();
                Services.Reset();
            }
        }

        private static void ArrivalLines_VerbatimParity_AgainstBuild32GdScript()
        {
            string linesPath = FindRepoFile("tests/reference/scripts/arrival/lines.gd.txt");
            Program.Check(File.Exists(linesPath), "Found scripts/arrival/lines.gd in repo");

            string src = File.ReadAllText(linesPath);
            var parsed = ParseGdLines(src);
            Program.Check(parsed.Count == 7, $"Parsed 7 beat blocks from scripts/arrival/lines.gd (got {parsed.Count})");

            var map = new Dictionary<string, Beat>
            {
                ["DRIVE"] = Beat.Drive,
                ["LIFT"] = Beat.Lift,
                ["ROOM"] = Beat.Room,
                ["REPLY"] = Beat.Reply,
                ["EVAC"] = Beat.Evac,
                ["CLIMB"] = Beat.Climb,
                ["LIVE"] = Beat.Live,
            };

            int totalCues = 0;
            foreach (var kv in map)
            {
                var gdCues = parsed[kv.Key];
                var csCues = ArrivalLines.For(kv.Value);
                Program.Check(csCues.Count == gdCues.Count, $"Beat {kv.Key} cue count matches ({csCues.Count} == {gdCues.Count})");
                for (int i = 0; i < gdCues.Count; i++)
                {
                    var gd = gdCues[i];
                    var cs = csCues[i];
                    Program.Check(cs.Id == gd.Id, $"{kv.Key}[{i}] Id matches ({cs.Id} == {gd.Id})");
                    Program.Check(cs.SourceSpeaker == gd.Speaker, $"{kv.Key}[{i}] Speaker matches ({cs.SourceSpeaker} == {gd.Speaker})");
                    Program.Check(cs.SourceText == gd.Text, $"{kv.Key}[{i}] Text matches verbatim");
                    Program.Near(cs.Start, gd.Start, 1e-4, $"{kv.Key}[{i}] Start matches");
                    Program.Near(cs.End, gd.End, 1e-4, $"{kv.Key}[{i}] End matches");
                    Program.Check(cs.VoiceKey == "roll_" + gd.Id, $"{kv.Key}[{i}] VoiceKey == roll_<id>");
                    totalCues++;
                }
            }
            Program.Check(totalCues == 21, $"Verified all 21 arrival cues verbatim against build-32 lines.gd (got {totalCues})");
        }

        private static void FreeRoam_SkyCycle_And_PlayerLocomotion_Contracts()
        {
            Services.Reset();
            var settings = new Settings();
            Services.Install((ISettingsService)settings);
            var actions = new ActionState(settings);
            actions.BindToSettings();

            try
            {
                // 1. SkyCycleModel: free_roam.gd:35-36 -> sky.freeze = true; sky.set_time(0.11)
                var sky = new SkyCycleModel { Freeze = true };
                sky.SetTime(0.11);
                Program.Near(sky.K, 0.11, 1e-9, "SkyCycleModel.SetTime(0.11)");
                sky.Tick(5.0);
                Program.Near(sky.K, 0.11, 1e-9, "SkyCycleModel stays frozen when Freeze=true");
                Program.Check(sky.Frame != null, "SkyCycleModel produced SkyFrame");
                Program.Check(float.IsFinite(sky.Frame.LightDir.X) && float.IsFinite(sky.Frame.LightDir.Y) && float.IsFinite(sky.Frame.LightDir.Z),
                    "SkyFrame.LightDir (Kvartal.Contracts.Vec3) is finite");
                Program.Check(sky.Frame.SkyDay > 0.0, "Morning time 0.11 has positive SkyDay");

                // 2. PlayerLocomotion crowd collision mask (free_roam.gd:153, collision_mask |= 1 << 20)
                Program.Check(PlayerLocomotion.CollisionLayer == CollisionLayers.Player, "Player layer == CollisionLayers.Player");
                Program.Check(PlayerLocomotion.MoveWithCrowdMask == LayerMasks.PlayerMoveWithCrowd, "MoveWithCrowdMask matches contract");
                Program.Check((PlayerLocomotion.MoveWithCrowdMask & CollisionLayers.Bit(CollisionLayers.MovementCapsule)) != 0,
                    "Free-roam player mask includes Crowd layer");

                // 3. Connect ActionState.MoveInputContract() → PlayerLocomotion.Tick().
                actions.OnKey(K.W, true);
                ContractVec3 move = actions.MoveInputContract();
                Program.Near(move.X, 0.0, 1e-6, "W move X == 0");
                Program.Near(move.Z, -1.0, 1e-6, "W move Z == -1 (forward in Godot axes)");

                var loco = new PlayerLocomotion();
                var env = new FlatYardEnvironment();
                var input = new PlayerInput(new Vector2(move.X, move.Z), yaw: 0.0, controlsEnabled: true);
                loco.Tick(input, 0.1, 0.1, env);
                Program.Check(loco.VelocityContract.Z < -0.5f, "Forward input accelerates player along -Z");
                Program.Check(loco.EyeHeight(Services.Settings) > 1.5, "Standing eye height > 1.5 m via ISettingsService");
            }
            finally
            {
                actions.UnbindFromSettings();
                Services.Reset();
            }
        }


        private static void FreeRoam_DriveNiva_And_LadderClimb_Integration()
        {
            // Address Step 20 review by connecting FreeRoamArrival(DriveNiva) to DriveSpec and using LadderClimb at the hatch (Beat.Climb).
            var world = new RouteInput();
            var arrival = new FreeRoamArrival(new Route(new Objectives()), world);
            string seq = "";
            arrival.Parked += () => seq += "P";
            arrival.OnFoot += () => seq += "W";
            arrival.SeatRequested += () => seq += "S";
            arrival.Begin(ArrivalStart.DriveNiva);
            Program.Check(seq == "PWS", "DriveNiva fires Parked -> OnFoot -> SeatRequested in order");
            Program.Near(arrival.Frame.Lid, -1.755, 1e-4, "Niva boot lid fully open on handover");
            Program.Near(arrival.Frame.BootLight, 1.45, 1e-4, "Niva boot light active on handover");

            var spec = new DriveSpec();
            Program.Near(spec.Kg, 1210.0, 1e-5, "Niva DriveSpec.Kg == 1210");
            Program.Near(spec.Wheelbase, 2.20, 1e-5, "Niva DriveSpec.Wheelbase == 2.20");
            Program.Check(spec.Gears.Length == 5, "Niva DriveSpec has 5 forward gears");

            // Climb the ladder to the roof hatch (PlayerLocomotion + ILadderEnvironment).
            var ladder = new HatchLadderEnvironment(new Vector3(0f, 3.6f, 0f), new Vector3(0f, 6.8f, 0f));
            var loco = new PlayerLocomotion { Ladders = ladder };
            var env = new FlatYardEnvironment();
            var climbInput = new PlayerInput(new Vector2(0f, -1f), yaw: 0.0, controlsEnabled: true);
            bool rungHeard = false;
            for (int i = 0; i < 20; i++)
            {
                loco.Tick(climbInput, 0.05, 0.05, env);
                if (loco.RungDue) rungHeard = true;
            }
            Program.Check(loco.Climbing, "PlayerLocomotion engages LadderClimb on hatch ladder");
            Program.Check(ladder.Position.Y > 4.5f, "Player climbs upward along ladder toward roof hatch");
            Program.Check(rungHeard, "LadderClimb emits RungDue sound trigger during climb");
        }

        private static string FindRepoFile(string relativePath)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, relativePath);
                if (File.Exists(candidate)) return candidate;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return relativePath;
        }

        private struct GdCue
        {
            public float Start, End;
            public string Id, Speaker, Text;
        }

        private static Dictionary<string, List<GdCue>> ParseGdLines(string src)
        {
            var result = new Dictionary<string, List<GdCue>>();
            var blockRx = new Regex(@"""([A-Z]+)""\s*:\s*\[(.*?\])\]\s*(?:,|\})", RegexOptions.Singleline);
            var rowRx = new Regex(@"\[\s*([0-9.]+)\s*,\s*([0-9.]+)\s*,\s*""([^""]+)""\s*,\s*""([^""]+)""\s*,\s*""((?:\\""|[^""])*)""\s*,\s*""((?:\\""|[^""])*)""\s*\]");
            foreach (Match bm in blockRx.Matches(src))
            {
                var list = new List<GdCue>();
                foreach (Match rm in rowRx.Matches(bm.Groups[2].Value))
                {
                    list.Add(new GdCue
                    {
                        Start = float.Parse(rm.Groups[1].Value, CultureInfo.InvariantCulture),
                        End = float.Parse(rm.Groups[2].Value, CultureInfo.InvariantCulture),
                        Id = rm.Groups[3].Value,
                        Speaker = rm.Groups[4].Value,
                        Text = rm.Groups[5].Value.Replace("\\\"", "\"")
                    });
                }
                result[bm.Groups[1].Value] = list;
            }
            return result;
        }

        private sealed class FakeTimeScale : ITimeScale
        {
            public float Scale { get; set; }
        }

        private sealed class FakeCursor : ICursor
        {
            public bool Captured { get; set; }
        }

        private sealed class FakeMenuUi : IMenuUi
        {
            public bool InGame { get; set; }
            public bool Loading { get; set; }
            public bool DemoPanelOpen { get; set; }
            public bool CanRetry { get; set; }
            public void BuildScreen(MenuScreen screen) { }
            public void HideObjectives() { }
            public void ShowObjectives() { }
            public void Retry() { }
        }

        private sealed class RecordingNoVoiceSfx : ISfxService
        {
            public readonly List<string> VoiceQueries = new List<string>();
            public float LastRain = -1f, LastWind = -1f;
            public bool HasClip(string clip) => false;
            public int VoiceCount => 0;
            public ISoundHandle Play(string clip, float volumeDb = 0f, bool loop = false) => null;
            public ISoundHandle PlayAt(string clip, ContractVec3 position, float volumeDb = 0f) => null;
            public ISoundHandle PlayUi(string clip, float volumeDb = 0f) => null;
            public ISoundHandle Voice(string clip) { VoiceQueries.Add(clip); return null; }
            public ISoundHandle Attach(string clip, IPositionSource source, float volumeDb = 0f, ContractVec3 offset = default) => null;
            public void HitConfirm(string kind = "hit") { }
            public void Hurt(float amount = 10f) { }
            public void Shot(ContractVec3 position, string kind = "rifle", float volumeDb = 0f) { }
            public void Explosion(ContractVec3 position, float power = 1f) { }
            public void Concussion(float strength) { }
            public void Impact(ContractVec3 position, string surface = SurfaceKinds.Stone, float volumeDb = 0f) { }
            public void Whiz(ContractVec3 position) { }
            public void EchoTail(ContractVec3 source, float volumeDb, float pitch, string tailName = "far") { }
            public ISoundHandle ScreamAt(ContractVec3 position, float volumeDb = 0f) => null;
            public void CrowdPanic(ContractVec3 center, float radius = 12f, float seconds = 20f) { }
            public object Vehicle(IPositionSource body, string kind = "car") => null;
            public object Heli(IPositionSource body, string kind = "police") => null;
            public void SetRain(float k) => LastRain = k;
            public void SetWind(float k) => LastWind = k;
            public void ResetScene() { }
            public void Calm() { }
        }

        private sealed class MissingVoiceOutput : IVoiceOutput
        {
            private readonly ISfxService _sfx;
            public MissingVoiceOutput(ISfxService sfx) => _sfx = sfx;
            public float? Play(string clipName) { _sfx.Voice(clipName); return null; }
            public void Stop() { }
        }


        private sealed class HatchLadderEnvironment : ILadderEnvironment
        {
            private readonly LadderZone _zone;
            public Vector3 Position { get; set; }
            public HatchLadderEnvironment(Vector3 bottom, Vector3 top)
            {
                Position = bottom;
                _zone = new LadderZone(bottom, top, top + new Vector3(0f, 0.2f, -0.6f), new Vector3(0f, 0f, -1f));
            }
            public LadderZone? OverlappingLadder() => _zone;
        }

        private sealed class FlatYardEnvironment : IPlayerEnvironment
        {
            public bool IsGrounded => true;
            public bool IsHeadBlocked(PlayerCapsule capsule, float upwardDistance) => false;
            public PlayerMotion Move(Vector3 velocity, PlayerCapsule capsule, double gameDelta) => new PlayerMotion(velocity, true);
        }
    }
}
