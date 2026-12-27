using System.Collections.Generic;

namespace Kvartal.Story.Arrival
{
    /// <summary>Prologue line (a CUES row in lines.gd) with time window, recording ID, speaker, text and delivery.</summary>
    public sealed class Cue
    {
        public readonly float Start;
        public readonly float End;
        public readonly string Id;
        public readonly string Speaker;
        public readonly string Text;
        public readonly string Delivery;

        // Preserve the recording script for build-32 parity. The game displays the English fields.
        public readonly string SourceSpeaker;
        public readonly string SourceText;
        public readonly string SourceDelivery;

        public Cue(float start, float end, string id, string speaker, string text, string delivery)
            : this(start, end, id, speaker, text, delivery, speaker, text, delivery) { }

        internal Cue(float start, float end, string id, string speaker, string text, string delivery,
            string sourceSpeaker, string sourceText, string sourceDelivery)
        {
            Start = start;
            End = end;
            Id = id;
            Speaker = speaker;
            Text = text;
            Delivery = delivery;
            SourceSpeaker = sourceSpeaker;
            SourceText = sourceText;
            SourceDelivery = sourceDelivery;
        }

        public bool IsYarik => Speaker == "Yarik" || Speaker == "Ярик";

        /// <summary>Voice recording key. Only the owner records the voice. If a recording is missing, show subtitles alone. Never synthesize a replacement.</summary>
        public string VoiceKey => "roll_" + Id;

        public bool Covers(float t) => t >= Start && t < End;
    }

