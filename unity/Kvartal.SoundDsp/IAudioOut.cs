using Kvartal.Contracts;
namespace Kvartal.SoundDsp
{
    /// <summary>
    /// Vehicle audio playback interface. Godot uses the `audio.gd` node (`layer`, `shot`).
    /// Unity uses an AudioSource adapter that assigns voices to loops only while audible and handles `max_db` and related settings.
    /// Clip names are base filenames from audio/cars (`idle`, `crush_cab`, …). See Clips.
    /// </summary>
    public interface IAudioOut
    {
        /// <summary>A loop follows the body and uses linear volume. The adapter limits pitch with ClampLayerPitch.</summary>
        void Layer(string clip, Vec3 at, double gain, double pitch);

        /// <summary>A one-shot uses volume in dB and the Cars or CarImpacts bus.</summary>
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
