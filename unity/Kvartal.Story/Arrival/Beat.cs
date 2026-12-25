namespace Kvartal.Story.Arrival
{
    /// <summary>Prologue beats (Beat enum in prologue.gd). Preserve the order because transitions and dialogue keys depend on it.</summary>
    public enum Beat { Drive, Park, Boot, Lift, Room, Reply, Evac, Hatch, Climb, Radio, Live, Later }

    public static class BeatNames
    {
        /// <summary>Godot beat name (DRIVE, PARK, …) used by lines.gd to look up dialogue.</summary>
        public static string Godot(this Beat beat) => beat.ToString().ToUpperInvariant();
    }
}
