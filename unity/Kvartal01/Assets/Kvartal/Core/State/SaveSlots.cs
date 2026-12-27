using System;
using System.Globalization;
using System.IO;

namespace Kvartal.Core.State
{
    public sealed class SlotInfo
    {
        public int Index;
        public string Path;
        /// <summary>Null for an empty or unreadable slot.</summary>
        public CheckpointData Data;
        public bool Exists;
        public DateTime Written;
    }

    /// <summary>Autosave (slot 0) plus manual slots for the courtyard, each one CheckpointStore file.</summary>
    public static class SaveSlots
    {
        public const int Auto = 0, Count = 4;

        public static string PathOf(string root, int index)
        {
            if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            return System.IO.Path.Combine(root,
                index == Auto ? "courtyard-auto.save" : "courtyard-" + index.ToString(CultureInfo.InvariantCulture) + ".save");
        }

        public static SlotInfo Read(string root, int index)
        {
            var info = new SlotInfo { Index = index, Path = PathOf(root, index) };
            try
            {
                if (!File.Exists(info.Path)) return info;
                info.Exists = true;
                info.Written = File.GetLastWriteTimeUtc(info.Path);
                var data = CheckpointStore.Read(info.Path);
                if (data != null && CourtyardErrand.StepOf(data.Id) >= 0) info.Data = data;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return info;
        }

        /// <summary>The most recently written readable slot, or null.</summary>
        public static SlotInfo Latest(string root)
        {
            SlotInfo latest = null;
            for (int i = 0; i < Count; i++)
            {
                var info = Read(root, i);
                if (info.Data != null && (latest == null || info.Written > latest.Written)) latest = info;
            }
            return latest;
        }

        public static string Title(SlotInfo info)
        {
            string name = info.Index == Auto ? "Autosave" : "Slot " + info.Index.ToString(CultureInfo.InvariantCulture);
            if (info.Data == null) return name + (info.Exists ? ": unreadable" : ": empty");
            int t = (int)info.Data.Stats.Seconds;
            return name + ": " + CheckpointStore.Names[info.Data.Id] + ", " +
                (t / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (t % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
