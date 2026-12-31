using System;

namespace Kvartal.DemoRange
{
    // Presentation time only. D1Loop owns readiness, release, reload and ammo.
    internal sealed class CrossbowPlayback
    {
        internal enum Take { Hold, Equip, Idle, AimFire, Fire, Reload }
        internal Take Pose { get; private set; }
        internal float Phase { get; private set; }
        internal bool ShowBolt { get; private set; }
        internal float Aim { get; private set; }
        bool started;

        internal void Reset()
        {
            started = ShowBolt = false;
            Phase = Aim = 0;
            Pose = Take.Hold;
        }

        internal void Step(bool aiming, bool loaded, float reload, bool fired, float dt,
            float equipSeconds, float idleSeconds, float fireSeconds, float aimFireSeconds, float reveal)
        {
            dt = Math.Max(0, dt);
            Aim = Math.Clamp(Aim + (aiming && reload < 0 ? dt : -dt) * 7, 0, 1);
            ShowBolt = !fired && (reload >= 0 ? reload >= reveal : loaded);
            if (fired)
            {
                Pose = aiming ? Take.AimFire : Take.Fire;
                Phase = 0;
            }
            else if (reload >= 0)
            {
                Pose = Take.Reload;
                Phase = Math.Min(reload, 1);
            }
            else if (!started)
            {
                Pose = Take.Equip;
                Phase = 0;
            }
            else if (Pose == Take.Fire || Pose == Take.AimFire || Pose == Take.Equip)
            {
                float duration = Pose == Take.Equip ? equipSeconds :
                    Pose == Take.Fire ? fireSeconds : aimFireSeconds;
                Phase += dt / duration;
                if (Phase >= 1) Hold(loaded);
            }
            else if (Pose == Take.Idle && loaded)
            {
                Phase = (Phase + dt / idleSeconds) % 1;
            }
            else Hold(loaded);
            started = true;
        }

        void Hold(bool loaded)
        {
            // The first reload frame has the string forward, unlike the loaded hold.
            Pose = loaded ? Take.Idle : Take.Reload;
            Phase = 0;
        }
    }
}
