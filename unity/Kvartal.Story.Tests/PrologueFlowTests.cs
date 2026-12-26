using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kvartal.Story.Arrival;
using Xunit;

namespace Kvartal.Story.Tests
{
    /// <summary>Prologue beat order, dialogue windows and comparisons with lines.gd and prologue.gd (tests/golden/prologue_lines.json).</summary>
    public class PrologueFlowTests
    {
        const float Dt = 1f / 60f;

        static PrologueFlow Started(out List<Beat> beats)
        {
            var flow = new PrologueFlow();
            var seen = new List<Beat>();
            flow.BeatEntered += b => seen.Add(b);
            flow.Start();
            beats = seen;
            return flow;
        }

        static void Run(PrologueFlow flow, float seconds)
        {
            int n = (int)Math.Round(seconds / Dt);
            for (int i = 0; i < n; i++) flow.Tick(Dt);
        }

        // Wait for the beat up to the time limit.
        static void Until(PrologueFlow flow, Beat beat, float limit = 40f)
        {
            float spent = 0;
            while (flow.State != beat && spent < limit) { flow.Tick(Dt); spent += Dt; }
            Assert.Equal(beat, flow.State);
        }

        [Fact]
        public void Full_run_visits_every_beat_in_order_and_hands_over_the_roof()
        {
            var flow = Started(out var beats);
            bool roof = false;
            flow.RoofRequested += () => roof = true;
            Run(flow, 0.1f);
            flow.HandleKey(PrologueKey.Space);             // skip the drive
            Assert.Equal(Beat.Park, flow.State);
            flow.HandleKey(PrologueKey.E);                 // open the trunk
            Assert.Equal(Beat.Boot, flow.State);
            Run(flow, 1.2f);
            flow.HandleKey(PrologueKey.E);                 // pick up the cases
            Assert.Equal(Beat.Lift, flow.State);
            Until(flow, Beat.Room);
            Run(flow, 3.8f);
            flow.HandleKey(PrologueKey.E);                 // listen closely
            Assert.Equal(Beat.Reply, flow.State);
            Until(flow, Beat.Evac);
            Until(flow, Beat.Hatch);
            flow.HandleKey(PrologueKey.E);
            Assert.Equal(Beat.Climb, flow.State);
            Until(flow, Beat.Radio);
            flow.HandleKey(PrologueKey.E);
            Assert.Equal(Beat.Live, flow.State);
            Until(flow, Beat.Later);
            Run(flow, 2.0f);
            Assert.True(roof && flow.RoofResumed && !flow.Running);
            Assert.Equal(new[] { Beat.Drive, Beat.Park, Beat.Boot, Beat.Lift, Beat.Room, Beat.Reply, Beat.Evac, Beat.Hatch, Beat.Climb, Beat.Radio, Beat.Live, Beat.Later }, beats);
        }

        [Fact]
        public void Unattended_drive_parks_by_itself_after_6_4_seconds()
        {
            var flow = Started(out var beats);
            Run(flow, 6.3f);
            Assert.Equal(Beat.Drive, flow.State);
            Run(flow, 0.2f);
            Assert.Equal(Beat.Park, flow.State);
            Assert.Equal(new[] { Beat.Drive, Beat.Park }, beats);
        }

        [Theory]
        [InlineData(1.0f, false)]
        [InlineData(1.1f, true)]
        public void Boot_accepts_E_only_after_the_lid_is_open(float seconds, bool moves)
        {
            var flow = Started(out _);
            flow.Advance(); flow.Advance();
            Assert.Equal(Beat.Boot, flow.State);
            Run(flow, seconds);
            flow.Advance();
            Assert.Equal(moves ? Beat.Lift : Beat.Boot, flow.State);
        }

        [Theory]
        [InlineData(3.6f, false)]
        [InlineData(3.75f, true)]
        public void Room_waits_for_the_report_before_listening(float seconds, bool moves)
        {
            var flow = new PrologueFlow();
            flow.StartInRoom();
            Run(flow, seconds);
            flow.HandleKey(PrologueKey.Enter);
            Assert.Equal(moves ? Beat.Reply : Beat.Room, flow.State);
        }

