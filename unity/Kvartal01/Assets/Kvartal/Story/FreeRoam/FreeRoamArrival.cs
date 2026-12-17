using System;
using Kvartal.Core.State;

namespace Kvartal.Story.FreeRoam
{
    public enum ArrivalPhase { Ready, Driving, Parked, Walking }
    public enum ArrivalStart { Drive, SkipDrive, DriveNiva }

    /// <summary>One instance per free-roam session. Owns the U-10 Route.Tick while active.</summary>
    public sealed class FreeRoamArrival
    {
        public const double DriveSeconds = 6.4, RevealSeconds = 1.65, SkipDelay = 0.9;
        // Allow for accumulated float deltaTime at 30, 60 and 120 Hz.
        const double Epsilon = 0.000001;
        readonly Route route;
        readonly RouteInput world;
        public ArrivalPhase Phase { get; private set; }
        public ArrivalFrame Frame { get; private set; }
        public double Elapsed { get; private set; }
        public bool Entered { get; private set; }
        public bool CanBegin => Phase == ArrivalPhase.Ready && !route.Restoring();
        public bool ShowHint => Phase == ArrivalPhase.Driving;
        bool Blocked => world.Paused || world.Loading || world.Changing || route.Restoring();

        public event Action Parked, OnFoot, EnteredBuilding, SeatRequested;
        public event Action<ArrivalFrame> PoseChanged;

        public FreeRoamArrival(Route route, RouteInput world)
        {
            this.route = route ?? throw new ArgumentNullException(nameof(route));
            this.world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public void Begin(ArrivalStart start = ArrivalStart.Drive)
        {
            if (!CanBegin)
                throw new InvalidOperationException("Use Restore for an existing checkpoint.");
            world.Mode = RouteMode.FreeRoam;
            world.Walking = world.Driving = world.ControlsEnabled = false;
            world.Room = "";
            Entered = route.RestoreWalk("yard");
            Phase = ArrivalPhase.Driving;
            if (start == ArrivalStart.Drive)
                Present(ArrivalFrame.Drive(0));
            else
            {
                Park();
                Walk();
                if (start == ArrivalStart.DriveNiva) SeatRequested?.Invoke();
            }
        }

        // IChapterWorld supplies saved car and player transforms. Never emit yard or move either here.
        public void Restore(string pointId)
        {
            if (pointId != "yard" && pointId != "stairs") throw new ArgumentException(nameof(pointId));
            world.Mode = RouteMode.FreeRoam;
            world.Walking = world.ControlsEnabled = true;
            world.Driving = false;
            Entered = route.RestoreWalk(pointId);
            Phase = ArrivalPhase.Walking;
            Elapsed = DriveSeconds + RevealSeconds;
        }

        /// <summary>Use Settings.Code. Consume early presses, never queue them for the next frame.</summary>
        public bool Key(int code, bool pressed, bool echo)
        {
            if (Blocked || !pressed || echo || (code != K.E && code != K.Space && code != K.Enter))
                return false;
            if (Phase == ArrivalPhase.Driving) Park();
            else if (Phase == ArrivalPhase.Parked)
            {
                if (Elapsed + Epsilon >= DriveSeconds + SkipDelay) Walk();
            }
            else return false;
            return true;
        }

        public void Tick(double dt)
        {
            if (Phase == ArrivalPhase.Ready || Blocked) return;
            if (!double.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            if (Phase == ArrivalPhase.Walking)
            {
                if (!Entered && !world.Driving && !string.IsNullOrEmpty(world.Room))
                {
                    Entered = true;
                    EnteredBuilding?.Invoke();
                }
            }
            else
            {
                Elapsed += dt;
                if (Elapsed + Epsilon < DriveSeconds)
                    Present(ArrivalFrame.Drive(Elapsed / DriveSeconds));
                else
                {
                    if (Phase == ArrivalPhase.Driving) Park();
                    double age = Elapsed - DriveSeconds;
                    if (age + Epsilon >= RevealSeconds) Walk();
                    else if (age > 0) Present(ArrivalFrame.Reveal(age));
                }
            }
            world.Room ??= ""; // U-10 CanStartRollcall expects a room string.
            route.Tick(world);
        }

        void Present(ArrivalFrame pose)
        {
            Frame = pose;
            PoseChanged?.Invoke(pose);
        }

        void Park()
        {
            Elapsed = Math.Max(Elapsed, DriveSeconds);
            Phase = ArrivalPhase.Parked;
            Present(ArrivalFrame.Reveal(0));
            Parked?.Invoke();
        }

        void Walk()
        {
            Present(ArrivalFrame.Reveal(RevealSeconds));
            Phase = ArrivalPhase.Walking;
            world.PlayerPos = ArrivalFrame.Feet;
            world.Walking = world.ControlsEnabled = true;
            OnFoot?.Invoke(); // apply spawn, switch cameras and unblock input before Chapter.Capture
            route.OnFoot();
        }
    }
}
