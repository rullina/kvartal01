namespace Kvartal.Story.Arrival
{
    /// <summary>Такты вступления (enum Beat из prologue.gd). Порядок обязателен: по нему идёт переход и ключ реплик.</summary>
    public enum Beat { Drive, Park, Boot, Lift, Room, Reply, Evac, Hatch, Climb, Radio, Live, Later }

    public static class BeatNames
    {
        /// <summary>Имя такта как в Godot (DRIVE, PARK…): по нему lines.gd ищет реплики.</summary>
        public static string Godot(this Beat beat) => beat.ToString().ToUpperInvariant();
    }
}