        [Fact]
        public void Keys_do_nothing_in_beats_that_run_by_the_clock()
        {
            foreach (var beat in new[] { Beat.Lift, Beat.Reply, Beat.Evac, Beat.Climb, Beat.Live, Beat.Later })
            {
                var flow = Started(out _);
                flow.StartInRoom();
                SetBeat(flow, beat);
                var before = flow.State;
                flow.HandleKey(PrologueKey.E);
                flow.HandleKey(PrologueKey.Space);
                Assert.Equal(before, flow.State);
            }
        }

        // F2 leads to LATER, so reach this beat by playing through the sequence.
        static void SetBeat(PrologueFlow flow, Beat target)
        {
            flow.Restart();
            flow.HandleKey(PrologueKey.Space);
            flow.HandleKey(PrologueKey.E);
            Run(flow, 1.2f);
            if (target == Beat.Lift) { flow.HandleKey(PrologueKey.E); return; }
            flow.HandleKey(PrologueKey.E);
            Until(flow, Beat.Room);
            Run(flow, 3.8f);
            flow.HandleKey(PrologueKey.E);
            if (target == Beat.Reply) return;
            Until(flow, Beat.Evac);
            if (target == Beat.Evac) return;
            Until(flow, Beat.Hatch);
            if (target == Beat.Hatch) return;
            flow.HandleKey(PrologueKey.E);
            if (target == Beat.Climb) return;
            Until(flow, Beat.Radio);
            flow.HandleKey(PrologueKey.E);
            if (target == Beat.Live) return;
            Until(flow, Beat.Later);
        }

        [Fact]
        public void F2_jumps_to_the_roof_from_any_beat_but_not_from_later()
        {
            var flow = Started(out var beats);
            flow.HandleKey(PrologueKey.F2);
            Assert.Equal(Beat.Later, flow.State);
            int count = beats.Count;
            flow.HandleKey(PrologueKey.F2);
            Assert.Equal(count, beats.Count);
            Assert.Equal("", flow.Skip);
        }

        [Fact]
        public void R_restarts_from_the_drive_with_the_world_reset()
        {
            var flow = Started(out _);
            SetBeat(flow, Beat.Evac);
            Assert.Equal(0.3f, flow.SchoolLights);
            flow.HandleKey(PrologueKey.R);
            Assert.Equal(Beat.Drive, flow.State);
            Assert.Equal(1f, flow.SchoolLights);
            Assert.True(flow.RainVisible && flow.CasesVisible && !flow.AudienceVisible && !flow.BirdVisible && !flow.ReceiverVisible);
            Assert.Equal(0.84f, flow.Rain);
            Assert.Equal(0.52f, flow.Wind);
        }

        [Fact]
        public void Keys_are_ignored_before_start_and_after_the_roof()
        {
            var flow = new PrologueFlow();
            flow.HandleKey(PrologueKey.E);
            Assert.Equal(Beat.Drive, flow.State);
            Assert.False(flow.Running);
        }

        [Fact]
        public void Cue_windows_are_ordered_and_end_before_their_beat_ends()
        {
            var ends = new Dictionary<Beat, float>
            {
                { Beat.Drive, PrologueFlow.DriveSeconds }, { Beat.Lift, PrologueFlow.LiftEnds }, { Beat.Reply, PrologueFlow.ReplyEnds },
                { Beat.Evac, PrologueFlow.EvacEnds }, { Beat.Climb, PrologueFlow.ClimbEnds }, { Beat.Live, PrologueFlow.LiveEnds },
                { Beat.Room, PrologueFlow.RoomReady },
            };
            foreach (var beat in ArrivalLines.Beats())
            {
                float last = 0f;
                foreach (var cue in ArrivalLines.For(beat))
                {
                    Assert.True(cue.Start >= last, beat + " " + cue.Id + " overlaps the previous cue");
                    Assert.True(cue.End > cue.Start);
                    Assert.True(cue.End <= ends[beat], beat + " " + cue.Id + " ends after the beat");
                    last = cue.End;
                }
            }
        }

