using System;

namespace Kvartal.DemoRange
{
    // Presentation only. D1Loop supplies draw strength, accepted release and remaining arrows.
    internal sealed class BowPlayback
    {
        internal enum Take { Idle, PullString, ReleaseString, ShootArrow, DrawArrow, NoArrow }
        internal Take Pose { get; private set; }
        internal float Phase { get; private set; }
        internal float Aim { get; private set; }
        internal bool Shaft { get; private set; }
        internal bool Capture { get; private set; }
        internal float Blend { get; private set; }
        bool started, hadArrow;
        float time, settled, previousDraw, recovery, letDown, exitPhase;

        internal void Reset()
        {
            started = hadArrow = Shaft = false;
            Aim = time = previousDraw = settled = exitPhase = 0;
            recovery = letDown = 1;
        }

        internal BowPlayback() => Reset();

        internal void Step(bool aiming, float draw, bool loaded, bool fired, float dt)
        {
            dt = Math.Max(0, dt);
            draw = loaded && !fired ? Math.Clamp(draw, 0, 1) : 0;
            Aim = Math.Clamp(Aim + (aiming ? dt : -dt) * 7, 0, 1);
            Shaft = loaded && !fired;
            if (fired)
            {
                // ShootArrow passes brace height near frame 2. Start partway through
                // the snap for weaker shots instead of pulling the hand back to full.
                exitPhase = (1 - previousDraw) * (2.2f / 25);
                recovery = 0;
                letDown = 1;
            }
            else if (draw > 0) recovery = letDown = 1;
            else
            {
                recovery = Math.Min(1, recovery + dt);
                if (previousDraw > 0)
                {
                    // ReleaseString undoes the pull between frames 5 and 13.
                    exitPhase = (13 - 8 * previousDraw) / 24;
                    letDown = 0;
                }
                else letDown = Math.Min(1, letDown + dt);
                if (started && loaded && !hadArrow && recovery >= .35f) recovery = .14f;
            }

            // Pull reaches full tension on frame 14. Let frames 15–26 settle at full draw.
            settled = draw >= 1 && previousDraw >= 1 ? Math.Min(1, settled + dt / .4f) : 0;
            if (draw > 0)
                Play(Take.PullString, (14 * draw + 12 * settled) / 26, dt, .045f);
            else if (recovery < (loaded ? .14f : .35f))
            {
                Shaft = false;
                Play(Take.ShootArrow, Exit(recovery / (loaded ? .14f : .35f)), dt, .022f);
            }
            else if (loaded && recovery < .35f)
            {
                float phase = (recovery - .14f) / .21f;
                // The shaft starts behind the eye. Reveal once its tail clears the near plane.
                Shaft = phase >= 9f / 19;
                Play(Take.DrawArrow, phase, dt, .04f);
            }
            else if (loaded && letDown < .24f)
                Play(Take.ReleaseString, Exit(letDown / .24f), dt, .105f);
            else
                Play(loaded ? Take.Idle : Take.NoArrow, -1, dt, .08f);
            previousDraw = draw;
            hadArrow = loaded;
            started = true;
        }

        float Exit(float progress) => exitPhase + (1 - exitPhase) * progress;

        void Play(Take pose, float phase, float dt, float fade)
        {
            Capture = started && Pose != pose;
            time = !started || Capture ? 0 : time + dt;
            if (!started) time = fade;
            Pose = pose;
            Phase = phase < 0 ? time * (30f / 149) % 1 : Math.Clamp(phase, 0, 1);
            Blend = Math.Min(1, time / fade);
        }
    }
}
