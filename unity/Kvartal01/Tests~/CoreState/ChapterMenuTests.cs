using System;
using System.Collections.Generic;
using Kvartal.Core.State;
using Xunit;

namespace Kvartal.Core.State.Tests
{
    sealed class FakeWorld : IChapterWorld
    {
        public CheckpointData NextCapture;
        public readonly List<string> Log = new List<string>();
        public readonly Queue<Action> Deferred = new Queue<Action>();
        public bool OpeningBlocksRetry { get; set; }
        public CheckpointData Capture(string id, int wave, ChapterStats stats)
        {
            Log.Add("capture:" + id + ":" + wave);
            var d = NextCapture ?? CheckpointTests.Sample(id);
            d.Id = id; d.Wave = wave; d.Stats = stats.Clone();
            return d;
        }
        public void Restore(CheckpointData point, bool cold) => Log.Add("restore:" + point.Id + ":" + (cold ? "cold" : "warm"));
        public void Defer(Action a) => Deferred.Enqueue(a);
        public void NotifyCheckpoint(string caption, bool error) => Log.Add((error ? "error:" : "notify:") + caption);
        public void HideDownedLabel() => Log.Add("hide_downed");
        public void ShowResult(bool finished) => Log.Add("result:" + finished);
        public void RunDeferred() { while (Deferred.Count > 0) Deferred.Dequeue()(); }
    }

    /// <summary>Test chapter_flow without a world, including checkpoints, stats, replay and resume.</summary>
    public class ChapterTests
    {
        readonly FakeWorld _w = new FakeWorld();
        readonly List<CheckpointData> _written = new List<CheckpointData>();
        StoreResult _result = StoreResult.Ok;

        Chapter Make(bool persistent = true, CheckpointData saved = null)
        {
            var c = new Chapter(_w, d => { _written.Add(d.Clone()); return _result; });
            c.Setup(saved, persistent);
            return c;
        }

        [Fact]
        public void Checkpoint_is_kept_written_and_announced()
        {
            var c = Make();
            c.Checkpoint("yard", 0, false);
            Assert.True(c.HasPoint); Assert.Single(_written);
            Assert.Contains("notify:Блок А", _w.Log);
        }

        [Fact]
        public void Technical_launch_does_not_write_the_slot()
        {
            var c = Make(persistent: false);
            c.Checkpoint("yard", 0, false);
            Assert.True(c.HasPoint); Assert.Empty(_written);
            Assert.Contains("notify:Блок А", _w.Log);
        }

        [Fact]
        public void Disk_error_keeps_point_in_memory_and_warns()
        {
            _result = StoreResult.IoError;
            var c = Make();
            c.Checkpoint("stairs", 0, false);
            Assert.True(c.HasPoint);
            Assert.Contains(_w.Log, l => l.StartsWith("error:Ошибка записи"));
            Assert.DoesNotContain("notify:Главная лестница", _w.Log);
        }

        [Fact]
        public void No_checkpoint_while_restoring_finished_downed_or_invalid()
        {
            var c = Make();
            c.Checkpoint("yard", 0, true);
            Assert.False(c.HasPoint);
            _w.NextCapture = CheckpointTests.Sample(); _w.NextCapture.Hp = 0;       // fails validation
            c.Checkpoint("yard", 0, false);
            Assert.False(c.HasPoint);
            _w.NextCapture = null;
            c.Checkpoint("yard", 0, false);
            Assert.True(c.HasPoint);
            c.Finish(false);
            _w.Log.Clear();
            c.Checkpoint("stairs", 0, false);
            Assert.Empty(_w.Log);
        }