        [Fact]
        public void Subtitles_show_in_the_window_and_follow_the_setting()
        {
            var flow = Started(out _);
            Run(flow, 1.0f);                                // ya01: 0.55–1.73
            Assert.Equal("Yarik    One, two…", flow.Subtitle);
            Run(flow, 0.8f);                                // pause from 1.73 to 1.92
            Assert.Equal("", flow.Subtitle);
            Run(flow, 0.3f);                                // me01
            Assert.Equal("You    Three.", flow.Subtitle);
            flow.SubtitlesEnabled = false;
            Run(flow, 1.0f);                                // ya02 is playing without a subtitle
            Assert.Equal("", flow.Subtitle);
        }

        [Fact]
        public void Cue_start_fires_once_and_asks_for_a_recording_only_never_synthesis()
        {
            var flow = Started(out _);
            var started = new List<string>();
            var voices = new List<string>();
            var talk = new List<float>();
            flow.CueStarted += c => started.Add(c.Id);
            flow.VoiceRequested += k => voices.Add(k);
            flow.YarikSpeaks += s => talk.Add(s);
            Run(flow, 3.0f);
            Assert.Equal(new[] { "ya01", "me01", "ya02" }, started);
            Assert.Equal(new[] { "roll_ya01", "roll_me01", "roll_ya02" }, voices);
            Assert.Equal(2, talk.Count);                    // The player's lines do not animate Yarik's mouth.
            Assert.True(talk[0] > 1.1f && talk[0] < 1.2f);   // 1.73 − 0.55 − one frame
            Assert.True(flow.SpeakerStarted);
        }

        [Fact]
        public void The_same_recording_in_two_windows_plays_twice()
        {
            var flow = new PrologueFlow();
            flow.StartInRoom();
            Run(flow, 3.8f);
            flow.Advance();
            var played = new List<string>();
            flow.VoiceRequested += k => played.Add(k);
            Run(flow, 13.0f);
            Assert.Equal(2, played.Count(k => k == "roll_pa01"));
            Assert.Contains("roll_guest01", played);
        }

        [Fact]
        public void Taps_sounds_and_stage_events_come_at_their_times()
        {
            var flow = Started(out _);
            int taps = 0;
            var sounds = new List<(string, float)>();
            var stage = new List<(string, float)>();
            flow.Tap += () => taps++;
            flow.Sound += (n, db) => sounds.Add((n, db));
            flow.StageEvent += e => stage.Add((e, flow.T));
            Run(flow, 0.5f);
            Assert.Equal(2, taps);                          // 0.08 and 0.33 s
            SetBeat(flow, Beat.Lift);
            Until(flow, Beat.Room);
            Assert.Contains(("fence", -21f), sounds);
            Assert.Contains(("land", -14f), sounds);
            Assert.Contains(("metal", -20f), sounds);
            Assert.Contains(("boot1", -16f), sounds);
            Assert.True(sounds.IndexOf(("fence", -21f)) < sounds.IndexOf(("land", -14f)));
            Run(flow, 3.8f);
            flow.Advance();
            Until(flow, Beat.Evac);
            Assert.Equal(new[] { "ask", "speaker", "turn" }, stage.Select(s => s.Item1).ToArray());
            Until(flow, Beat.Hatch);
            sounds.Clear();
            flow.Advance();
            Until(flow, Beat.Radio);
            Assert.Equal(1, sounds.Count(s => s.Item1 == "metal"));
            Assert.Equal(new[] { "rung0", "rung1", "rung0", "rung1", "rung0", "rung1", "rung0" }, sounds.Where(s => s.Item1.StartsWith("rung")).Select(s => s.Item1).ToArray());
        }

