using System;

namespace Kvartal.Core.State
{
    /// <summary>World facts the errand reads each frame.</summary>
    public struct ErrandFacts
    {
        public bool Driving, Downed, PlayerInRoom, YarikInRoom, PlayerAtCar;
    }

    /// <summary>
    /// Test mission over what the courtyard already has, to prove objectives and checkpoints. Not story.
    /// Steps advance in order, one per call. A checkpoint is taken on foot only.
    /// </summary>
    public static class CourtyardErrand
    {
        public const int Board = 0, Leave = 1, Escort = 2, Return = 3, Done = 4;

        static readonly string[] Texts =
        {
            "Get into the Niva (E at the driver door)",
            "Drive if you like, then stop and get out",
            "Take Yarik to Room 203 in the school (G: he leads)",
            "Go back to the Niva",
            "Errand complete",
        };

        public static string Text(int step) => Texts[Math.Max(0, Math.Min(Done, step))];

        public static int Advance(int step, in ErrandFacts f)
        {
            if (f.Downed) return step;
            switch (step)
            {
                case Board: return f.Driving ? Leave : step;
                case Leave: return f.Driving ? step : Escort;
                case Escort: return !f.Driving && f.PlayerInRoom && f.YarikInRoom ? Return : step;
                case Return: return !f.Driving && f.PlayerAtCar ? Done : step;
                default: return step;
            }
        }

        /// <summary>Checkpoint id that resumes at this step. Null while seated in the car.</summary>
        public static string CheckpointId(int step)
        {
            switch (step)
            {
                case Board: return "court-start";
                case Escort: return "court-out";
                case Return: return "court-203";
                case Done: return "court-done";
                default: return null;
            }
        }

        /// <summary>Step to resume from a checkpoint id, or -1 for a slot of another mission.</summary>
        public static int StepOf(string id)
        {
            for (int step = Board; step <= Done; step++)
                if (id != null && CheckpointId(step) == id) return step;
            return -1;
        }
    }
}