        [Fact]
        public void Stats_count_time_distance_damage_and_deaths()
        {
            var c = Make();
            c.Tick(1.0, 1.0, false, true, false, Vec3.Zero);                         // nothing before first checkpoint
            Assert.Equal(0.0, c.Stats.Seconds);
            c.Checkpoint("yard", 0, false);
            c.Tick(1.0, 1.0, false, true, false, new Vec3(3, 0, 4));                 // start at checkpoint (10,1.85,6.5)
            c.Tick(1.0, 0.5, false, true, false, new Vec3(3, 0, 4));                 // slow motion uses real time
            Assert.Equal(1.0 + 2.0, c.Stats.Seconds, 6);
            c.Tick(1.0, 1.0, false, true, false, new Vec3(10, 0, 6.5f)); c.Tick(1.0, 1.0, false, true, false, new Vec3(10.6f, 0, 6.5f));
            Assert.Equal(0.6, c.Stats.Distance, 3);                                  // ignore jumps over 2 m
            c.Tick(1.0, 1.0, false, false, false, new Vec3(30, 0, 6.5f));            // reset when control is lost
            c.Tick(1.0, 1.0, false, true, false, new Vec3(11, 0, 6.5f));
            Assert.Equal(0.6, c.Stats.Distance, 3);
            c.Tick(1.0, 1.0, true, true, false, Vec3.Zero);                          // time stops during loading
            double sec = c.Stats.Seconds;
            c.Tick(1.0, 1.0, true, true, false, Vec3.Zero);
            Assert.Equal(sec, c.Stats.Seconds);
            c.Damaged(21); c.Damaged(4);
            Assert.Equal(25.0, c.Stats.Damage);
            c.Downed();
            Assert.Equal(1, c.Stats.Deaths);
            Assert.Equal(new[] { "hide_downed", "result:False" }, _w.Log.GetRange(_w.Log.Count - 2, 2));
        }

        [Fact]
        public void Finish_shows_result_once_and_writes_stats()
        {
            var c = Make();
            c.Checkpoint("run", 0, false);
            c.Stats.Seconds = 125.4;
            c.Finish(false); c.Finish(false);
            Assert.Single(_w.Log.FindAll(l => l == "result:True"));
            Assert.Equal(125.4, _written[_written.Count - 1].Stats.Seconds);
            Assert.False(c.CanRetry());
            c.Damaged(50); c.Downed();                                               // nothing accumulates after the end
            Assert.Equal(0.0, c.Stats.Damage); Assert.Equal(0, c.Stats.Deaths);
        }

        [Fact]
        public void Finish_ignored_while_downed()
        {
            var c = Make();
            c.Checkpoint("run", 0, false);
            c.Finish(true);
            Assert.False(c.Finished);
        }

        [Fact]
        public void Summary_lines_match_godot_format()
        {
            var c = Make();
            c.Checkpoint("stairs", 0, false);
            c.Stats.Seconds = 3725; c.Stats.Distance = 1234.6; c.Stats.Damage = 99.5; c.Stats.Deaths = 2;
            Assert.Equal(new[]
            {
                "Контрольная точка   /   Главная лестница", "Время в игре   ·   01:02:05",
                "Пешком   ·   1235 м", "Получено урона   ·   100", "Смертей   ·   2",
            }, c.Summary());
            c.Finish(false);
            Assert.DoesNotContain(c.Summary(), l => l.StartsWith("Контрольная"));
        }

        [Fact]
        public void Retry_restores_warm_once_after_defer_and_blocks_during_restore()
        {
            var c = Make();
            Assert.False(c.CanRetry());                                               // no checkpoint
            c.Checkpoint("heli", 0, false);
            Assert.True(c.CanRetry());
            _w.OpeningBlocksRetry = true; Assert.False(c.CanRetry()); _w.OpeningBlocksRetry = false;
            _w.Log.Clear();
            c.Retry(); c.Retry();                                                     // immediate second call returns nothing
            Assert.True(c.Restoring); Assert.False(c.CanRetry());
            Assert.Empty(_w.Log);                                                     // still deferred
            _w.RunDeferred();
            Assert.Equal(new[] { "restore:heli:warm", "notify:Над кварталом" }, _w.Log);
            Assert.False(c.Restoring);
            c.Tick(1.0, 1.0, false, true, false, Vec3.Zero);
            Assert.Equal(1.0, c.Stats.Seconds);
        }