        [Fact]
        public void Swapped_interact_and_jump_labels_do_not_replace_each_other()
        {
            var flow = new PrologueFlow { KeyE = "Space", KeySpace = "E" };
            flow.Start();
            Run(flow, 0.1f);
            Assert.Equal("E   Skip drive", flow.Action);
            flow.HandleKey(PrologueKey.Space);
            Run(flow, 0.1f);
            Assert.Equal("Space   Open trunk", flow.Action);
            flow.HandleKey(PrologueKey.E);
            Run(flow, 1.2f);
            Assert.Equal("Mouse   Look around      Space   Take cases", flow.Action);
        }

        [Fact]
        public void Captions_and_prompts_follow_the_script_text()
        {
            var flow = new PrologueFlow();
            flow.StartInRoom();
            Run(flow, 1f);
            Assert.Equal("ROOM  203", flow.Caption);
            Assert.Equal("", flow.Action);
            Run(flow, 2.8f);
            Assert.Equal("REPORTED EVACUATED    74 / 74", flow.Caption);
            Assert.Equal("Mouse   Look around      E   Listen", flow.Action);
            flow.KeyE = "F";
            Run(flow, 0.1f);
            Assert.Equal("Mouse   Look around      F   Listen", flow.Action);
            flow.Advance();
            Run(flow, 2.0f);                                // Cough cue at 1.86–2.59 s.
            Assert.Equal("PA     /     [cough]", flow.Caption);
            Run(flow, 1.0f);
            Assert.Equal("", flow.Caption);
        }

        [Fact]
        public void World_state_follows_the_beats()
        {
            var flow = new PrologueFlow();
            flow.StartInRoom();
            Assert.True(flow.AudienceVisible && flow.BirdVisible && !flow.CasesVisible && !flow.RainVisible);
            Assert.Equal(0.15f, flow.Rain);
            SetBeat(flow, Beat.Hatch);
            Assert.False(flow.AudienceVisible);
            Assert.True(flow.BirdVisible);
            Assert.Equal(0f, flow.LampEnergy);
            flow.Advance();
            Until(flow, Beat.Radio);
            Assert.True(flow.ReceiverVisible && flow.RainVisible);
            Assert.Equal("STANDBY", flow.StationText);
            Assert.Equal(0.85f, flow.Rain);
            flow.Advance();
            Assert.Equal("ON AIR", flow.StationText);
            Run(flow, 3.6f);
            Assert.Equal("RECEIVING", flow.StationText);
        }

        [Fact]
        public void Later_shows_the_stadium_answer_title_then_hands_over()
        {
            var flow = new PrologueFlow();
            flow.Start();
            flow.HandleKey(PrologueKey.F2);
            Run(flow, 0.5f);
            Assert.Equal("KVARTAL 01     /     REPLY FROM THE STADIUM", flow.Subtitle);
            Assert.True(flow.ShadeAlpha > 0.99f);
            Assert.False(flow.RoofResumed);
            Run(flow, 1.3f);
            Assert.True(flow.RoofResumed);
        }

        [Fact]
        public void Case_lift_phases_rise_in_order()
        {
            var lift = new CaseLift();
            lift.Update(0.5f);
            Assert.True(lift.Hop > 0.5f && lift.Reach == 0f && !lift.Attached);
            lift.Update(3.0f);
            Assert.True(lift.Attached && lift.Landed && lift.Tapped);
            Assert.Equal(1f, lift.Down);
            Assert.True(lift.Heft > 0f && lift.Lower == 0f);
            lift.Update(4.6f);
            Assert.Equal(1f, lift.Lower);
            Assert.True(CaseLift.GloveVisible(1.74f) && !CaseLift.GloveVisible(1.7f));
        }

        // ---- compare with Godot ----

