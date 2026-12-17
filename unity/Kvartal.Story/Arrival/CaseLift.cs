using System;

namespace Kvartal.Story.Arrival
{
    /// <summary>Гладкая ступенька как smoothstep в Godot.</summary>
    public static class Ease
    {
        public static float Smoothstep(float from, float to, float x)
        {
            if (Math.Abs(from - to) < 1e-6f) return x < from ? 0f : 1f;
            float s = Math.Min(1f, Math.Max(0f, (x - from) / (to - from)));
            return s * s * (3f - 2f * s);
        }
    }

    /// <summary>Фазы подъёма кофров из багажника (cases.gd.lift) и разовые звуки. Геометрию кадра считает Unity-адаптер.</summary>
    public sealed class CaseLift
    {
        /// <summary>Малый кофр взят рукой (t ≥ 1,29): звук «fence» −21 дБ.</summary>
        public bool Attached { get; private set; }
        public bool Landed { get; private set; }
        public bool Tapped { get; private set; }

        /// <summary>Звук: имя и громкость в дБ.</summary>
        public event Action<string, float> Sound;

        public float Hop, Reach, Pull, Down, Extend, Hold, Heft, Lower;

        public void Reset()
        {
            Attached = false;
            Landed = false;
            Tapped = false;
            Hop = Reach = Pull = Down = Extend = Hold = Heft = Lower = 0f;
        }

        public void Update(float t)
        {
            Hop = Ease.Smoothstep(0.03f, 0.75f, t);
            Reach = Ease.Smoothstep(0.7f, 1.29f, t);
            Pull = Ease.Smoothstep(1.33f, 2.09f, t);
            Down = Ease.Smoothstep(2.11f, 2.78f, t);
            if (t >= 1.29f && !Attached)
            {
                Attached = true;
                Sound?.Invoke("fence", -21f);
            }
            if (t >= 2.74f && !Landed)
            {
                Landed = true;
                Sound?.Invoke("land", -14f);
            }
            Extend = Ease.Smoothstep(1.74f, 2.72f, t);
            Hold = Ease.Smoothstep(2.65f, 2.97f, t);
            Heft = Ease.Smoothstep(2.95f, 3.83f, t);
            Lower = Ease.Smoothstep(3.83f, 4.57f, t);
            if (Hold > 0.8f && !Tapped)
            {
                Tapped = true;
                Sound?.Invoke("metal", -20f);
            }
        }

        /// <summary>Перчатка видна с t ≥ 1,74.</summary>
        public static bool GloveVisible(float t) => t >= 1.74f;
    }
}
