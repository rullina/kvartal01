using System;
using System.Collections.Generic;

namespace Kvartal.Core.State
{
    /// <summary>Unity adapter for Chapter world requests (Godot game.snapshot, hud, menu, route).</summary>
    public interface IChapterWorld
    {
        /// <summary>Capture world state in a slot (Snapshot.capture).</summary>
        CheckpointData Capture(string id, int wave, ChapterStats stats);
        /// <summary>Restore the world from a slot. cold resumes after quitting. Otherwise retry in the same session.</summary>
        void Restore(CheckpointData point, bool cold);
        /// <summary>Defer one frame. Input listeners cannot be removed inside their own handlers.</summary>
        void Defer(Action action);
        void NotifyCheckpoint(string caption, bool error);
        void HideDownedLabel();
        void ShowResult(bool finished);
        /// <summary>An intro that blocks retries is running (all except free roam).</summary>
        bool OpeningBlocksRetry { get; }
    }

    /// <summary>
    /// Chapter lifecycle from scripts/core/chapter.gd. Keep the latest checkpoint in memory even on disk failure.
    /// Write the slot only for menu launches (persistent). Technical launches such as CI leave the slot free.
    /// </summary>
    public sealed class Chapter
    {
        readonly IChapterWorld _world;
        readonly Func<CheckpointData, StoreResult> _write;
        Vec3? _previous;

        public CheckpointData Point;
        public ChapterStats Stats = new ChapterStats();
        public bool Persistent, Restoring, Finished;

        /// <param name="write">Slot writer. Defaults to CheckpointStore.Write.</param>
        public Chapter(IChapterWorld world, Func<CheckpointData, StoreResult> write = null)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _write = write ?? (d => CheckpointStore.Write(d));
        }

        /// <param name="chapterLaunch">Menu launch (chapter_launch metadata). Otherwise skip slot writes.</param>
        public void Setup(CheckpointData saved, bool chapterLaunch)
        {
            Persistent = chapterLaunch;
            if (saved != null)
            {
                Point = saved;
                Stats = saved.Stats.Clone();
                Restoring = true;
            }
        }

        public bool HasPoint => Point != null;

        /// <summary>Reached a waypoint (Route.Reached).</summary>
        public void Checkpoint(string id, int wave, bool playerDowned)
        {
            if (Restoring || Finished || playerDowned) return;
            CheckpointData data = _world.Capture(id, wave, Stats);
            if (!CheckpointStore.Valid(data)) return;   // Godot warns when saving a checkpoint fails.
            Point = data;
            _previous = data.Position;
            if (Persist()) _world.NotifyCheckpoint(CheckpointStore.Names[id], false);
        }

        bool Persist()
        {
            if (!Persistent || Point == null) return true;
            Point.Stats = Stats.Clone();
            if (_write(Point) == StoreResult.Ok) return true;
            _world.NotifyCheckpoint("Ошибка записи. Точка доступна до выхода.", true);
            return false;
        }

        /// <summary>Chapter clock uses real time even during slow motion.</summary>
        public void Tick(double dt, double timeScale, bool loading, bool controlsEnabled, bool downed, Vec3 playerPos)
        {
            if (Finished || Restoring || Point == null || loading) return;
            Stats.Seconds += dt / Math.Max(timeScale, 0.001);
            if (!controlsEnabled || downed)
            {
                _previous = null;
                return;
            }
            if (_previous.HasValue)
            {
                double dx = playerPos.X - _previous.Value.X, dz = playerPos.Z - _previous.Value.Z;
                double d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 2.0) Stats.Distance += d;   // Exclude teleportation and driving from distance traveled.
            }
            _previous = playerPos;
        }

        public void Damaged(double amount)
        {
            if (!Restoring && !Finished) Stats.Damage += amount;
        }

        public void Downed()
        {
            if (Finished || Restoring) return;
            Stats.Deaths++;
            Persist();
            _world.HideDownedLabel();
            _world.ShowResult(false);
        }

        public void Finish(bool playerDowned)
        {
            if (Finished || playerDowned) return;
            Finished = true;
            Persist();
            _world.ShowResult(true);
        }

        public IReadOnlyList<string> Summary()
        {
            int t = (int)Stats.Seconds;
            var lines = new List<string>();
            if (Point != null && !Finished) lines.Add("Контрольная точка   /   " + CheckpointStore.Names[Point.Id]);
            lines.Add("Время в игре   ·   " + (t / 3600).ToString("00") + ":" + ((t / 60) % 60).ToString("00") + ":" + (t % 60).ToString("00"));
            lines.Add("Пешком   ·   " + (long)Math.Round(Stats.Distance, MidpointRounding.AwayFromZero) + " м");
            lines.Add("Получено урона   ·   " + (long)Math.Round(Stats.Damage, MidpointRounding.AwayFromZero));
            lines.Add("Смертей   ·   " + Stats.Deaths);
            return lines;
        }

        public bool CanRetry()
        {
            if (Restoring || Finished || Point == null) return false;
            if (_world.OpeningBlocksRetry) return false;
            return true;
        }

        public void Retry()
        {
            if (!CanRetry()) return;
            Restoring = true;
            _world.Defer(() => RestoreNow(false));
        }

        public void ContinueGame() => RestoreNow(true);

        /// <summary>After the adapter restores the world, reread the position for distance tracking.</summary>
        void RestoreNow(bool cold)
        {
            _world.Restore(Point, cold);
            _previous = Point.Position;
            Restoring = false;
            _world.NotifyCheckpoint(CheckpointStore.Names[Point.Id], false);
        }

        /// <summary>Save the latest checkpoint and statistics on quit or return to menu.</summary>
        public void OnLeave(bool playerDowned)
        {
            if (!Finished && !Restoring && !playerDowned) Persist();
        }
    }
}