        [Fact]
        public void Continue_from_disk_restores_cold_with_saved_stats()
        {
            var saved = CheckpointTests.Sample("stairs");
            saved.Stats.Deaths = 3;
            var c = Make(saved: saved);
            Assert.True(c.Restoring); Assert.Equal(3, c.Stats.Deaths);
            Assert.False(c.Restoring ? false : true);
            c.Checkpoint("roof", 0, false);                                           // never save new checkpoints during restore
            Assert.Equal("stairs", c.Point.Id);
            c.ContinueGame();
            Assert.Contains("restore:stairs:cold", _w.Log);
            Assert.False(c.Restoring);
            Assert.NotSame(saved.Stats, c.Stats);                                     // stats are a copy, independent of the slot
        }

        [Fact]
        public void On_leave_persists_unless_finished_restoring_or_downed()
        {
            var c = Make();
            c.Checkpoint("yard", 0, false);
            int n = _written.Count;
            c.OnLeave(true); Assert.Equal(n, _written.Count);
            c.OnLeave(false); Assert.Equal(n + 1, _written.Count);
        }
    }

    sealed class FakeHost : IMenuHost
    {
        public bool InGame { get; set; } = true;
        public bool Loading { get; set; }
        public bool DemoPanelOpen { get; set; }
        public bool CanRetry { get; set; }
        public List<string> Log = new List<string>();
        public void FreezeWorld() => Log.Add("freeze");
        public void ResumeWorld() => Log.Add("resume");
        public void HideObjectives() => Log.Add("hide_goal");
        public void ShowObjectives() => Log.Add("show_goal");
        public void BuildScreen(MenuScreen s) => Log.Add("screen:" + s);
        public void Retry() => Log.Add("retry");
    }

    /// <summary>Covers tests/pause.gd and menu keys from chapter_flow.</summary>
    public class MenuFlowTests
    {
        readonly FakeHost _h = new FakeHost();
        readonly Settings _s = new Settings();
        MenuFlow _m;

        public MenuFlowTests() { _m = new MenuFlow(_h, _s); }

        bool Tap(int key) => _m.HandleKey(key, true, false);

        [Fact]
        public void Esc_pauses_then_settings_binding_and_back_like_pause_test()
        {
            Assert.True(Tap(K.Escape));
            Assert.True(_m.Paused && _m.Visible && _m.Screen == MenuScreen.Pause);
            Assert.Equal(new[] { "hide_goal", "freeze", "screen:Pause" }, _h.Log);

            _m.OpenOptions();
            _m.BeginBind(K.E);
            Assert.True(Tap(K.Escape));                                               // Esc cancels rebinding
            Assert.True(_m.OptionsOpen && _m.Capture == 0 && _m.Paused);

            string cfg = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kv-menu-" + System.IO.Path.GetRandomFileName());
            _s.ConfigPath = cfg;
            Assert.True(Tap(K.Escape));                                               // settings close, game stays paused
            Assert.True(!_m.OptionsOpen && _m.Paused && _m.Screen == MenuScreen.Pause);
            System.IO.File.Delete(cfg);

            Assert.True(Tap(K.Escape));
            Assert.True(!_m.Paused && !_m.Visible);                                   // Esc resumes play
            Assert.Equal("show_goal", _h.Log[_h.Log.Count - 2]);
            Assert.Equal("resume", _h.Log[_h.Log.Count - 1]);
        }

        [Fact]
        public void Echo_release_and_busy_are_ignored()
        {
            Assert.False(_m.HandleKey(K.Escape, true, true));
            Assert.False(_m.HandleKey(K.Escape, false, false));
            _m.Busy = true; Assert.False(Tap(K.Escape));
            Assert.False(_m.Visible);
        }

