namespace Kvartal.School.Fire
{
    /// <summary>School room name, plan and lower and upper elevations for simulation (port of a School.rooms entry).</summary>
    public sealed class FireRoom
    {
        public string Name;
        public Rect2 Rect;
        public double Y0;
        public double Y1;
        /// <summary>Floor per the school's FLOOR_TYPES table (0 basement, 1 second floor, 2 roof, etc.).</summary>
        public int Floor;

        public double Height => Y1 - Y0;
    }
}
