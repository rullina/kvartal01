using System;
using Kvartal.Contracts;

namespace Kvartal.Story
{
    /// <summary>
    /// Port of Yarik.say and stop_speech. Play the recording when available and always show the subtitle.
    /// The owner requires subtitles even when the voice recording is missing.
    /// </summary>
    public sealed class SpeechService
    {
        public const string Speaker = "Yarik";
        public const string VoicePrefix = "yarik_";

        readonly IVoiceOutput _voice;

        /// <summary>The subscriber (StoryOverlay) receives the speaker's name, text and duration.</summary>
        public event Action<string, string, float> Spoken;

        /// <summary>If Spoken has no subscribers, use this subtitle fallback (Godot hud.subtitle with speaker and text).</summary>
        public Action<string, float> Fallback;

        /// <summary>Seconds of speech remaining for beak movement.</summary>
        public float Talking { get; private set; }

        public SpeechService(IVoiceOutput voice) { _voice = voice; }

        /// <summary>Update the remaining speech time without interrupting playback or subtitles.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f) Talking = Math.Max(0f, Talking - deltaTime);
        }

        public void Stop()
        {
            Talking = 0f;
            _voice?.Stop();
        }

        /// <summary>Return the longer of the requested and recorded durations. If neither is available, use 1 s plus 0.06 s per character.</summary>
        public float Say(string voiceName, string subtitle = "", float duration = 0f)
        {
            Stop();
            float length = duration;
            if (!string.IsNullOrEmpty(voiceName) && _voice != null)
            {
                float? recorded = _voice.Play(VoicePrefix + voiceName);
                if (recorded.HasValue && recorded.Value > length) length = recorded.Value;
            }
            subtitle = subtitle ?? "";
            if (length <= 0f) length = 1f + subtitle.Length * 0.06f;
            Talking = length;
            if (subtitle != "")
            {
                if (Spoken != null) Spoken(Speaker, subtitle, length);
                else Fallback?.Invoke(Speaker + ": " + subtitle, length);
                GameEvents.Publish(new Spoken(Speaker, subtitle, length));
            }
            return length;
        }
    }
}