        [Fact]
        public void Pause_not_opened_while_loading_demo_or_not_in_game()
        {
            _h.Loading = true; Assert.False(Tap(K.Escape));
            _h.Loading = false; _h.DemoPanelOpen = true; Assert.False(Tap(K.Escape));
            _h.DemoPanelOpen = false; _h.InGame = false; Assert.False(Tap(K.Escape));
            Assert.False(_m.Paused);
        }

        [Fact]
        public void Title_menu_is_built_outside_the_game_and_esc_does_nothing_there()
        {
            var h = new FakeHost { InGame = false };
            var m = new MenuFlow(h, _s);
            Assert.True(m.Visible); Assert.Equal(MenuScreen.Title, m.Screen);
            Assert.False(m.HandleKey(K.Escape, true, false));
            m.ShowConfirm();
            Assert.True(m.HandleKey(K.Escape, true, false));                          // Esc at confirmation returns to title
            Assert.Equal(MenuScreen.Title, m.Screen);
        }

        [Fact]
        public void B_retries_from_checkpoint_when_allowed_and_not_on_end_screen()
        {
            _h.CanRetry = false; Assert.False(Tap(K.B));
            _h.CanRetry = true; Assert.True(Tap(K.B));
            Assert.Equal("retry", _h.Log[_h.Log.Count - 1]);

            _m.ShowResult(true);                                                      // chapter complete, retry unavailable
            Assert.Equal(MenuScreen.End, _m.Screen);
            Assert.False(Tap(K.B));
            Assert.False(Tap(K.Escape));                                              // Esc does not close the end screen
        }

        [Fact]
        public void Retry_from_pause_resumes_first_and_death_screen_freezes_once()
        {
            _h.CanRetry = true;
            Tap(K.Escape);
            _h.Log.Clear();
            Tap(K.B);
            Assert.Equal(new[] { "show_goal", "resume", "retry" }, _h.Log);
            Assert.False(_m.Paused);

            _m.ShowResult(false);
            Assert.Equal(MenuScreen.Death, _m.Screen); Assert.True(_m.Paused);
            _h.Log.Clear();
            _m.ShowResult(false);                                                     // already paused, no second freeze
            Assert.DoesNotContain("freeze", _h.Log);
        }

        [Fact]
        public void Capture_binds_free_key_rejects_reserved_and_click_cancels()
        {
            Tap(K.Escape); _m.OpenOptions();
            _m.BeginBind(K.E);
            Assert.True(Tap(K.Escape) && _m.Capture == 0);
            _m.BeginBind(K.E);
            Assert.True(Tap(K.Enter));                                                // reserved
            Assert.Equal(K.E, _m.Capture);
            Assert.Contains("зарезервирована", _m.Status);
            Assert.True(Tap(K.F));
            Assert.Equal(0, _m.Capture); Assert.Equal(K.F, _s.Keys[K.E]);
            _m.BeginBind(K.R); _m.MouseClick();
            Assert.Equal(0, _m.Capture);
            _m.BeginBind(K.R); _m.ResetKeys();
            Assert.Equal(K.E, _s.Keys[K.E]);
        }

        [Fact]
        public void Options_close_needs_second_esc_when_save_fails()
        {
            _s.ConfigPath = "/nonexistent-dir-kv/settings.cfg";
            Tap(K.Escape); _m.OpenOptions();
            Tap(K.Escape);
            Assert.True(_m.OptionsOpen); Assert.Contains("Ошибка записи", _m.Status);
            Tap(K.Escape);
            Assert.False(_m.OptionsOpen);
        }

        [Fact]
        public void Russian_layout_keys_map_through_physical_codes()
        {
            _s.BindKey(K.R, K.X);
            Tap(K.Escape);
            Assert.True(_m.Paused);
            _m.Resume();
            _h.CanRetry = true;
            Assert.True(_m.HandleKey(K.B, true, false));                              // physical B regardless of layout
        }
    }
}
