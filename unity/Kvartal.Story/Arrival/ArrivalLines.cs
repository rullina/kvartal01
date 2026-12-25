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

        public Cue(float start, float end, string id, string speaker, string text, string delivery)
        {
            Start = start;
            End = end;
            Id = id;
            Speaker = speaker;
            Text = text;
            Delivery = delivery;
        }

        public bool IsYarik => Speaker == "Ярик";

        /// <summary>Voice recording key. Only the owner records the voice. If a recording is missing, show subtitles alone. Never synthesize a replacement.</summary>
        public string VoiceKey => "roll_" + Id;

        public bool Covers(float t) => t >= Start && t < End;
    }

    /// <summary>
    /// Prologue dialogue from scripts/arrival/lines.gd with the original wording.
    /// The owner requires Yarik's sharp tone and profanity to stay intact. Compare with Godot using tests/golden/prologue_lines.json.
    /// </summary>
    public static class ArrivalLines
    {
        private static readonly Dictionary<Beat, Cue[]> Table = new Dictionary<Beat, Cue[]>
        {
            { Beat.Drive, new[] {
                new Cue(0.55f, 1.73f, "ya01", "Ярик", "Раз, два…", "Проверка связи, буднично"),
                new Cue(1.92f, 2.49f, "me01", "Ты", "Три.", "На автомате"),
                new Cue(2.75f, 6.21f, "ya02", "Ярик", "Да я знаю, что ты тут. Я район вызываю.", "Вполголоса, на слове «район» чуть громче") } },
            { Beat.Lift, new[] {
                new Cue(0.30f, 2.31f, "ya03", "Ярик", "Бери большой. Там эфир.", "Деловито, на ходу"),
                new Cue(2.73f, 4.77f, "ya04", "Ярик", "Бля… А маленький-то тяжелее.", "Дыхание сбилось при приземлении") } },
            { Beat.Room, new[] {
                new Cue(0.58f, 3.69f, "ya05", "Ярик", "А мне сказали, тут один сторож остался.", "Тихо, разглядывает дальние парты") } },
            { Beat.Reply, new[] {
                new Cue(0.32f, 3.78f, "pa01", "Громкая связь", "Эвакуация завершена. В здании никого нет.", "Голос Ярика, короткий кашель перед второй фразой"),
                new Cue(4.02f, 6.04f, "guest01", "Женщина", "А нам теперь домой можно?", "Совершенно серьёзно"),
                new Cue(6.24f, 8.89f, "ya06", "Ярик", "Секунду, пожалуйста. Я тут сам себя слушаю.", "Непривычно вежливо, взгляд на динамик"),
                new Cue(9.13f, 12.59f, "pa01", "Громкая связь", "Эвакуация завершена. В здании никого нет.", "Тот же файл, включая кашель"),
                new Cue(12.80f, 15.36f, "ya07", "Ярик", "Слышал? Кашляю в одном и том же месте.", "Почти шёпот"),
                new Cue(15.52f, 18.25f, "ya08", "Ярик", "Сука. Это ж мой новогодний эфир.", "Узнал себя, зло, без крика") } },
            { Beat.Evac, new[] {
                new Cue(0.91f, 3.44f, "ya09", "Ярик", "Эй! Не дави, блядь! Дай ей встать!", "Резко и громко, через шум"),
                new Cue(4.15f, 6.42f, "guest02", "Голос в коридоре", "Из двести первого все вышли?", "Прокричать на ходу"),
                new Cue(7.20f, 9.13f, "guest03", "Издалека", "Здесь мы! Держи дверь!", "С другого конца коридора"),
                new Cue(10.12f, 13.30f, "ya10", "Ярик", "Семьдесят четыре человека. Вот тебе и «никого».", "Оглянулся и перевёл дыхание"),
                new Cue(14.08f, 17.61f, "ya11", "Ярик", "На крышу. Сейчас весь район услышит, что я живой.", "Спокойно, решительно") } },
            { Beat.Climb, new[] {
                new Cue(0.53f, 3.90f, "ya12", "Ярик", "Ты давай за мной. Ой, бля… У тебя ж крыльев нет.", "Серьёзно, короткая заминка перед шуткой") } },
            { Beat.Live, new[] {
                new Cue(0.63f, 1.95f, "ya13", "Ярик", "Раз, два…", "После двух стуков. Ждёт ответа"),
                new Cue(3.51f, 4.24f, "radio01", "Стадион", "Три.", "Один уставший голос, очень далеко"),
                new Cue(4.75f, 7.56f, "ya14", "Ярик", "Живой, зараза… Я уж думал, один остался.", "Сначала выдох, затем улыбка") } },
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
