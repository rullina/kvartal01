using System;
using System.Numerics;
using static System.MathF;
using static Kvartal.Duel.Motion;

namespace Kvartal.Duel
{
    // Deliberately value-only: no way to read a rival's command, stamina, action or hit window.
    internal readonly struct Sight
    {
        public readonly float Range, Bearing, Facing, Height, Extension, Motion, Knee, Closing;
        public readonly bool Visible;
        public Sight(Fighter self, Fighter other)
        {
            Vector3 delta = other.Root - self.Root;
            Range = delta.Length();
            Vector3 dir = delta / Range;
            float dot = Vector3.Dot(dir, self.Facing);
            Bearing = Atan2(Vector3.Dot(dir, Right(self.Yaw)), dot);
            Visible = dot > .36f;
            Facing = -Vector3.Dot(dir, other.Facing);
            Skeleton s = other.Body, p = other.Previous;
            var hand = Vector3.Dot(s.Left.End - s.RightArm.End, dir) < 0 ? s.Left.End : s.RightArm.End;
            Height = hand.Y;
            Extension = Vector3.Dot(s.Chest - hand, dir);
            float Speed(Vector3 now, Vector3 then) => Vector3.Dot(then - now, dir) / Bout.Dt;
            Motion = .54f * Max(Vector3.Distance(s.Left.End, p.Left.End), Vector3.Distance(s.RightArm.End, p.RightArm.End)) / Bout.Dt +
                Max(Speed(s.Left.End, p.Left.End), Speed(s.RightArm.End, p.RightArm.End)) +
                .4f * Max(Speed(s.Left.Start, p.Left.Start), Speed(s.RightArm.Start, p.RightArm.Start));
            Knee = s.RearLeg.End.Y;
            Closing = Speed(s.Chest, p.Chest);
        }
    }

    internal sealed class Opponent
    {
        readonly Sight[] history = new Sight[101];
        uint seed;
        int next = 27, defendUntil, alertUntil, lastThreat = -100, counterUntil;
        Cover cover;
        float pace;
        bool extended;
        public Cue Cue { get; private set; }
        public bool Decided { get; private set; }
        public string Reason { get; private set; } = "наблюдает";

        public Opponent(uint seed) => this.seed = seed;
        float Roll()
        {
            seed = unchecked(seed * 1664525u + 1013904223u);
            return (seed >> 8) / 16777216f;
        }

        void Choose(Cue cue, string why)
        {
            Cue = cue;
            Reason = why;
            Decided = true;
        }

        public Command Think(Fighter self, Sight now, Rules rules, int tick)
        {
            Decided = false;
            history[tick % history.Length] = now;
            int past = tick - Math.Clamp((int)Round(rules.Perception / Bout.Dt), 0, history.Length - 1);
            if (past < 0) return default;
            Sight seen = history[past % history.Length];
            var cmd = new Command { Turn = Math.Clamp(seen.Bearing * .067f, -.048f, .048f) };
            if (!seen.Visible) return cmd;
            if (tick >= defendUntil) cover = Cover.Open;
            bool tired = self.Fatigue > .77f || self.Support < .32f;
            bool threat = seen.Facing > .62f && seen.Range < 1.5f &&
                (seen.Motion > .48f && seen.Motion > seen.Closing + .32f || seen.Knee > .23f);
            if (seen.Extension > .49f || seen.Knee > .48f) extended = true;
            if (extended && seen.Extension < .44f && seen.Knee < .25f)
            {
                extended = false;
                counterUntil = tick + 74;
            }

            if (threat && tick > lastThreat + 43 && self.Free && tick >= alertUntil)
            {
                lastThreat = tick;
                if (Roll() < .26f && self.Wait <= 0)
                {
                    cmd.Step = true;
                    pace = -1;
                    next = tick + 19;
                    Choose(Cue.Reaction, "замах · разрыв дистанции");
                }
                else
                {
                    bool low = seen.Knee > .23f || seen.Height < 1.31f;
                    if (Roll() < rules.Mistake) low = !low;
                    cover = low ? Cover.Ribs : Cover.High;
                    defendUntil = tick + 26;
                    pace = 0;
                    next = defendUntil;
                    Choose(Cue.Reaction, low ? "движение · локти вниз" : "движение · руки вверх");
                }
            }
            else if (self.Free && tick >= next)
            {
                float roll = Roll();
                bool counter = tick < counterUntil;
                if (tired || seen.Range < .78f)
                {
                    pace = -.72f;
                    next = tick + 32;
                    Choose(Cue.Prediction, "восстановление · отойти");
                }
                else if (seen.Range > 1.13f || Abs(seen.Bearing) > .31f)
                {
                    pace = seen.Range > 1.31f ? .82f : .51f;
                    next = tick + 12;
                    Choose(Cue.Prediction, "дальняя дистанция · сближение");
                }
                else if (!counter && self.High + self.Low == 0 && roll < .26f)
                {
                    cover = Roll() < .74f ? Cover.High : Cover.Ribs;
                    defendUntil = tick + 34;
                    pace = 0;
                    next = defendUntil;
                    Choose(Cue.Prediction, "близко · заранее закрыться");
                }
                else
                {
                    pace = 0;
                    if (self.High + self.Low < .32f && self.Dash <= 0)
                    {
                        cmd.Attack = roll > .79f ? Strike.Kick :
                            roll > .5f ? Strike.Cross : Strike.Jab;
                        counterUntil = 0;
                        alertUntil = tick + 25;
                        next = tick + 58 + (int)(Roll() * 34);
                        Choose(counter ? Cue.Counter : Cue.Initiative,
                            counter ? "возврат конечности · ответ" : "в пределах удара · атака");
                    }
                }
            }
            cmd.Forward = self.Free ? pace : 0;
            cmd.Guard = cover;
            return cmd;
        }
    }
}
