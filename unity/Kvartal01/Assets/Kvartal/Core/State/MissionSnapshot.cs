namespace Kvartal.Core.State
{
    /// <summary>A stable mission checkpoint and committed player resources. No transient inputs.</summary>
    public readonly struct MissionSnapshot
    {
        public readonly int Checkpoint, Selected, Pistol, PistolReserve, Rifle, RifleReserve, Arrows, Bolts;
        public readonly bool Loaded;
        public readonly double Hp;

        public MissionSnapshot(int checkpoint) : this(checkpoint, 0, 8, 40, 30, 240, 12, 8, false, 100) { }

        public MissionSnapshot(int checkpoint, int selected, int pistol, int pistolReserve, int rifle,
            int rifleReserve, int arrows, int bolts, bool loaded, double hp)
        {
            Checkpoint = checkpoint;
            Selected = selected;
            Pistol = pistol;
            PistolReserve = pistolReserve;
            Rifle = rifle;
            RifleReserve = rifleReserve;
            Arrows = arrows;
            Bolts = bolts;
            Loaded = loaded;
            Hp = hp;
        }

        public bool Valid => Checkpoint >= MissionRun.Start && Checkpoint <= MissionRun.Complete &&
            Selected >= 0 && Selected <= 4 && Pistol >= 0 && Pistol <= 8 && PistolReserve >= 0 && PistolReserve <= 40 &&
            Rifle >= 0 && Rifle <= 30 && RifleReserve >= 0 && RifleReserve <= 240 && Arrows >= 0 && Arrows <= 12 &&
            Bolts >= 0 && Bolts <= (Loaded ? 7 : 8) && Hp > 0 && Hp <= 100;
    }
}
