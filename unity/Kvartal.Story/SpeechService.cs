using System;
using Kvartal.Contracts;

namespace Kvartal.Story
{
    /// <summary>
    /// Порт Yarik.say / stop_speech: проигрывает запись, если она есть, и всегда показывает субтитр.
    /// Субтитры обязательны: без записи голоса реплика видна текстом (правило владельца).
    /// </summary>
    public sealed class SpeechService
    {
        public const string Speaker = "Ярик";
        public const string VoicePrefix = "yarik_";

        readonly IVoiceOutput _voice;

        /// <summary>Подписчик (StoryOverlay) получает имя, текст и длительность.</summary>
        public event Action<string, string, float> Spoken;

        /// <summary>Если Spoken никто не слушает, текст уходит сюда (в Godot: hud.subtitle("Ярик: ...")).</summary>
        public Action<string, float> Fallback;

        /// <summary>Сколько ещё секунд «говорит» (клюв двигается).</summary>
        public float Talking { get; private set; }

        public SpeechService(IVoiceOutput voice) { _voice = voice; }

        /// <summary>Обновляет оставшееся время реплики, не прерывая запись или субтитры.</summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f) Talking = Math.Max(0f, Talking - deltaTime);
        }

        public void Stop()
        {
            Talking = 0f;
            _voice?.Stop();
        }

        /// <summary>Возвращает длину реплики: максимум из заданной и длины записи; без обеих 1 + 0,06 с на символ.</summary>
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
