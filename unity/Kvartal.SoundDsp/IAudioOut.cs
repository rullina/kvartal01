using Kvartal.Contracts;
namespace Kvartal.SoundDsp
{
    /// <summary>
    /// То, что звук машины просит у воспроизведения. В Godot это узел `audio.gd` (`layer`, `shot`);
    /// в Unity — адаптер над AudioSource (петли с голосом только пока слышны, `max_db` и пр. решает адаптер).
    /// Имена клипов — базовые имена файлов из audio/cars (`idle`, `crush_cab`, …), см. Clips.
    /// </summary>
    public interface IAudioOut
    {
        /// <summary>Петля: следует за кузовом, громкость линейная; шаг питча адаптер зажимает ClampLayerPitch.</summary>
        void Layer(string clip, Vec3 at, double gain, double pitch);

        /// <summary>Однократный звук: громкость в дБ, шина Cars или CarImpacts.</summary>
        void Shot(string clip, Vec3 at, double db, double pitch, string bus);
    }

    public static class Buses
    {
        public const string Cars = "Cars";
        public const string CarImpacts = "CarImpacts";
    }

    public static class Clips
    {
        public const string Idle = "idle", Low = "low", Pull = "pull", Power = "power", Redline = "redline";
        public const string Coast = "coast", Overrun = "overrun";
        public const string DieselIdle = "diesel_idle", DieselPull = "diesel_pull", DieselHigh = "diesel_high";
        public const string Pads = "pads", Corner = "corner", Skid = "skid", HandUp = "hand_up", HandDown = "hand_down";
        public const string Asphalt = "asphalt", Wet = "wet", Grass = "grass", Gravel = "gravel", Bump = "bump", Spring = "spring";
        public const string Tap = "tap", Dent = "dent", Crush = "crush", CrushCab = "crush_cab", Glass = "glass", Scrape = "scrape";
        public const string Start = "start", Stop = "stop", Door = "door", Shut = "shut", Shift = "shift", Select = "select";
    }
}
