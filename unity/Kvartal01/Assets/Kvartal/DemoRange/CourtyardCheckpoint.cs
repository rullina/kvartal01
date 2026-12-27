using Kvartal.Core.State;

namespace Kvartal.DemoRange
{
    /// <summary>Checkpoint state that outlives a courtyard reload.</summary>
    public static class CourtyardCheckpoint
    {
        internal static CheckpointData Pending;
        internal static bool Prompted;
        internal static CourtyardMission Current;

        /// <summary>Reload at this run's last checkpoint. False when there is none, so the caller restarts.</summary>
        public static bool TryContinue() => Current && Current.ContinueFromLast();

        /// <summary>Forget the pending load and the launch prompt, as a new process would.</summary>
        public static void Forget()
        {
            Pending = null;
            Prompted = false;
        }
    }
}
