namespace Kvartal.School.Fire
{
    /// <summary>Помещение школы для симуляции: имя, план, нижний и верхний уровни (порт записи School.rooms).</summary>
    public sealed class FireRoom
    {
        public string Name;
        public Rect2 Rect;
        public double Y0;
        public double Y1;
        /// <summary>Этаж: 0 подвал, 1 второй, 2 крыша и т. д. по таблице FLOOR_TYPES школы.</summary>
        public int Floor;

        public double Height => Y1 - Y0;
    }
}