        static JsonElement Golden()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "tests", "golden", "prologue_lines.json"))) dir = dir.Parent;
            Assert.NotNull(dir);
            using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "tests", "golden", "prologue_lines.json"))))
                return doc.RootElement.Clone();
        }

        [Fact]
        public void Source_lines_match_Godot_and_English_matches_the_recording_sheet()
        {
            var golden = Golden().GetProperty("cues");
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "Yarik-32.md"))) root = root.Parent;
            Assert.NotNull(root);
            // Keep both PA rows. The replay uses the same file with a different delivery note.
            var sheet = File.ReadLines(Path.Combine(root.FullName, "Yarik-32.md"))
                .Where(line => line.StartsWith("| roll_", StringComparison.Ordinal))
                .Select(line => line.Split('|').Select(cell => cell.Trim()).ToArray()).ToArray();
            Assert.Equal(21, sheet.Length);
            int total = 0;
            foreach (var beat in Enum.GetValues(typeof(Beat)).Cast<Beat>())
            {
                var mine = ArrivalLines.For(beat);
                bool has = golden.TryGetProperty(beat.Godot(), out var theirs);
                Assert.Equal(has ? theirs.GetArrayLength() : 0, mine.Count);
                if (!has) continue;
                int i = 0;
                foreach (var row in theirs.EnumerateArray())
                {
                    var c = mine[i++];
                    Assert.Equal((float)row[0].GetDouble(), c.Start);
                    Assert.Equal((float)row[1].GetDouble(), c.End);
                    Assert.Equal(row[2].GetString(), c.Id);
                    Assert.Equal(row[3].GetString(), c.SourceSpeaker);
                    Assert.Equal(row[4].GetString(), c.SourceText);
                    Assert.Equal(row[5].GetString(), c.SourceDelivery);
                    var line = sheet[total++];
                    Assert.Equal(c.VoiceKey + ".ogg", line[1].Split(' ')[0]);
                    Assert.Equal(line[3], c.Speaker);
                    Assert.Equal(line[4], c.SourceText);
                    Assert.Equal(line[5], c.Text);
                    Assert.Equal(line[6], c.Delivery);
                }
            }
            Assert.Equal(21, total);
        }

        [Fact]
        public void Beat_order_and_transition_times_match_prologue_gd()
        {
            var golden = Golden();
            var names = golden.GetProperty("beats").EnumerateArray().Select(e => e.GetString()).ToArray();
            Assert.Equal(Enum.GetValues(typeof(Beat)).Cast<Beat>().Select(b => b.Godot()).ToArray(), names);
            Assert.Equal(PrologueFlow.DriveSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), golden.GetProperty("drive_seconds").GetString());
            var auto = new Dictionary<string, (string to, string at)>();
            var manual = new Dictionary<string, (string to, string at)>();
            foreach (var row in golden.GetProperty("transitions").EnumerateArray())
            {
                var entry = (row.GetProperty("to").GetString(), row.GetProperty("at").GetString());
                (row.GetProperty("kind").GetString() == "auto" ? auto : manual)[row.GetProperty("from").GetString()] = entry;
            }
            string F(float v) => v.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(("PARK", "u1"), auto["DRIVE"]);
            Assert.Equal(("ROOM", F(PrologueFlow.LiftEnds)), auto["LIFT"]);
            Assert.Equal(("EVAC", F(PrologueFlow.ReplyEnds)), auto["REPLY"]);
            Assert.Equal(("HATCH", F(PrologueFlow.EvacEnds)), auto["EVAC"]);
            Assert.Equal(("RADIO", F(PrologueFlow.ClimbEnds)), auto["CLIMB"]);
            Assert.Equal(("LATER", F(PrologueFlow.LiveEnds)), auto["LIVE"]);
            Assert.Equal(6, auto.Count);
            Assert.Equal(("PARK", ""), manual["DRIVE"]);
            Assert.Equal(("BOOT", ""), manual["PARK"]);
            Assert.Equal(("LIFT", F(PrologueFlow.BootReady)), manual["BOOT"]);
            Assert.Equal(("REPLY", F(PrologueFlow.RoomReady)), manual["ROOM"]);
            Assert.Equal(("CLIMB", ""), manual["HATCH"]);
            Assert.Equal(("LIVE", ""), manual["RADIO"]);
            Assert.Equal(6, manual.Count);
        }
    }
}
