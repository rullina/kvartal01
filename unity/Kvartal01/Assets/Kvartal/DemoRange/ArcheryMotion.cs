using System;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Kvartal.DemoRange.Tests")]

namespace Kvartal.DemoRange
{
    // Authored in millimetres about the arrow shelf. Positive Z points downrange.
    internal sealed class ArcheryMotion
    {
        public bool Bolt { get; private set; }
        public bool Shaft { get; private set; }
        public float Aim { get; private set; }
        public float Kick { get; private set; }
        public float Pull { get; private set; }
        public float Feed { get; private set; }
        public float Reach { get; private set; }
        public float Seat { get; private set; }
        public float Dip { get; private set; }
        public float Pluck { get; private set; }
        public float Nock => Bolt ? -85 - 330 * Pull : -180 - 450 * Pull;
        public float Span => Bolt ? 370 - 65 * Pull : 665 - 75 * Pull;
        public float Tip => Bolt ? -85 - 120 * Pull : -180 - 145 * Pull;

        float age = 1, releasedPull;

        static float Unit(float value) => value > 0 ? Math.Min(value, 1) : 0;
        static float Ease(float t, float a, float b)
        {
            float u = Unit((t - a) / (b - a));
            return u * u * (3 - 2 * u);
        }

        public void Reset()
        {
            age = 1;
            Aim = Kick = Pull = Feed = Reach = Seat = Dip = Pluck = releasedPull = 0;
            Shaft = false;
        }

        public void Step(bool bolt, bool aiming, float draw, bool loaded, float reload, bool fired, float dt)
        {
            if (Bolt != bolt) Reset();
            Bolt = bolt;
            float t = Unit(reload);
            bool loading = reload >= 0;
            if (fired)
            {
                releasedPull = bolt ? 1 : Pull;
                age = 0;
            }
            else age = Unit(age + Math.Max(0, dt));

            float step = Math.Max(dt, 0) * 7;
            Aim = Unit(Aim + (aiming && !loading ? step : -step));
            Kick = (1 - Ease(age, 0, .19f)) * (.35f + .65f * releasedPull);
            Pluck = releasedPull * (1 - Ease(age, .045f, .24f));
            Dip = Ease(t, 0, .19f) * (1 - Ease(t, .81f, 1));
            // Cock the string before laying a bolt in the track. The bow only needs a nock.
            Reach = bolt ? Ease(t, 0, .17f) * (1 - Ease(t, .46f, .59f)) : 0;
            Feed = loading ? Ease(t, bolt ? .57f : .06f, .86f) : 1;
            Shaft = !fired && (loading ? t >= (bolt ? .57f : .06f) : loaded);
            Seat = bolt ? Ease(t, .48f, .59f) * (1 - Ease(t, .86f, 1)) : 0;
            // D1Loop has no bow reload input. Nock during its .35 s recovery.
            if (!bolt && !loading && loaded && age < .35f && draw <= 0)
            {
                Shaft = age >= .14f;
                Feed = Ease(age, .14f, .35f);
            }
            float tension = bolt ? (loading ? Ease(t, .17f, .46f) : loaded ? 1 : 0)
                                 : loaded && !loading ? Unit(draw) : 0;
            Pull = Math.Max(fired ? 0 : tension, releasedPull * (1 - Ease(age, 0, .055f)));
        }
    }
}
