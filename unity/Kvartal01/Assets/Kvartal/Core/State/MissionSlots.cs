using System;
using System.IO;

namespace Kvartal.Core.State
{
    /// <summary>Adapted from Claude #460. The former single checkpoint remains manual slot 1.</summary>
    public sealed class MissionSlots
    {
        public const int Auto = 0, FirstManual = 1, LastManual = 3;
        readonly MissionStore[] stores;
        public bool Enabled => stores != null;

        public MissionSlots(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return;
            stores = new[]
            {
                new MissionStore(Path.Combine(root, "courtyard-auto.mission")),
                new MissionStore(Path.Combine(root, "courtyard.mission")),
                new MissionStore(Path.Combine(root, "courtyard-2.mission")),
                new MissionStore(Path.Combine(root, "courtyard-3.mission"))
            };
        }

        public bool SaveManual(int index, MissionSnapshot value) =>
            Enabled && index >= FirstManual && index <= LastManual && stores[index].TrySave(value);

        public bool Autosave(MissionSnapshot value) => Autosave(value, null);

        public bool Autosave(MissionSnapshot value, MissionStore.SaveProbe probe) =>
            Enabled && value.Checkpoint != MissionRun.Start && stores[Auto].TrySave(value, probe);

        public bool Read(int index, out MissionSnapshot value, out bool recovered)
        {
            value = default;
            recovered = false;
            return Enabled && index >= Auto && index <= LastManual &&
                stores[index].TryRead(out value, out recovered, out _);
        }

        public bool Latest(out MissionSnapshot value, out bool recovered) =>
            Latest(out value, out recovered, out _);

        public bool Latest(out MissionSnapshot value, out bool recovered, out int source)
        {
            source = -1;
            value = default;
            recovered = false;
            if (!Enabled) return false;
            DateTime newest = default;
            bool found = false;
            // Prefer an explicit save if the filesystem timestamps tie.
            for (int i = FirstManual; i <= LastManual + 1; i++)
            {
                int index = i == LastManual + 1 ? Auto : i;
                var slot = stores[index];
                if (!slot.TryRead(out var candidate, out bool backup, out var time)) continue;
                if (found && time <= newest) continue;
                found = true;
                newest = time;
                source = index;
                value = candidate;
                recovered = backup;
            }
            return found;
        }

        public string Label(int index)
        {
            if (!Enabled || index < Auto || index > LastManual) return "Unavailable";
            string name = index == Auto ? "Auto" : "Slot " + index;
            if (!Read(index, out var value, out bool backup))
                return name + (stores[index].Exists ? " - damaged" : " - empty");
            string stage = value.Checkpoint switch
            {
                MissionRun.Start => "Start",
                MissionRun.Door => "Niva",
                MissionRun.Range => "Range",
                _ => "Complete"
            };
            return name + " - " + stage + (backup ? " (backup)" : "");
        }
    }
}