    /// <summary>
    /// English subtitles and delivery from Yarik-32.md alongside the verbatim scripts/arrival/lines.gd cues.
    /// The owner requires Yarik's sharp tone and profanity to stay intact. Compare with Godot using tests/golden/prologue_lines.json.
    /// </summary>
    public static class ArrivalLines
    {
        private static readonly Dictionary<Beat, Cue[]> Table = new Dictionary<Beat, Cue[]>
        {
            { Beat.Drive, new[] {
                new Cue(0.55f, 1.73f, "ya01", "Yarik", "One, two…", "Routine radio check",
                    "Ярик", "Раз, два…", "Проверка связи, буднично"),
                new Cue(1.92f, 2.49f, "me01", "You", "Three.", "By reflex",
                    "Ты", "Три.", "На автомате"),
                new Cue(2.75f, 6.21f, "ya02", "Yarik", "Yeah, I know you’re here. I’m calling the district.", "Under his breath, a little louder on “district”",
                    "Ярик", "Да я знаю, что ты тут. Я район вызываю.", "Вполголоса, на слове «район» чуть громче") } },
            { Beat.Lift, new[] {
                new Cue(0.30f, 2.31f, "ya03", "Yarik", "Take the big one. That’s the broadcast gear.", "Brisk, on the move",
                    "Ярик", "Бери большой. Там эфир.", "Деловито, на ходу"),
                new Cue(2.73f, 4.77f, "ya04", "Yarik", "Fuck… The little one’s heavier.", "Landing knocks the wind out of him",
                    "Ярик", "Бля… А маленький-то тяжелее.", "Дыхание сбилось при приземлении") } },
            { Beat.Room, new[] {
                new Cue(0.58f, 3.69f, "ya05", "Yarik", "They told me there was just one watchman left.", "Quietly, looking at the desks in the back",
                    "Ярик", "А мне сказали, тут один сторож остался.", "Тихо, разглядывает дальние парты") } },
            { Beat.Reply, new[] {
                new Cue(0.32f, 3.78f, "pa01", "PA", "Evacuation complete. The building is empty.", "Yarik’s voice. Cough briefly before the second sentence",
                    "Громкая связь", "Эвакуация завершена. В здании никого нет.", "Голос Ярика, короткий кашель перед второй фразой"),
                new Cue(4.02f, 6.04f, "guest01", "Woman", "Can we go home now?", "Dead serious",
                    "Женщина", "А нам теперь домой можно?", "Совершенно серьёзно"),
                new Cue(6.24f, 8.89f, "ya06", "Yarik", "One moment, please. I’m listening to myself.", "Unusually polite, eyes on the speaker",
                    "Ярик", "Секунду, пожалуйста. Я тут сам себя слушаю.", "Непривычно вежливо, взгляд на динамик"),
                new Cue(9.13f, 12.59f, "pa01", "PA", "Evacuation complete. The building is empty.", "Replay the same file, cough and all",
                    "Громкая связь", "Эвакуация завершена. В здании никого нет.", "Тот же файл, включая кашель"),
                new Cue(12.80f, 15.36f, "ya07", "Yarik", "Hear that? I cough in the exact same spot.", "Almost a whisper",
                    "Ярик", "Слышал? Кашляю в одном и том же месте.", "Почти шёпот"),
                new Cue(15.52f, 18.25f, "ya08", "Yarik", "Fuck. That’s my New Year’s show.", "He recognizes his voice. Angry, no shouting",
                    "Ярик", "Сука. Это ж мой новогодний эфир.", "Узнал себя, зло, без крика") } },
            { Beat.Evac, new[] {
                new Cue(0.91f, 3.44f, "ya09", "Yarik", "Hey! Quit fucking pushing! Let her up!", "Sharp and loud over the noise",
                    "Ярик", "Эй! Не дави, блядь! Дай ей встать!", "Резко и громко, через шум"),
                new Cue(4.15f, 6.42f, "guest02", "Voice in the corridor", "Everybody out of 201?", "Shout on the move",
                    "Голос в коридоре", "Из двести первого все вышли?", "Прокричать на ходу"),
                new Cue(7.20f, 9.13f, "guest03", "Distant voice", "We’re here! Hold the door!", "From the far end of the corridor",
                    "Издалека", "Здесь мы! Держи дверь!", "С другого конца коридора"),
                new Cue(10.12f, 13.30f, "ya10", "Yarik", "Seventy-four people. So much for “empty.”", "Looks back and catches his breath",
                    "Ярик", "Семьдесят четыре человека. Вот тебе и «никого».", "Оглянулся и перевёл дыхание"),
                new Cue(14.08f, 17.61f, "ya11", "Yarik", "Roof. Time the whole district heard I’m alive.", "Calm and firm",
                    "Ярик", "На крышу. Сейчас весь район услышит, что я живой.", "Спокойно, решительно") } },
            { Beat.Climb, new[] {
                new Cue(0.53f, 3.90f, "ya12", "Yarik", "Follow me. Oh, shit… You don’t have wings.", "Serious, short beat before the joke",
                    "Ярик", "Ты давай за мной. Ой, бля… У тебя ж крыльев нет.", "Серьёзно, короткая заминка перед шуткой") } },
            { Beat.Live, new[] {
                new Cue(0.63f, 1.95f, "ya13", "Yarik", "One, two…", "Two taps first. Wait for an answer",
                    "Ярик", "Раз, два…", "После двух стуков. Ждёт ответа"),
                new Cue(3.51f, 4.24f, "radio01", "Stadium", "Three.", "One tired voice, very far away",
                    "Стадион", "Три.", "Один уставший голос, очень далеко"),
                new Cue(4.75f, 7.56f, "ya14", "Yarik", "You’re alive, you bastard… Thought I was the last one.", "Exhale, then smile",
                    "Ярик", "Живой, зараза… Я уж думал, один остался.", "Сначала выдох, затем улыбка") } },
        };

        private static readonly Cue[] None = new Cue[0];

        public static IReadOnlyList<Cue> For(Beat beat) => Table.TryGetValue(beat, out var list) ? list : None;

        /// <summary>Beats with dialogue in prologue order.</summary>
        public static IEnumerable<Beat> Beats()
        {
            foreach (Beat beat in System.Enum.GetValues(typeof(Beat)))
                if (Table.ContainsKey(beat)) yield return beat;
        }
    }
}
